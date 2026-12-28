namespace WannMic.Audio.Effects;

/// <summary>
/// Alien / Sci-Fi Stereo Tremolo with opposing L/R phase modulation.
/// </summary>
public sealed class TremoloEffect
{
    private double _phase;

    public void Reset() => _phase = 0;

    public void ProcessStereo(ref float left, ref float right, int sampleRate, TremoloSettings s)
    {
        if (!s.Enabled || s.Mix <= 0.1f) return;

        float rateHz = DspUtils.Clamp(s.RateHz, 0.5f, 25f);
        float depth = DspUtils.Clamp(s.Depth, 0f, 1f);
        float mix = DspUtils.Clamp(s.Mix / 100f, 0f, 1f);

        _phase += 2.0 * Math.PI * rateHz / sampleRate;
        if (_phase >= 2.0 * Math.PI) _phase -= 2.0 * Math.PI;

        float lfoL = 0.5f + 0.5f * MathF.Sin((float)_phase);
        float lfoR = 0.5f + 0.5f * MathF.Sin((float)(_phase + Math.PI * 0.5));

        float modL = 1f - depth + depth * lfoL;
        float modR = 1f - depth + depth * lfoR;

        left = left * (1f - mix) + (left * modL) * mix;
        right = right * (1f - mix) + (right * modR) * mix;
    }
}
