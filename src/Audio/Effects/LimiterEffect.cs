namespace WannMic.Audio.Effects;

/// <summary>
/// Stereo-linked fast-attack brickwall safety limiter to protect ears while monitoring.
/// </summary>
public sealed class LimiterEffect
{
    private float _gain = 1f;

    public void Reset() => _gain = 1f;

    public void ProcessStereo(ref float left, ref float right, int sampleRate, LimiterSettings s)
    {
        if (!s.Enabled) return;

        float ceiling = DspUtils.DbToLinear(DspUtils.Clamp(s.CeilingDb, -18f, -0.1f));
        float peak = MathF.Max(MathF.Abs(left), MathF.Abs(right));
        float desiredGain = peak > ceiling ? ceiling / (peak + 1e-9f) : 1f;

        if (desiredGain < _gain)
        {
            // Instantaneous peak catch
            _gain = desiredGain;
        }
        else
        {
            float relCoeff = DspUtils.MsToCoeff(MathF.Max(10f, s.ReleaseMs), sampleRate);
            _gain = relCoeff * _gain + (1f - relCoeff) * desiredGain;
        }

        left = DspUtils.Clamp(left * _gain, -ceiling, ceiling);
        right = DspUtils.Clamp(right * _gain, -ceiling, ceiling);
    }
}
