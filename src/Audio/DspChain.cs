using WannMic.Audio.Effects;

namespace WannMic.Audio;

/// <summary>
/// Full real-time mono-to-stereo vocal DSP processing chain:
/// Input Gain -> Noise Suppressor -> Noise Gate -> 3-Band EQ -> Compressor
/// -> Pitch Shifter -> Robot -> Radio -> Chorus -> Tremolo -> Echo -> Reverb -> Safety Limiter.
/// Also computes real-time Input/Output VU meters, waveform, and 24-band spectrum telemetry.
/// </summary>
public sealed class DspChain
{
    private readonly NoiseSuppressorEffect _suppressor = new();
    private readonly NoiseGateEffect _gate = new();
    private readonly Eq3BandEffect _eq = new();
    private readonly CompressorEffect _compressor = new();
    private readonly PitchShifterEffect _pitch = new();
    private readonly RobotEffect _robot = new();
    private readonly RadioEffect _radio = new();
    private readonly ChorusEffect _chorus = new();
    private readonly TremoloEffect _tremolo = new();
    private readonly EchoEffect _echo = new();
    private readonly ReverbEffect _reverb = new();
    private readonly LimiterEffect _limiter = new();

    private volatile DspSettings _settings = DspSettings.CreateBroadcast();
    private volatile bool _muteInput;
    private volatile bool _bypassAll;

    private float _smoothedGainLinear = 1f;

    // Telemetry state (updated atomically on audio thread, read on UI timer)
    private float _inPeak;
    private float _inRms;
    private float _outPeak;
    private float _outRms;
    private float _compGrDb;
    private bool _gateOpen = true;
    private bool _clipping;

    private const int WaveformPoints = 96;
    private const int SpectrumBands = 24;
    private readonly float[] _waveRing = new float[WaveformPoints];
    private int _waveIndex;
    private int _waveDecimator;

    private readonly float[] _fftWindow = new float[256];
    private int _fftPos;
    private readonly float[] _spectrum = new float[SpectrumBands];
    private readonly object _telemetryLock = new();

    private static readonly float[] BandCenterHz =
    {
        65, 95, 135, 190, 260, 350, 470, 620,
        820, 1080, 1400, 1800, 2300, 2900, 3600, 4500,
        5600, 6900, 8400, 10000, 11800, 13600, 15400, 17200
    };

    public void UpdateSettings(DspSettings settings, bool muteInput, bool bypassAll)
    {
        _settings = settings.Clone();
        _muteInput = muteInput;
        _bypassAll = bypassAll;
    }

    public void Reset()
    {
        _suppressor.Reset();
        _gate.Reset();
        _eq.Reset();
        _compressor.Reset();
        _pitch.Reset();
        _robot.Reset();
        _radio.Reset();
        _chorus.Reset();
        _tremolo.Reset();
        _echo.Reset();
        _reverb.Reset();
        _limiter.Reset();
        _smoothedGainLinear = 1f;
    }

