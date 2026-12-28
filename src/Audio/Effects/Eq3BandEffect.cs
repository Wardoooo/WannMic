namespace WannMic.Audio.Effects;

/// <summary>
/// 3-Band Studio Equalizer: Low Shelf + Mid Peaking + High Shelf.
/// </summary>
public sealed class Eq3BandEffect
{
    private readonly BiquadFilter _low = new();
    private readonly BiquadFilter _mid = new();
    private readonly BiquadFilter _high = new();

    private int _rate;
    private float _lowDb = float.NaN, _midDb = float.NaN, _highDb = float.NaN;
    private float _lowHz, _midHz, _highHz;

    public void Reset()
    {
        _low.Reset();
        _mid.Reset();
        _high.Reset();
    }

    public float Process(float sample, int sampleRate, Eq3BandSettings s)
    {
        if (!s.Enabled) return sample;

        if (_rate != sampleRate ||
            MathF.Abs(_lowDb - s.LowGainDb) > 0.05f ||
            MathF.Abs(_lowHz - s.LowFreqHz) > 1f)
        {
            _lowDb = DspUtils.Clamp(s.LowGainDb, -18f, 18f);
            _lowHz = DspUtils.Clamp(s.LowFreqHz, 40f, 400f);
            _low.SetLowShelf(sampleRate, _lowHz, _lowDb);
        }

        if (_rate != sampleRate ||
            MathF.Abs(_midDb - s.MidGainDb) > 0.05f ||
            MathF.Abs(_midHz - s.MidFreqHz) > 1f)
        {
            _midDb = DspUtils.Clamp(s.MidGainDb, -18f, 18f);
            _midHz = DspUtils.Clamp(s.MidFreqHz, 300f, 4500f);
            _mid.SetPeakingEq(sampleRate, _midHz, _midDb, 1.1f);
        }

        if (_rate != sampleRate ||
            MathF.Abs(_highDb - s.HighGainDb) > 0.05f ||
            MathF.Abs(_highHz - s.HighFreqHz) > 1f)
        {
            _highDb = DspUtils.Clamp(s.HighGainDb, -18f, 18f);
            _highHz = DspUtils.Clamp(s.HighFreqHz, 2500f, 14000f);
            _high.SetHighShelf(sampleRate, _highHz, _highDb);
        }

        _rate = sampleRate;
        return _high.Process(_mid.Process(_low.Process(sample)));
    }
}
