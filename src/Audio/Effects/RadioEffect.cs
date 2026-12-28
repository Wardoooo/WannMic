namespace WannMic.Audio.Effects;

/// <summary>
/// Tactical Radio / Walkie-Talkie / Megaphone filter:
/// tight speech bandpass + transistor overdrive + subtle voice-gated static hiss.
/// </summary>
public sealed class RadioEffect
{
    private readonly BiquadFilter _hp = new();
    private readonly BiquadFilter _lp = new();
    private readonly BiquadFilter _peak = new();
    private int _rate;
    private float _lastBw = -1f;
    private uint _rngState = 0x5A17C391u;
    private float _voiceEnv;

    public void Reset()
    {
        _hp.Reset();
        _lp.Reset();
        _peak.Reset();
        _voiceEnv = 0f;
    }

    public float Process(float sample, int sampleRate, RadioSettings s)
    {
        if (!s.Enabled || s.Mix <= 0.1f) return sample;

        float bw = DspUtils.Clamp(s.Bandwidth, 0f, 1f);
        if (_rate != sampleRate || MathF.Abs(_lastBw - bw) > 0.01f)
        {
            _rate = sampleRate;
            _lastBw = bw;
            float hpHz = 520f - bw * 260f;  // 520 Hz (narrow) to 260 Hz (wide)
            float lpHz = 2200f + bw * 1800f; // 2.2 kHz to 4.0 kHz
            _hp.SetHighPass(sampleRate, hpHz, 0.9f);
            _lp.SetLowPass(sampleRate, lpHz, 0.9f);
            _peak.SetPeakingEq(sampleRate, 1550f, 6.5f, 1.4f);
        }

        // Track voice activity so static only rides on speech (not annoying during silence)
        float abs = MathF.Abs(sample);
        float envCoeff = abs > _voiceEnv
            ? DspUtils.MsToCoeff(5f, sampleRate)
            : DspUtils.MsToCoeff(90f, sampleRate);
        _voiceEnv = DspUtils.FlushDenormal(envCoeff * _voiceEnv + (1f - envCoeff) * abs);

        float shaped = _peak.Process(_lp.Process(_hp.Process(sample)));

        float drive = 1f + DspUtils.Clamp(s.Drive, 0f, 1f) * 14f;
        float saturated = DspUtils.SoftClip(shaped * drive) / MathF.Sqrt(drive * 0.55f + 0.45f);

        // Optional static crackle scaled by voice gate
        float staticLevel = DspUtils.Clamp(s.StaticLevel, 0f, 0.25f);
        if (staticLevel > 0.001f && _voiceEnv > 0.004f)
        {
            float noise = NextWhiteNoise();
            float gate = DspUtils.Clamp(_voiceEnv * 18f, 0f, 1f);
            saturated += noise * staticLevel * 0.22f * gate;
        }

        float mix = DspUtils.Clamp(s.Mix / 100f, 0f, 1f);
        return sample * (1f - mix) + saturated * mix;
    }

    private float NextWhiteNoise()
    {
        uint x = _rngState;
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        _rngState = x;
        return (x / (float)uint.MaxValue) * 2f - 1f;
    }
}
