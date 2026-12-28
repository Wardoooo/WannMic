namespace WannMic.Audio.Effects;

/// <summary>
/// True-stereo Schroeder / Freeverb algorithmic reverb (8 parallel LP-damped comb
/// filters + 4 series allpass diffusers per channel with stereo spread).
/// </summary>
public sealed class ReverbEffect
{
    private static readonly int[] CombTunings44100 = { 1116, 1188, 1277, 1356, 1422, 1491, 1557, 1617 };
    private static readonly int[] AllpassTunings44100 = { 556, 441, 341, 225 };
    private const int StereoSpread44100 = 23;

    private CombFilter[] _combL = Array.Empty<CombFilter>();
    private CombFilter[] _combR = Array.Empty<CombFilter>();
    private AllpassFilter[] _allpassL = Array.Empty<AllpassFilter>();
    private AllpassFilter[] _allpassR = Array.Empty<AllpassFilter>();
    private int _sampleRate;

    public void Reset()
    {
        foreach (var c in _combL) c.Reset();
        foreach (var c in _combR) c.Reset();
        foreach (var a in _allpassL) a.Reset();
        foreach (var a in _allpassR) a.Reset();
    }

    private void EnsureSampleRate(int sampleRate)
    {
        if (_sampleRate == sampleRate && _combL.Length > 0) return;
        _sampleRate = sampleRate;
        double scale = sampleRate / 44100.0;
        int spread = Math.Max(1, (int)Math.Round(StereoSpread44100 * scale));

        _combL = new CombFilter[CombTunings44100.Length];
        _combR = new CombFilter[CombTunings44100.Length];
        for (int i = 0; i < CombTunings44100.Length; i++)
        {
            int len = Math.Max(16, (int)Math.Round(CombTunings44100[i] * scale));
            _combL[i] = new CombFilter(len);
            _combR[i] = new CombFilter(len + spread);
        }

        _allpassL = new AllpassFilter[AllpassTunings44100.Length];
        _allpassR = new AllpassFilter[AllpassTunings44100.Length];
        for (int i = 0; i < AllpassTunings44100.Length; i++)
        {
            int len = Math.Max(8, (int)Math.Round(AllpassTunings44100[i] * scale));
            _allpassL[i] = new AllpassFilter(len);
            _allpassR[i] = new AllpassFilter(len + spread);
        }
    }

    public void ProcessStereo(ref float left, ref float right, int sampleRate, ReverbSettings s)
    {
        if (!s.Enabled || s.Mix <= 0.1f) return;
        EnsureSampleRate(sampleRate);

        float room = 0.70f + 0.28f * DspUtils.Clamp(s.RoomSize, 0f, 1f);
        float damp = 0.05f + 0.75f * DspUtils.Clamp(s.Damping, 0f, 1f);
        float width = DspUtils.Clamp(s.Width, 0f, 1f);
        float mix = DspUtils.Clamp(s.Mix / 100f, 0f, 1f);

        float input = (left + right) * 0.015f;
        float outL = 0f;
        float outR = 0f;

        for (int i = 0; i < _combL.Length; i++)
        {
            outL += _combL[i].Process(input, room, damp);
            outR += _combR[i].Process(input, room, damp);
        }

        for (int i = 0; i < _allpassL.Length; i++)
        {
            outL = _allpassL[i].Process(outL);
            outR = _allpassR[i].Process(outR);
        }

        float wet1 = mix * (width * 0.5f + 0.5f);
        float wet2 = mix * ((1f - width) * 0.5f);
        float dry = 1f - mix * 0.5f;

        left = left * dry + outL * wet1 + outR * wet2;
        right = right * dry + outR * wet1 + outL * wet2;
    }

    private sealed class CombFilter
    {
        private readonly float[] _buf;
        private int _idx;
        private float _filterStore;

        public CombFilter(int size) => _buf = new float[size];

        public void Reset()
        {
            Array.Clear(_buf, 0, _buf.Length);
            _idx = 0;
            _filterStore = 0f;
        }

        public float Process(float input, float feedback, float damp)
        {
            float output = _buf[_idx];
            _filterStore = DspUtils.FlushDenormal(output * (1f - damp) + _filterStore * damp);
            _buf[_idx] = DspUtils.FlushDenormal(input + _filterStore * feedback);
            if (++_idx >= _buf.Length) _idx = 0;
            return output;
        }
    }

    private sealed class AllpassFilter
    {
        private readonly float[] _buf;
        private int _idx;

        public AllpassFilter(int size) => _buf = new float[size];

        public void Reset()
        {
            Array.Clear(_buf, 0, _buf.Length);
            _idx = 0;
        }

        public float Process(float input)
        {
            float bufOut = _buf[_idx];
            float output = -input + bufOut;
            _buf[_idx] = DspUtils.FlushDenormal(input + bufOut * 0.5f);
            if (++_idx >= _buf.Length) _idx = 0;
            return output;
        }
    }
}
