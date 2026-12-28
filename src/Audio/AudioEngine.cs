using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace WannMic.Audio;

/// <summary>
/// Real-time low-latency Windows WASAPI audio engine for WannMic.
/// Supports OBS-style self-monitoring (Off / Monitor Only / Monitor & Route),
/// simultaneous routing to virtual cables (VB-Cable, VoiceMeeter, etc.),
/// automatic sample-rate bridging, clock-drift latency clamping, and built-in Mic Check recording.
/// </summary>
public sealed class AudioEngine : IDisposable
{
    private readonly object _lifecycleLock = new();
    private readonly DspChain _dsp = new();
    private readonly LinearResampler _inputResampler = new();
    private readonly LinearResampler _secondaryResamplerL = new();
    private readonly LinearResampler _secondaryResamplerR = new();

    private WasapiCapture? _capture;
    private WasapiOut? _monitorOut;
    private WasapiOut? _secondaryOut;
    private FloatRingBuffer? _monitorRing;
    private FloatRingBuffer? _secondaryRing;

    private int _captureRate = 48000;
    private int _processRate = 48000;
    private int _secondaryRate = 48000;
    private bool _running;
    private string _statusMessage = "Idle";
    private string? _errorMessage;

    // Reusable scratch buffers (audio callback thread only -> zero GC pressure)
    private float[] _monoScratch = new float[8192];
    private float[] _resampledScratch = new float[8192];
    private float[] _stereoScratch = new float[16384];
    private float[] _secInL = new float[8192];
    private float[] _secInR = new float[8192];
    private float[] _secOutL = new float[8192];
    private float[] _secOutR = new float[8192];
    private float[] _secStereoScratch = new float[16384];

    // Live runtime parameters (atomically updated without restarting streams)
    private volatile string _monitorMode = "monitor_only";
    private float _monitorVolumeLinear = 1f;
    private float _secondaryVolumeLinear = 1f;
    private int _bufferMs = 20;

    // Mic Check (up to 15 seconds of processed stereo audio in RAM)
    private readonly object _recLock = new();
    private float[] _testClip = Array.Empty<float>();
    private int _testClipLength;
    private int _testClipMaxLength;
    private int _testPlayPos;
    private bool _isRecordingTest;
    private bool _isPlayingTest;

    public bool IsRunning => _running;

    public static (List<AudioDeviceInfo> Inputs, List<AudioDeviceInfo> Outputs) EnumerateDevices()
    {
        var inputs = new List<AudioDeviceInfo>();
        var outputs = new List<AudioDeviceInfo>();

        try
        {
            using var enumerator = new MMDeviceEnumerator();

            string? defaultInId = null;
            try { defaultInId = enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications)?.ID; } catch { }
            if (defaultInId == null)
            {
                try { defaultInId = enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Multimedia)?.ID; } catch { }
            }

