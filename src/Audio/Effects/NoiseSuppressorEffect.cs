namespace WannMic.Audio.Effects;

/// <summary>
/// Combines a 2-pole Butterworth high-pass rumble filter (cuts desk bumps, AC hum, plosives)
/// with an adaptive broadband noise-floor estimator and smooth downward expander.
/// </summary>
public sealed class NoiseSuppressorEffect
{
    private readonly BiquadFilter _hpf = new();
    private int _lastRate;
    private float _lastHpfHz = -1f;

    private float _fastEnv;
    private float _noiseFloor = 0.002f;
    private float _gain = 1f;

    public void Reset()
    {
        _hpf.Reset();
        _fastEnv = 0f;
        _noiseFloor = 0.002f;
        _gain = 1f;
    }

    public float Process(float sample, int sampleRate, NoiseSuppressorSettings s)
    {
        if (!s.Enabled) return sample;

        if (_lastRate != sampleRate || MathF.Abs(_lastHpfHz - s.HighPassHz) > 0.5f)
        {
            _lastRate = sampleRate;
            _lastHpfHz = s.HighPassHz;
            _hpf.SetHighPass(sampleRate, DspUtils.Clamp(s.HighPassHz, 20f, 300f));
        }

        float filtered = _hpf.Process(sample);
        float strength = DspUtils.Clamp(s.Strength / 100f, 0f, 1f);
        if (strength <= 0.001f) return filtered;

        float abs = MathF.Abs(filtered);
        float fastCoeff = abs > _fastEnv
            ? DspUtils.MsToCoeff(4f, sampleRate)
            : DspUtils.MsToCoeff(60f, sampleRate);
        _fastEnv = DspUtils.FlushDenormal(fastCoeff * _fastEnv + (1f - fastCoeff) * abs);

        // Adaptive noise floor tracks the quiet floor slowly upwards and rapidly downwards
        float floorCoeff = _fastEnv < _noiseFloor
            ? DspUtils.MsToCoeff(150f, sampleRate)
            : DspUtils.MsToCoeff(4500f, sampleRate);
        _noiseFloor = DspUtils.Clamp(
            DspUtils.FlushDenormal(floorCoeff * _noiseFloor + (1f - floorCoeff) * _fastEnv),
            0.00025f,
            0.035f
        );

        // Soft downward expansion when signal approaches the estimated noise floor
        float snr = _fastEnv / (_noiseFloor * 1.8f + 1e-6f);
        float targetGain = 1f;
        if (snr < 1.35f)
        {
            float t = DspUtils.Clamp((snr - 0.35f) / 1.0f, 0f, 1f);
            float minFloorGain = 1f - 0.88f * strength;
            targetGain = minFloorGain + (1f - minFloorGain) * (t * t);
        }

        float smoothCoeff = targetGain > _gain
            ? DspUtils.MsToCoeff(8f, sampleRate)
            : DspUtils.MsToCoeff(90f, sampleRate);
        _gain = DspUtils.FlushDenormal(smoothCoeff * _gain + (1f - smoothCoeff) * targetGain);

        return filtered * _gain;
    }
}
