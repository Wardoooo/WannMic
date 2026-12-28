using System.Runtime.CompilerServices;

namespace WannMic.Audio;

/// <summary>
/// Robert Bristow-Johnson (RBJ) Audio EQ Cookbook biquad IIR filter.
/// Zero-allocation in Process().
/// </summary>
public sealed class BiquadFilter
{
    private float _b0 = 1f, _b1, _b2, _a1, _a2;
    private float _z1, _z2;

    public void Reset()
    {
        _z1 = 0f;
        _z2 = 0f;
    }

    public void SetHighPass(int sampleRate, float freqHz, float q = 0.70710678f)
    {
        freqHz = DspUtils.Clamp(freqHz, 10f, sampleRate * 0.45f);
        float w0 = 2f * MathF.PI * freqHz / sampleRate;
        float cosW = MathF.Cos(w0);
        float sinW = MathF.Sin(w0);
        float alpha = sinW / (2f * q);
        float a0 = 1f + alpha;

        _b0 = (1f + cosW) * 0.5f / a0;
        _b1 = -(1f + cosW) / a0;
        _b2 = (1f + cosW) * 0.5f / a0;
        _a1 = -2f * cosW / a0;
        _a2 = (1f - alpha) / a0;
    }

    public void SetLowPass(int sampleRate, float freqHz, float q = 0.70710678f)
    {
        freqHz = DspUtils.Clamp(freqHz, 20f, sampleRate * 0.45f);
        float w0 = 2f * MathF.PI * freqHz / sampleRate;
        float cosW = MathF.Cos(w0);
        float sinW = MathF.Sin(w0);
        float alpha = sinW / (2f * q);
        float a0 = 1f + alpha;

        _b0 = (1f - cosW) * 0.5f / a0;
        _b1 = (1f - cosW) / a0;
        _b2 = (1f - cosW) * 0.5f / a0;
        _a1 = -2f * cosW / a0;
        _a2 = (1f - alpha) / a0;
    }

    public void SetBandPass(int sampleRate, float centerHz, float q)
    {
        centerHz = DspUtils.Clamp(centerHz, 40f, sampleRate * 0.45f);
        q = DspUtils.Clamp(q, 0.2f, 20f);
        float w0 = 2f * MathF.PI * centerHz / sampleRate;
        float cosW = MathF.Cos(w0);
        float sinW = MathF.Sin(w0);
        float alpha = sinW / (2f * q);
        float a0 = 1f + alpha;

        _b0 = alpha / a0;
        _b1 = 0f;
        _b2 = -alpha / a0;
        _a1 = -2f * cosW / a0;
        _a2 = (1f - alpha) / a0;
    }

    public void SetLowShelf(int sampleRate, float freqHz, float gainDb, float slope = 0.85f)
    {
        freqHz = DspUtils.Clamp(freqHz, 20f, sampleRate * 0.45f);
        float a = MathF.Pow(10f, gainDb / 40f);
        float w0 = 2f * MathF.PI * freqHz / sampleRate;
        float cosW = MathF.Cos(w0);
        float sinW = MathF.Sin(w0);
        float alpha = sinW * 0.5f * MathF.Sqrt((a + 1f / a) * (1f / slope - 1f) + 2f);
        float twoSqrtAAlpha = 2f * MathF.Sqrt(a) * alpha;

        float a0 = (a + 1f) + (a - 1f) * cosW + twoSqrtAAlpha;
        _b0 = a * ((a + 1f) - (a - 1f) * cosW + twoSqrtAAlpha) / a0;
        _b1 = 2f * a * ((a - 1f) - (a + 1f) * cosW) / a0;
        _b2 = a * ((a + 1f) - (a - 1f) * cosW - twoSqrtAAlpha) / a0;
        _a1 = -2f * ((a - 1f) + (a + 1f) * cosW) / a0;
        _a2 = ((a + 1f) + (a - 1f) * cosW - twoSqrtAAlpha) / a0;
    }

    public void SetHighShelf(int sampleRate, float freqHz, float gainDb, float slope = 0.85f)
    {
        freqHz = DspUtils.Clamp(freqHz, 200f, sampleRate * 0.45f);
        float a = MathF.Pow(10f, gainDb / 40f);
        float w0 = 2f * MathF.PI * freqHz / sampleRate;
        float cosW = MathF.Cos(w0);
        float sinW = MathF.Sin(w0);
        float alpha = sinW * 0.5f * MathF.Sqrt((a + 1f / a) * (1f / slope - 1f) + 2f);
        float twoSqrtAAlpha = 2f * MathF.Sqrt(a) * alpha;

        float a0 = (a + 1f) - (a - 1f) * cosW + twoSqrtAAlpha;
        _b0 = a * ((a + 1f) + (a - 1f) * cosW + twoSqrtAAlpha) / a0;
        _b1 = -2f * a * ((a - 1f) + (a + 1f) * cosW) / a0;
        _b2 = a * ((a + 1f) + (a - 1f) * cosW - twoSqrtAAlpha) / a0;
        _a1 = 2f * ((a - 1f) - (a + 1f) * cosW) / a0;
        _a2 = ((a + 1f) - (a - 1f) * cosW - twoSqrtAAlpha) / a0;
    }

    public void SetPeakingEq(int sampleRate, float freqHz, float gainDb, float q = 1.0f)
    {
        freqHz = DspUtils.Clamp(freqHz, 40f, sampleRate * 0.45f);
        float a = MathF.Pow(10f, gainDb / 40f);
        float w0 = 2f * MathF.PI * freqHz / sampleRate;
        float cosW = MathF.Cos(w0);
        float sinW = MathF.Sin(w0);
        float alpha = sinW / (2f * q);

        float a0 = 1f + alpha / a;
        _b0 = (1f + alpha * a) / a0;
        _b1 = -2f * cosW / a0;
        _b2 = (1f - alpha * a) / a0;
        _a1 = -2f * cosW / a0;
        _a2 = (1f - alpha / a) / a0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float Process(float input)
    {
        // Transposed Direct Form II for numerical stability
        float output = _b0 * input + _z1;
        _z1 = DspUtils.FlushDenormal(_b1 * input - _a1 * output + _z2);
        _z2 = DspUtils.FlushDenormal(_b2 * input - _a2 * output);
        return output;
    }
}
