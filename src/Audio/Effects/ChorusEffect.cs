namespace WannMic.Audio.Effects;

/// <summary>
/// True-stereo quadrature-LFO voice chorus / studio doubler.
/// </summary>
public sealed class ChorusEffect
{
    private const int BufferSize = 4096;
    private const int BufferMask = BufferSize - 1;
    private readonly float[] _bufL = new float[BufferSize];
    private readonly float[] _bufR = new float[BufferSize];
    private int _writeIdx;
    private double _lfoPhase;

    public void Reset()
    {
        Array.Clear(_bufL, 0, _bufL.Length);
        Array.Clear(_bufR, 0, _bufR.Length);
        _writeIdx = 0;
        _lfoPhase = 0;
    }

    public void ProcessStereo(ref float left, ref float right, int sampleRate, ChorusSettings s)
    {
        _bufL[_writeIdx] = left;
        _bufR[_writeIdx] = right;

        if (!s.Enabled || s.Mix <= 0.1f)
        {
            _writeIdx = (_writeIdx + 1) & BufferMask;
            return;
        }

        float rateHz = DspUtils.Clamp(s.RateHz, 0.1f, 8f);
        float depthMs = DspUtils.Clamp(s.DepthMs, 0.5f, 16f);

        _lfoPhase += 2.0 * Math.PI * rateHz / sampleRate;
        if (_lfoPhase >= 2.0 * Math.PI) _lfoPhase -= 2.0 * Math.PI;

        float lfoL = MathF.Sin((float)_lfoPhase);
        float lfoR = MathF.Cos((float)_lfoPhase); // 90° quadrature for lush stereo width

        float baseDelayMs = 11f;
        double delaySamplesL = (baseDelayMs + lfoL * depthMs * 0.5f) * 0.001 * sampleRate;
        double delaySamplesR = (baseDelayMs + lfoR * depthMs * 0.5f) * 0.001 * sampleRate;

        float wetL = ReadInterpolated(_bufL, delaySamplesL);
        float wetR = ReadInterpolated(_bufR, delaySamplesR);

        float mix = DspUtils.Clamp(s.Mix / 100f, 0f, 1f);
        left = left * (1f - mix * 0.45f) + wetL * mix;
        right = right * (1f - mix * 0.45f) + wetR * mix;

        _writeIdx = (_writeIdx + 1) & BufferMask;
    }

    private float ReadInterpolated(float[] buffer, double delaySamples)
    {
        double readPos = _writeIdx - delaySamples;
        while (readPos < 0) readPos += BufferSize;
        int idx0 = ((int)readPos) & BufferMask;
        int idx1 = (idx0 + 1) & BufferMask;
        float frac = (float)(readPos - Math.Floor(readPos));
        return buffer[idx0] + (buffer[idx1] - buffer[idx0]) * frac;
    }
}
