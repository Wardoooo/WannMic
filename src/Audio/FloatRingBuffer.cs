namespace WannMic.Audio;

/// <summary>
/// Thread-safe circular float sample buffer with automatic latency ceiling trim
/// so clock drift between separate capture and render devices never accumulates delay.
/// </summary>
public sealed class FloatRingBuffer
{
    private readonly float[] _buffer;
    private readonly object _sync = new();
    private int _readPos;
    private int _writePos;
    private int _count;
    private int _maxBufferedSamples;

    public FloatRingBuffer(int capacitySamples, int maxBufferedSamples)
    {
        _buffer = new float[Math.Max(1024, capacitySamples)];
        _maxBufferedSamples = Math.Clamp(maxBufferedSamples, 256, _buffer.Length);
    }

    public int Count
    {
        get { lock (_sync) return _count; }
    }

    public void SetMaxBufferedSamples(int maxSamples)
    {
        lock (_sync)
        {
            _maxBufferedSamples = Math.Clamp(maxSamples, 256, _buffer.Length);
            TrimLocked();
        }
    }

    public void Clear()
    {
        lock (_sync)
        {
            _readPos = 0;
            _writePos = 0;
            _count = 0;
        }
    }

    public void Write(ReadOnlySpan<float> samples)
    {
        if (samples.IsEmpty) return;
        lock (_sync)
        {
            int len = _buffer.Length;
            for (int i = 0; i < samples.Length; i++)
            {
                _buffer[_writePos] = samples[i];
                _writePos++;
                if (_writePos >= len) _writePos = 0;

                if (_count < len)
                {
                    _count++;
                }
                else
                {
                    _readPos++;
                    if (_readPos >= len) _readPos = 0;
                }
            }

            TrimLocked();
        }
    }

    /// <summary>
    /// Reads up to destination.Length samples; zero-fills any underrun tail.
    /// Returns the number of real audio samples read.
    /// </summary>
    public int Read(Span<float> destination)
    {
        lock (_sync)
        {
            int toRead = Math.Min(destination.Length, _count);
            int len = _buffer.Length;
            for (int i = 0; i < toRead; i++)
            {
                destination[i] = _buffer[_readPos];
                _readPos++;
                if (_readPos >= len) _readPos = 0;
            }
            _count -= toRead;

            if (toRead < destination.Length)
            {
                destination[toRead..].Clear();
            }
            return toRead;
        }
    }

    private void TrimLocked()
    {
        if (_count <= _maxBufferedSamples) return;
        // Drop oldest samples in even stereo pairs to keep L/R phase aligned
        int drop = (_count - _maxBufferedSamples) & ~1;
        if (drop <= 0) return;
        _readPos = (_readPos + drop) % _buffer.Length;
        _count -= drop;
    }
}