    /// <summary>
    /// Processes a mono input block into an interleaved stereo output buffer (length = monoInput.Length * 2).
    /// </summary>
    public void ProcessBlock(ReadOnlySpan<float> monoInput, Span<float> stereoOutput, int sampleRate)
    {
        var s = _settings;
        bool muted = _muteInput;
        bool bypassed = _bypassAll;

        float targetGain = (!muted && s.InputGain.Enabled)
            ? DspUtils.DbToLinear(DspUtils.Clamp(s.InputGain.GainDb, -24f, 24f))
            : (muted ? 0f : 1f);

        float inPeak = 0f;
        float inSumSq = 0f;
        float outPeak = 0f;
        float outSumSq = 0f;
        bool clipped = false;

        int frames = monoInput.Length;
        int stride = Math.Max(1, sampleRate / 1800);

        for (int i = 0; i < frames; i++)
        {
            float raw = muted ? 0f : monoInput[i];
            float absIn = MathF.Abs(raw);
            if (absIn > inPeak) inPeak = absIn;
            inSumSq += raw * raw;

            // Smooth gain changes to eliminate zipper noise
            _smoothedGainLinear += (targetGain - _smoothedGainLinear) * 0.008f;
            float sample = raw * _smoothedGainLinear;

            float left, right;
            if (bypassed)
            {
                left = sample;
                right = sample;
            }
            else
            {
                // OBS-style studio vocal conditioning chain
                sample = _suppressor.Process(sample, sampleRate, s.NoiseSuppressor);
                sample = _gate.Process(sample, sampleRate, s.NoiseGate);
                sample = _eq.Process(sample, sampleRate, s.Eq3Band);
                sample = _compressor.Process(sample, sampleRate, s.Compressor);

                // Creative mono voice effects
                sample = _pitch.Process(sample, sampleRate, s.PitchShift);
                sample = _robot.Process(sample, sampleRate, s.Robot);
                sample = _radio.Process(sample, sampleRate, s.Radio);

                // Creative stereo spatial & modulation effects
                left = sample;
                right = sample;
                _chorus.ProcessStereo(ref left, ref right, sampleRate, s.Chorus);
                _tremolo.ProcessStereo(ref left, ref right, sampleRate, s.Tremolo);
                _echo.ProcessStereo(ref left, ref right, sampleRate, s.Echo);
                _reverb.ProcessStereo(ref left, ref right, sampleRate, s.Reverb);

                // Safety brickwall limiter
                _limiter.ProcessStereo(ref left, ref right, sampleRate, s.Limiter);
            }

            if (float.IsNaN(left) || float.IsInfinity(left)) left = 0f;
            if (float.IsNaN(right) || float.IsInfinity(right)) right = 0f;

            float absOut = MathF.Max(MathF.Abs(left), MathF.Abs(right));
            if (absOut >= 0.99f) clipped = true;
            if (absOut > outPeak) outPeak = absOut;
            outSumSq += 0.5f * (left * left + right * right);

            stereoOutput[i * 2] = left;
            stereoOutput[i * 2 + 1] = right;

            float monoOut = 0.5f * (left + right);
            if (++_waveDecimator >= stride)
            {
                _waveDecimator = 0;
                _waveRing[_waveIndex] = monoOut;
                _waveIndex = (_waveIndex + 1) % WaveformPoints;
            }

            _fftWindow[_fftPos++] = monoOut;
            if (_fftPos >= _fftWindow.Length)
            {
                _fftPos = 0;
                ComputeSpectrum(sampleRate);
            }
        }

        if (frames > 0)
        {
            float inRms = MathF.Sqrt(inSumSq / frames);
            float outRms = MathF.Sqrt(outSumSq / frames);

            lock (_telemetryLock)
            {
                _inPeak = MathF.Max(inPeak, _inPeak * 0.82f);
                _inRms = inRms * 0.45f + _inRms * 0.55f;
                _outPeak = MathF.Max(outPeak, _outPeak * 0.82f);
                _outRms = outRms * 0.45f + _outRms * 0.55f;
                _compGrDb = bypassed ? 0f : _compressor.GainReductionDb;
                _gateOpen = bypassed || !s.NoiseGate.Enabled || _gate.IsOpen;
                _clipping = clipped;
            }
        }
    }

    private void ComputeSpectrum(int sampleRate)
    {
        // Fast Goertzel-style perceptual 24-band energy estimation (zero allocation)
        int n = _fftWindow.Length;
        for (int b = 0; b < SpectrumBands; b++)
        {
            float freq = BandCenterHz[b];
            if (freq >= sampleRate * 0.46f)
            {
                _spectrum[b] *= 0.7f;
                continue;
            }

            float omega = 2f * MathF.PI * freq / sampleRate;
            float coeff = 2f * MathF.Cos(omega);
            float q0 = 0f, q1 = 0f, q2 = 0f;

            for (int i = 0; i < n; i++)
            {
                // Hann window reduces spectral leakage
                float w = 0.5f * (1f - MathF.Cos(2f * MathF.PI * i / (n - 1)));
                q0 = coeff * q1 - q2 + _fftWindow[i] * w;
                q2 = q1;
                q1 = q0;
            }

            float mag = MathF.Sqrt(MathF.Max(0f, q1 * q1 + q2 * q2 - q1 * q2 * coeff)) / (n * 0.25f);
            float db = DspUtils.LinearToDb(mag);
            float norm = DspUtils.Clamp((db - DspUtils.MinDb) / -DspUtils.MinDb, 0f, 1f);
            _spectrum[b] = norm > _spectrum[b]
                ? norm * 0.7f + _spectrum[b] * 0.3f
                : _spectrum[b] * 0.82f + norm * 0.18f;
        }
    }

    public void FillTelemetry(TelemetrySnapshot snap)
    {
        lock (_telemetryLock)
        {
            snap.InputPeakDb = DspUtils.LinearToDb(_inPeak);
            snap.InputRmsDb = DspUtils.LinearToDb(_inRms);
            snap.OutputPeakDb = DspUtils.LinearToDb(_outPeak);
            snap.OutputRmsDb = DspUtils.LinearToDb(_outRms);
            snap.CompressorGrDb = _compGrDb;
            snap.GateOpen = _gateOpen;
            snap.Clipping = _clipping;

            var wave = new float[WaveformPoints];
            int idx = _waveIndex;
            for (int i = 0; i < WaveformPoints; i++)
            {
                wave[i] = _waveRing[idx];
                if (++idx >= WaveformPoints) idx = 0;
            }
            snap.Waveform = wave;

            var spec = new float[SpectrumBands];
            Array.Copy(_spectrum, spec, SpectrumBands);
            snap.Spectrum = spec;
        }
    }
}