            string? defaultOutId = null;
            try { defaultOutId = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia)?.ID; } catch { }

            foreach (var dev in enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
            {
                using (dev)
                {
                    inputs.Add(new AudioDeviceInfo
                    {
                        Id = dev.ID,
                        Name = dev.FriendlyName,
                        IsDefault = dev.ID == defaultInId,
                        IsVirtualCable = IsVirtualDeviceName(dev.FriendlyName)
                    });
                }
            }

            foreach (var dev in enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
            {
                using (dev)
                {
                    outputs.Add(new AudioDeviceInfo
                    {
                        Id = dev.ID,
                        Name = dev.FriendlyName,
                        IsDefault = dev.ID == defaultOutId,
                        IsVirtualCable = IsVirtualDeviceName(dev.FriendlyName)
                    });
                }
            }
        }
        catch (COMException)
        {
            // Audio service unavailable or headless environment
        }
        catch (Exception)
        {
        }

        return (inputs, outputs);
    }

    private static bool IsVirtualDeviceName(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        return name.Contains("VB-Audio", StringComparison.OrdinalIgnoreCase) ||
               name.Contains("CABLE", StringComparison.OrdinalIgnoreCase) ||
               name.Contains("VoiceMeeter", StringComparison.OrdinalIgnoreCase) ||
               name.Contains("Virtual", StringComparison.OrdinalIgnoreCase);
    }

    public void ApplyRuntimeSettings(AppSettings settings)
    {
        _dsp.UpdateSettings(settings.Dsp, settings.MuteInput, settings.BypassAll);
        _monitorMode = settings.MonitorMode ?? "monitor_only";
        _monitorVolumeLinear = DspUtils.DbToLinear(DspUtils.Clamp(settings.MonitorVolumeDb, -48f, 12f));
        _secondaryVolumeLinear = DspUtils.DbToLinear(DspUtils.Clamp(settings.SecondaryVolumeDb, -48f, 12f));
        _bufferMs = Math.Clamp(settings.BufferMs, 10, 100);
    }

    public bool Start(AppSettings settings, out string? error)
    {
        lock (_lifecycleLock)
        {
            StopLocked();
            ApplyRuntimeSettings(settings);
            _errorMessage = null;

            try
            {
                using var enumerator = new MMDeviceEnumerator();
                var captureDev = ResolveDevice(enumerator, DataFlow.Capture, settings.InputDeviceId);
                var monitorDev = ResolveDevice(enumerator, DataFlow.Render, settings.MonitorDeviceId);

                if (captureDev == null)
                {
                    error = "No active microphone input device was found.";
                    _errorMessage = error;
                    _statusMessage = "No microphone found";
                    return false;
                }

                if (monitorDev == null)
                {
                    error = "No active output playback device was found.";
                    _errorMessage = error;
                    _statusMessage = "No playback device found";
                    return false;
                }

                int latencyMs = Math.Clamp(settings.BufferMs, 10, 100);
                _bufferMs = latencyMs;

                // Align processing rate to the monitor render device's native mix rate for minimal latency
                _processRate = monitorDev.AudioClient.MixFormat.SampleRate;
                if (_processRate <= 0) _processRate = 48000;

                // Ring buffer capacity ~500ms, max live latency cap ~ (latencyMs * 2 + 20)ms
                int capStereoSamples = _processRate * 2;
                int maxLiveStereoSamples = Math.Max(1024, (int)(_processRate * 2 * ((latencyMs * 2.2 + 18) / 1000.0)));
                _monitorRing = new FloatRingBuffer(capStereoSamples, maxLiveStereoSamples);

                _dsp.Reset();
                _inputResampler.Reset();
                _secondaryResamplerL.Reset();
                _secondaryResamplerR.Reset();

                // Setup primary monitor output
                _monitorOut = CreateWasapiOut(monitorDev, latencyMs);
                var monitorProvider = new RingBufferSampleProvider(
                    _monitorRing,
                    WaveFormat.CreateIeeeFloatWaveFormat(_processRate, 2),
                    GetMonitorGain,
                    ReadTestPlaybackSample
                );
                _monitorOut.Init(monitorProvider);

                // Optional secondary / virtual cable route
                if (!string.IsNullOrWhiteSpace(settings.SecondaryDeviceId) &&
                    !string.Equals(settings.SecondaryDeviceId, monitorDev.ID, StringComparison.OrdinalIgnoreCase))
                {
                    var secDev = ResolveDevice(enumerator, DataFlow.Render, settings.SecondaryDeviceId, allowDefaultFallback: false);
                    if (secDev != null)
                    {
                        try
                        {
                            _secondaryRate = secDev.AudioClient.MixFormat.SampleRate;
                            if (_secondaryRate <= 0) _secondaryRate = _processRate;
                            int secCap = _secondaryRate * 2;
                            int secMaxLive = Math.Max(1024, (int)(_secondaryRate * 2 * ((latencyMs * 2.4 + 22) / 1000.0)));
                            _secondaryRing = new FloatRingBuffer(secCap, secMaxLive);
                            _secondaryOut = CreateWasapiOut(secDev, latencyMs);
                            var secProvider = new RingBufferSampleProvider(
                                _secondaryRing,
                                WaveFormat.CreateIeeeFloatWaveFormat(_secondaryRate, 2),
                                GetSecondaryGain,
                                null
                            );
                            _secondaryOut.Init(secProvider);
                            _secondaryOut.Play();
                        }
                        catch
                        {
                            _secondaryOut?.Dispose();
                            _secondaryOut = null;
                            _secondaryRing = null;
                        }
                    }
                }

                // Setup WASAPI capture (try event-sync first, fallback to poll mode for quirky USB drivers)
                _capture = CreateWasapiCapture(captureDev, latencyMs);
                _captureRate = _capture.WaveFormat.SampleRate;
                _capture.DataAvailable += OnCaptureDataAvailable;
                _capture.RecordingStopped += OnCaptureStopped;

                _monitorOut.Play();
                _capture.StartRecording();

                _running = true;
                _statusMessage = $"Live · {_processRate / 1000.0:0.#} kHz · {latencyMs} ms buffer";
                error = null;
                return true;
            }
            catch (Exception ex)
            {
                StopLocked();
                error = $"Failed to start audio engine: {ex.Message}";
                _errorMessage = error;
                _statusMessage = "Audio error";
                return false;
            }
        }
    }

    public void Stop()
    {
        lock (_lifecycleLock)
        {
            StopLocked();
            _statusMessage = "Stopped";
        }
    }

    private void StopLocked()
    {
        _running = false;
        lock (_recLock)
        {
            _isRecordingTest = false;
            _isPlayingTest = false;
        }

        if (_capture != null)
        {
            _capture.DataAvailable -= OnCaptureDataAvailable;
            _capture.RecordingStopped -= OnCaptureStopped;
            try { _capture.StopRecording(); } catch { }
            try { _capture.Dispose(); } catch { }
            _capture = null;
        }

        if (_monitorOut != null)
        {
            try { _monitorOut.Stop(); } catch { }
            try { _monitorOut.Dispose(); } catch { }
            _monitorOut = null;
        }

        if (_secondaryOut != null)
        {
            try { _secondaryOut.Stop(); } catch { }
            try { _secondaryOut.Dispose(); } catch { }
            _secondaryOut = null;
        }

        _monitorRing = null;
        _secondaryRing = null;
    }

    public void StartTestRecording()
    {
        lock (_recLock)
        {
            _isPlayingTest = false;
            int maxStereoSamples = Math.Max(48000, _processRate) * 2 * 15; // 15 seconds stereo
            if (_testClip.Length != maxStereoSamples)
                _testClip = new float[maxStereoSamples];
            _testClipLength = 0;
            _testClipMaxLength = maxStereoSamples;
            _isRecordingTest = true;
        }
    }

    public void StopTestRecording()
    {
        lock (_recLock)
        {
            _isRecordingTest = false;
        }
    }

    public void ToggleTestPlayback()
    {
        lock (_recLock)
        {
            if (_isPlayingTest)
            {
                _isPlayingTest = false;
                return;
            }
            if (_testClipLength <= 0) return;
            _isRecordingTest = false;
            _testPlayPos = 0;
            _isPlayingTest = true;
        }
    }

    public void ClearTestRecording()
    {
        lock (_recLock)
        {
            _isRecordingTest = false;
            _isPlayingTest = false;
            _testClipLength = 0;
            _testPlayPos = 0;
        }
    }

    private float GetMonitorGain()
    {
        lock (_recLock)
        {
            // While recording a mic check, silence live speaker if monitor is off; while playing test clip, mute live mic
            if (_isPlayingTest) return 0f;
        }
        return (_monitorMode == "monitor_only" || _monitorMode == "monitor_and_route")
            ? _monitorVolumeLinear
            : 0f;
    }

    private float GetSecondaryGain()
    {
        return _monitorMode == "monitor_and_route" ? _secondaryVolumeLinear : 0f;
    }

    private int ReadTestPlaybackSample(Span<float> destination)
    {
        lock (_recLock)
        {
            if (!_isPlayingTest || _testClipLength <= 0) return 0;

            int remaining = _testClipLength - _testPlayPos;
            int toCopy = Math.Min(destination.Length, remaining);
            float gain = _monitorVolumeLinear;
            for (int i = 0; i < toCopy; i++)
            {
                destination[i] = _testClip[_testPlayPos + i] * gain;
            }
            _testPlayPos += toCopy;
            if (_testPlayPos >= _testClipLength)
            {
                _isPlayingTest = false;
                _testPlayPos = 0;
            }
            return toCopy;
        }
    }

    private void OnCaptureStopped(object? sender, StoppedEventArgs e)
    {
        if (e.Exception != null)
        {
            _errorMessage = $"Capture interrupted: {e.Exception.Message}";
            _statusMessage = "Capture stopped";
            _running = false;
        }
    }

    private void OnCaptureDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (!_running || _capture == null || e.BytesRecorded <= 0) return;

        try
        {
            var fmt = _capture.WaveFormat;
            int frames = ConvertToMonoFloat(e.Buffer, e.BytesRecorded, fmt, ref _monoScratch);
            if (frames <= 0) return;

            int maxOutFrames = (int)Math.Ceiling(frames * ((double)_processRate / Math.Max(1, _captureRate))) + 16;
            if (_resampledScratch.Length < maxOutFrames)
                _resampledScratch = new float[maxOutFrames * 2];

            int procFrames = _inputResampler.Resample(
                _monoScratch.AsSpan(0, frames),
                _captureRate,
                _processRate,
                _resampledScratch.AsSpan(0, maxOutFrames)
            );
            if (procFrames <= 0) return;

            int stereoSamples = procFrames * 2;
            if (_stereoScratch.Length < stereoSamples)
                _stereoScratch = new float[stereoSamples * 2];

            var stereoSpan = _stereoScratch.AsSpan(0, stereoSamples);
            _dsp.ProcessBlock(_resampledScratch.AsSpan(0, procFrames), stereoSpan, _processRate);

            // Feed primary monitor buffer
            _monitorRing?.Write(stereoSpan);

            // Feed secondary/virtual cable buffer if active
            if (_secondaryRing != null)
            {
                if (_secondaryRate == _processRate)
                {
                    _secondaryRing.Write(stereoSpan);
                }
                else
                {
                    WriteResampledStereoToSecondary(stereoSpan, procFrames);
                }
            }

            // Capture processed audio into Mic Check clip if recording
            lock (_recLock)
            {
                if (_isRecordingTest && _testClipLength < _testClipMaxLength)
                {
                    int space = _testClipMaxLength - _testClipLength;
                    int copy = Math.Min(space, stereoSamples);
                    stereoSpan[..copy].CopyTo(_testClip.AsSpan(_testClipLength, copy));
                    _testClipLength += copy;
                    if (_testClipLength >= _testClipMaxLength)
                        _isRecordingTest = false;
                }
            }
        }
        catch
        {
            // Never crash the WASAPI audio callback thread
        }
    }

    private void WriteResampledStereoToSecondary(ReadOnlySpan<float> stereoSpan, int frames)
    {
        if (_secondaryRing == null) return;

        if (_secInL.Length < frames)
        {
            _secInL = new float[frames * 2];
            _secInR = new float[frames * 2];
        }
        for (int i = 0; i < frames; i++)
        {
            _secInL[i] = stereoSpan[i * 2];
            _secInR[i] = stereoSpan[i * 2 + 1];
        }

        int maxSec = (int)Math.Ceiling(frames * ((double)_secondaryRate / Math.Max(1, _processRate))) + 16;
        if (_secOutL.Length < maxSec)
        {
            _secOutL = new float[maxSec * 2];
            _secOutR = new float[maxSec * 2];
            _secStereoScratch = new float[maxSec * 4];
        }

        int nL = _secondaryResamplerL.Resample(_secInL.AsSpan(0, frames), _processRate, _secondaryRate, _secOutL.AsSpan(0, maxSec));
        int nR = _secondaryResamplerR.Resample(_secInR.AsSpan(0, frames), _processRate, _secondaryRate, _secOutR.AsSpan(0, maxSec));
        int n = Math.Min(nL, nR);
        for (int i = 0; i < n; i++)
        {
            _secStereoScratch[i * 2] = _secOutL[i];
            _secStereoScratch[i * 2 + 1] = _secOutR[i];
        }
        _secondaryRing.Write(_secStereoScratch.AsSpan(0, n * 2));
    }

    private static int ConvertToMonoFloat(byte[] buffer, int bytesRecorded, WaveFormat fmt, ref float[] dest)
    {
        int channels = Math.Max(1, fmt.Channels);
        int bytesPerSample = Math.Max(1, fmt.BitsPerSample / 8);
        int bytesPerFrame = bytesPerSample * channels;
        int frames = bytesRecorded / bytesPerFrame;
        if (frames <= 0) return 0;

        if (dest.Length < frames)
            dest = new float[frames * 2];

        float invCh = 1f / channels;

        if (fmt.Encoding == WaveFormatEncoding.IeeeFloat && fmt.BitsPerSample == 32)
        {
            var floats = MemoryMarshal.Cast<byte, float>(buffer.AsSpan(0, frames * bytesPerFrame));
            for (int f = 0; f < frames; f++)
            {
                float sum = 0f;
                int baseIdx = f * channels;
                for (int c = 0; c < channels; c++)
                    sum += floats[baseIdx + c];
                dest[f] = sum * invCh;
            }
            return frames;
        }

        if (fmt.BitsPerSample == 16)
        {
            var shorts = MemoryMarshal.Cast<byte, short>(buffer.AsSpan(0, frames * bytesPerFrame));
            const float scale = 1f / 32768f;
            for (int f = 0; f < frames; f++)
            {
                float sum = 0f;
                int baseIdx = f * channels;
                for (int c = 0; c < channels; c++)
                    sum += shorts[baseIdx + c] * scale;
                dest[f] = sum * invCh;
            }
            return frames;
        }

        if (fmt.BitsPerSample == 24)
        {
            const float scale = 1f / 8388608f;
            for (int f = 0; f < frames; f++)
            {
                float sum = 0f;
                int offset = f * bytesPerFrame;
                for (int c = 0; c < channels; c++)
                {
                    int idx = offset + c * 3;
                    int val = buffer[idx] | (buffer[idx + 1] << 8) | ((sbyte)buffer[idx + 2] << 16);
                    sum += val * scale;
                }
                dest[f] = sum * invCh;
            }
            return frames;
        }

        if (fmt.BitsPerSample == 32)
        {
            var ints = MemoryMarshal.Cast<byte, int>(buffer.AsSpan(0, frames * bytesPerFrame));
            const float scale = 1f / 2147483648f;
            for (int f = 0; f < frames; f++)
            {
                float sum = 0f;
                int baseIdx = f * channels;
                for (int c = 0; c < channels; c++)
                    sum += ints[baseIdx + c] * scale;
                dest[f] = sum * invCh;
            }
            return frames;
        }

        return 0;
    }

    private static WasapiCapture CreateWasapiCapture(MMDevice device, int latencyMs)
    {
        try
        {
            return new WasapiCapture(device, true, latencyMs);
        }
        catch
        {
            return new WasapiCapture(device, false, latencyMs);
        }
    }

    private static WasapiOut CreateWasapiOut(MMDevice device, int latencyMs)
    {
        try
        {
            return new WasapiOut(device, AudioClientShareMode.Shared, true, latencyMs);
        }
        catch
        {
            return new WasapiOut(device, AudioClientShareMode.Shared, false, latencyMs);
        }
    }

    private static MMDevice? ResolveDevice(MMDeviceEnumerator enumerator, DataFlow flow, string? id, bool allowDefaultFallback = true)
    {
        if (!string.IsNullOrWhiteSpace(id))
        {
            try
            {
                var dev = enumerator.GetDevice(id);
                if (dev != null && dev.State == DeviceState.Active && dev.DataFlow == flow)
                    return dev;
            }
            catch { }
        }

        if (!allowDefaultFallback) return null;

        try
        {
            return enumerator.GetDefaultAudioEndpoint(flow, flow == DataFlow.Capture ? Role.Communications : Role.Multimedia);
        }
        catch
        {
            try { return enumerator.GetDefaultAudioEndpoint(flow, Role.Multimedia); }
            catch
            {
                foreach (var d in enumerator.EnumerateAudioEndPoints(flow, DeviceState.Active))
                    return d;
                return null;
            }
        }
    }

    public TelemetrySnapshot GetTelemetry()
    {
        var snap = new TelemetrySnapshot
        {
            IsRunning = _running,
            SampleRate = _processRate,
            StatusMessage = _statusMessage,
            ErrorMessage = _errorMessage
        };

        _dsp.FillTelemetry(snap);

        int bufferedStereo = _monitorRing?.Count ?? 0;
        int ringMs = _processRate > 0 ? (int)Math.Round((bufferedStereo / 2.0) / _processRate * 1000.0) : 0;
        snap.EstimatedLatencyMs = _running ? _bufferMs + ringMs : 0;

        lock (_recLock)
        {
            snap.IsRecordingTest = _isRecordingTest;
            snap.IsPlayingTest = _isPlayingTest;
            snap.HasTestRecording = _testClipLength > 0;
            snap.TestRecordingSeconds = _processRate > 0
                ? (float)Math.Round(_testClipLength / (2.0 * _processRate), 1)
                : 0f;
        }

        return snap;
    }

    public void Dispose()
    {
        Stop();
    }

    private delegate int SpanReadDelegate(Span<float> destination);

    private sealed class RingBufferSampleProvider : ISampleProvider
    {
        private readonly FloatRingBuffer _ring;
        private readonly Func<float> _getGain;
        private readonly SpanReadDelegate? _readOverride;

        public WaveFormat WaveFormat { get; }

        public RingBufferSampleProvider(
            FloatRingBuffer ring,
            WaveFormat waveFormat,
            Func<float> getGain,
            SpanReadDelegate? readOverride)
        {
            _ring = ring;
            WaveFormat = waveFormat;
            _getGain = getGain;
            _readOverride = readOverride;
        }

        public int Read(float[] buffer, int offset, int count)
        {
            var span = buffer.AsSpan(offset, count);

            // Always drain the live ring buffer so latency doesn't pile up while muted or during test playback
            _ring.Read(span);

            if (_readOverride != null)
            {
                int overrideCount = _readOverride(span);
                if (overrideCount > 0)
                {
                    if (overrideCount < span.Length)
                        span[overrideCount..].Clear();
                    return count;
                }
            }

            float gain = _getGain();
            if (gain <= 0.0001f)
            {
                span.Clear();
            }
            else if (MathF.Abs(gain - 1f) > 0.001f)
            {
                for (int i = 0; i < span.Length; i++)
                    span[i] = DspUtils.Clamp(span[i] * gain, -1f, 1f);
            }

            return count;
        }
    }
}
