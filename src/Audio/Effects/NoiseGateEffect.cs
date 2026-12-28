namespace WannMic.Audio.Effects;

/// <summary>
/// OBS-style Noise Gate with hysteresis (separate Open & Close thresholds),
/// Attack, Hold, and Release envelopes.
/// </summary>
public sealed class NoiseGateEffect
{
    private float _env;
    private float _gain = 1f;
    private int _holdSamplesRemaining;
    private bool _isOpen = true;

    public bool IsOpen => _isOpen;

    public void Reset()
    {
        _env = 0f;
        _gain = 1f;
        _holdSamplesRemaining = 0;
        _isOpen = true;
    }

    public float Process(float sample, int sampleRate, NoiseGateSettings s)
    {
        if (!s.Enabled)
        {
            _isOpen = true;
            _gain = 1f;
            return sample;
        }

        float openDb = MathF.Max(s.OpenThresholdDb, s.CloseThresholdDb + 1f);
        float closeDb = MathF.Min(s.CloseThresholdDb, openDb - 1f);

        float abs = MathF.Abs(sample);
        float detAttack = DspUtils.MsToCoeff(3f, sampleRate);
        float detRelease = DspUtils.MsToCoeff(35f, sampleRate);
        float detCoeff = abs > _env ? detAttack : detRelease;
        _env = DspUtils.FlushDenormal(detCoeff * _env + (1f - detCoeff) * abs);

        float envDb = DspUtils.LinearToDb(_env);
        int holdSamples = (int)(MathF.Max(0f, s.HoldMs) * 0.001f * sampleRate);

        if (_isOpen)
        {
            if (envDb >= closeDb)
            {
                _holdSamplesRemaining = holdSamples;
            }
            else if (_holdSamplesRemaining > 0)
            {
                _holdSamplesRemaining--;
            }
            else
            {
                _isOpen = false;
            }
        }
        else
        {
            if (envDb >= openDb)
            {
                _isOpen = true;
                _holdSamplesRemaining = holdSamples;
            }
        }

        float target = _isOpen ? 1f : 0f;
        float coeff = _isOpen
            ? DspUtils.MsToCoeff(MathF.Max(1f, s.AttackMs), sampleRate)
            : DspUtils.MsToCoeff(MathF.Max(5f, s.ReleaseMs), sampleRate);

        _gain = DspUtils.FlushDenormal(coeff * _gain + (1f - coeff) * target);
        return sample * _gain;
    }
}
