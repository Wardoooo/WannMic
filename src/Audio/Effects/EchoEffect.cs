namespace WannMic.Audio.Effects;

/// <summary>
/// Stereo ping-pong damped echo / delay line (40ms to 800ms).
/// </summary>
public sealed class EchoEffect
{
    private const int MaxSamples = 96000; // supports up to 1s @ 96kHz
    private readonly float[] _bufL = new float[MaxSamples];
    private readonly float[] _bufR = new float[MaxSamples];
    private int _writeIdx;
    private float _lpL, _lpR;

    public void Reset()
    {
        Array.Clear(_bufL, 0, _bufL.Length);
        Array.Clear(_bufR, 0, _bufR.Length);
        _writeIdx = 0;
        _lpL = 0f;
        _lpR = 0f;
    }

    public void ProcessStereo(ref float left, ref float right, int sampleRate, EchoSettings s)
    {
        if (!s.Enabled || s.Mix <= 0.1f) return;

        int delayL = Math.Clamp((int)(DspUtils.Clamp(s.DelayMs, 25f, 850f) * 0.001f * sampleRate), 16, MaxSamples - 2);
        // Subtle stereo spread for wider ping-pong feel
        int delayR = Math.Clamp((int)(delayL * 1.08f), 16, MaxSamples - 2);

        int readL = _writeIdx - delayL;
        if (readL < 0) readL += MaxSamples;
        int readR = _writeIdx - delayR;
        if (readR < 0) readR += MaxSamples;

        float tapL = _bufL[readL];
        float tapR = _bufR[readR];

        // Gentle low-pass in feedback loop for warm analog-style decays
        _lpL = DspUtils.FlushDenormal(_lpL * 0.35f + tapL * 0.65f);
        _lpR = DspUtils.FlushDenormal(_lpR * 0.35f + tapR * 0.65f);

        float fb = DspUtils.Clamp(s.Feedback, 0f, 0.85f);
        _bufL[_writeIdx] = DspUtils.FlushDenormal(left + _lpR * fb);
        _bufR[_writeIdx] = DspUtils.FlushDenormal(right + _lpL * fb);

        if (++_writeIdx >= MaxSamples) _writeIdx = 0;

        float mix = DspUtils.Clamp(s.Mix / 100f, 0f, 1f);
        left = left * (1f - mix * 0.35f) + tapL * mix;
        right = right * (1f - mix * 0.35f) + tapR * mix;
    }
}
