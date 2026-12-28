namespace WannMic.Audio.Effects;

/// <summary>
/// OBS-style Soft-Knee Dynamics Compressor with live Gain Reduction readout.
/// </summary>
public sealed class CompressorEffect
{
    private float _envDb = DspUtils.MinDb;
    public float GainReductionDb { get; private set; }

    public void Reset()
    {
        _envDb = DspUtils.MinDb;
        GainReductionDb = 0f;
    }

    public float Process(float sample, int sampleRate, CompressorSettings s)
    {
        if (!s.Enabled)
        {
            GainReductionDb = 0f;
            return sample;
        }

        float inputDb = DspUtils.LinearToDb(MathF.Abs(sample));
        float coeff = inputDb > _envDb
            ? DspUtils.MsToCoeff(MathF.Max(1f, s.AttackMs), sampleRate)
            : DspUtils.MsToCoeff(MathF.Max(10f, s.ReleaseMs), sampleRate);

        _envDb = coeff * _envDb + (1f - coeff) * inputDb;

        float threshold = DspUtils.Clamp(s.ThresholdDb, -50f, 0f);
        float ratio = DspUtils.Clamp(s.Ratio, 1f, 20f);
        const float kneeWidth = 6f;
        float overDb = _envDb - threshold;

        float reductionDb = 0f;
        if (overDb > -kneeWidth * 0.5f)
        {
            if (overDb < kneeWidth * 0.5f)
            {
                float x = overDb + kneeWidth * 0.5f;
                reductionDb = ((1f - 1f / ratio) * x * x) / (2f * kneeWidth);
            }
            else
            {
                reductionDb = overDb * (1f - 1f / ratio);
            }
        }

        GainReductionDb = reductionDb;
        float gainLinear = DspUtils.DbToLinear(-reductionDb + DspUtils.Clamp(s.MakeupGainDb, -12f, 24f));
        return sample * gainLinear;
    }
}
