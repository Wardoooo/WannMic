using System.Runtime.CompilerServices;

namespace WannMic.Audio;

public static class DspUtils
{
    public const float MinDb = -60f;
    private const float DenormalThreshold = 1e-20f;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float DbToLinear(float db) => MathF.Pow(10f, db / 20f);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float LinearToDb(float linear)
    {
        if (linear <= 1e-6f) return MinDb;
        float db = 20f * MathF.Log10(linear);
        return db < MinDb ? MinDb : db;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Clamp(float value, float min, float max) =>
        value < min ? min : (value > max ? max : value);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float FlushDenormal(float value) =>
        MathF.Abs(value) < DenormalThreshold ? 0f : value;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float SoftClip(float sample) => MathF.Tanh(sample);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float MsToCoeff(float ms, int sampleRate)
    {
        if (ms <= 0.05f || sampleRate <= 0) return 0f;
        return MathF.Exp(-1f / (ms * 0.001f * sampleRate));
    }
}
