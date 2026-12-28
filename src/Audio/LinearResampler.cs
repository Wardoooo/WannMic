namespace WannMic.Audio;

/// <summary>
/// Stateful mono linear-interpolation resampler for bridging mismatched
/// WASAPI capture and render sample rates (e.g. 44.1 kHz mic to 48 kHz headphones).
/// </summary>
public sealed class LinearResampler
{
    private double _position;
    private float _lastSample;
    private bool _hasLast;

    public void Reset()
    {
        _position = 0;
        _lastSample = 0;
        _hasLast = false;
    }

    public int Resample(ReadOnlySpan<float> input, int inputRate, int outputRate, Span<float> output)
    {
        if (input.IsEmpty || inputRate <= 0 || outputRate <= 0) return 0;

        if (inputRate == outputRate)
        {
            int count = Math.Min(input.Length, output.Length);
            input[..count].CopyTo(output);
            _lastSample = input[input.Length - 1];
            _hasLast = true;
            _position = 0;
            return count;
        }

        double step = (double)inputRate / outputRate;
        int outCount = 0;

        // Position is relative to the current input block where -1 is _lastSample
        while (_position < input.Length - 1 && outCount < output.Length)
        {
            float s0, s1;
            double frac;
            if (_position < 0)
            {
                s0 = _hasLast ? _lastSample : input[0];
                s1 = input[0];
                frac = _position + 1.0;
            }
            else
            {
                int idx = (int)_position;
                s0 = input[idx];
                s1 = input[idx + 1];
                frac = _position - idx;
            }

            output[outCount++] = s0 + (s1 - s0) * (float)frac;
            _position += step;
        }

        _position -= input.Length;
        _lastSample = input[input.Length - 1];
        _hasLast = true;
        return outCount;
    }
}
