namespace WannMic.Audio.Effects;

/// <summary>
/// Cyber Robot / Vocoder-style ring modulator combined with a short metallic comb resonator.
/// </summary>
public sealed class RobotEffect
{
    private const int CombSize = 2048;
    private readonly float[] _comb = new float[CombSize];
    private int _combIdx;
    private double _phase;

    public void Reset()
    {
        Array.Clear(_comb, 0, _comb.Length);
        _combIdx = 0;
        _phase = 0;
    }

    public float Process(float sample, int sampleRate, RobotSettings s)
    {
        if (!s.Enabled || s.Mix <= 0.1f) return sample;

        float carrierHz = DspUtils.Clamp(s.CarrierHz, 25f, 650f);
        _phase += 2.0 * Math.PI * carrierHz / sampleRate;
        if (_phase >= 2.0 * Math.PI) _phase -= 2.0 * Math.PI;

        // Ring modulation carrier blended with slight harmonic grit
        float carrier = MathF.Sin((float)_phase);
        float ring = sample * (0.25f + 0.95f * carrier);

        // Short resonant metallic comb tuned to carrier pitch
        int delay = Math.Clamp((int)(sampleRate / MathF.Max(carrierHz, 60f)), 16, CombSize - 2);
        int readIdx = _combIdx - delay;
        if (readIdx < 0) readIdx += CombSize;

        float metallic = DspUtils.Clamp(s.Metallic, 0f, 0.85f);
        float delayed = _comb[readIdx];
        float resonated = ring + delayed * (0.65f * metallic);
        _comb[_combIdx] = DspUtils.FlushDenormal(DspUtils.SoftClip(resonated));
        if (++_combIdx >= CombSize) _combIdx = 0;

        float wet = DspUtils.SoftClip(resonated * 1.15f);
        float mix = DspUtils.Clamp(s.Mix / 100f, 0f, 1f);
        return sample * (1f - mix) + wet * mix;
    }
}
