namespace WannMic.Audio.Effects;

/// <summary>
/// Ultra-low-latency dual-tap crossfading pitch shifter (-12 to +12 semitones).
/// Uses two 180°-offset reading taps with smooth Hann/sine crossfade windows
/// to eliminate clicks while keeping algorithmic latency around ~24ms.
/// </summary>
public sealed class PitchShifterEffect
{
    private const int BufferSize = 8192;
    private const int BufferMask = BufferSize - 1;
    private readonly float[] _delayLine = new float[BufferSize];
    private int _writeIndex;
    private double _phaseA;

    public void Reset()
    {
        Array.Clear(_delayLine, 0, _delayLine.Length);
        _writeIndex = 0;
        _phaseA = 0.0;
    }

    public float Process(float sample, int sampleRate, PitchShiftSettings s)
    {
        _delayLine[_writeIndex] = sample;

        if (!s.Enabled || MathF.Abs(s.Semitones) < 0.05f || s.Mix <= 0.1f)
        {
            _writeIndex = (_writeIndex + 1) & BufferMask;
            return sample;
        }

        float semitones = DspUtils.Clamp(s.Semitones, -12f, 12f);
        double ratio = Math.Pow(2.0, semitones / 12.0);
        // Window length ~32ms gives rich vocal tone with minimal latency
        double windowSamples = Math.Clamp(sampleRate * 0.032, 512.0, 2048.0);

        double phaseStep = (1.0 - ratio) / windowSamples;
        _phaseA += phaseStep;
        if (_phaseA >= 1.0) _phaseA -= 1.0;
        else if (_phaseA < 0.0) _phaseA += 1.0;

        double phaseB = _phaseA + 0.5;
        if (phaseB >= 1.0) phaseB -= 1.0;

        float tapA = ReadInterpolated(_phaseA * windowSamples);
        float tapB = ReadInterpolated(phaseB * windowSamples);

        // Smooth equal-power-like sine-squared crossfade window
        float winA = MathF.Sin((float)(Math.PI * _phaseA));
        winA *= winA;
        float winB = 1f - winA;

        float wet = tapA * winA + tapB * winB;
        float mix = DspUtils.Clamp(s.Mix / 100f, 0f, 1f);

        _writeIndex = (_writeIndex + 1) & BufferMask;
        return sample * (1f - mix) + wet * mix;
    }

    private float ReadInterpolated(double delaySamples)
    {
        double readPos = _writeIndex - delaySamples;
        while (readPos < 0) readPos += BufferSize;
        int idx0 = ((int)readPos) & BufferMask;
        int idx1 = (idx0 + 1) & BufferMask;
        float frac = (float)(readPos - Math.Floor(readPos));
        return _delayLine[idx0] + (_delayLine[idx1] - _delayLine[idx0]) * frac;
    }
}
