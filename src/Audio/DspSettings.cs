using System.Text.Json.Serialization;

namespace WannMic.Audio;

public sealed class AppSettings
{
    public string? InputDeviceId { get; set; }
    public string? MonitorDeviceId { get; set; }
    public string? SecondaryDeviceId { get; set; }
    /// <summary>off | monitor_only | monitor_and_route</summary>
    public string MonitorMode { get; set; } = "monitor_only";
    public int BufferMs { get; set; } = 20;
    public bool MuteInput { get; set; }
    public bool BypassAll { get; set; }
    public float MonitorVolumeDb { get; set; } = 0f;
    public float SecondaryVolumeDb { get; set; } = 0f;
    public bool MinimizeToTray { get; set; } = true;
    public bool AutoStartMonitoring { get; set; } = true;
    public string ActivePresetId { get; set; } = "broadcast";
    public DspSettings Dsp { get; set; } = DspSettings.CreateBroadcast();
    public List<VoicePreset> CustomPresets { get; set; } = new();
}

public sealed class DspSettings
{
    public InputGainSettings InputGain { get; set; } = new();
    public NoiseGateSettings NoiseGate { get; set; } = new();
    public NoiseSuppressorSettings NoiseSuppressor { get; set; } = new();
    public Eq3BandSettings Eq3Band { get; set; } = new();
    public CompressorSettings Compressor { get; set; } = new();
    public LimiterSettings Limiter { get; set; } = new();

    public PitchShiftSettings PitchShift { get; set; } = new();
    public ReverbSettings Reverb { get; set; } = new();
    public EchoSettings Echo { get; set; } = new();
    public RobotSettings Robot { get; set; } = new();
    public RadioSettings Radio { get; set; } = new();
    public ChorusSettings Chorus { get; set; } = new();
    public TremoloSettings Tremolo { get; set; } = new();

    public DspSettings Clone() => new()
    {
        InputGain = InputGain.Clone(),
        NoiseGate = NoiseGate.Clone(),
        NoiseSuppressor = NoiseSuppressor.Clone(),
        Eq3Band = Eq3Band.Clone(),
        Compressor = Compressor.Clone(),
        Limiter = Limiter.Clone(),
        PitchShift = PitchShift.Clone(),
        Reverb = Reverb.Clone(),
        Echo = Echo.Clone(),
        Robot = Robot.Clone(),
        Radio = Radio.Clone(),
        Chorus = Chorus.Clone(),
        Tremolo = Tremolo.Clone()
    };

    public static DspSettings CreateClean() => new()
    {
        InputGain = new() { Enabled = true, GainDb = 0f },
        NoiseGate = new() { Enabled = false },
        NoiseSuppressor = new() { Enabled = false },
        Eq3Band = new() { Enabled = false },
        Compressor = new() { Enabled = false },
        Limiter = new() { Enabled = true, CeilingDb = -0.8f, ReleaseMs = 80f },
        PitchShift = new() { Enabled = false },
        Reverb = new() { Enabled = false },
        Echo = new() { Enabled = false },
        Robot = new() { Enabled = false },
        Radio = new() { Enabled = false },
        Chorus = new() { Enabled = false },
        Tremolo = new() { Enabled = false }
    };

    public static DspSettings CreateBroadcast() => new()
    {
        InputGain = new() { Enabled = true, GainDb = 2f },
        NoiseGate = new() { Enabled = true, CloseThresholdDb = -46f, OpenThresholdDb = -38f, AttackMs = 12f, HoldMs = 140f, ReleaseMs = 180f },
        NoiseSuppressor = new() { Enabled = true, HighPassHz = 85f, Strength = 45f },
        Eq3Band = new() { Enabled = true, LowGainDb = 3.5f, MidGainDb = -1.0f, HighGainDb = 2.5f },
        Compressor = new() { Enabled = true, ThresholdDb = -18f, Ratio = 3.5f, AttackMs = 10f, ReleaseMs = 140f, MakeupGainDb = 4f },
        Limiter = new() { Enabled = true, CeilingDb = -1.0f, ReleaseMs = 80f }
    };
}

public sealed class InputGainSettings
{
    public bool Enabled { get; set; } = true;
    public float GainDb { get; set; } = 0f;
    public InputGainSettings Clone() => new() { Enabled = Enabled, GainDb = GainDb };
}

public sealed class NoiseGateSettings
{
    public bool Enabled { get; set; } = false;
    public float CloseThresholdDb { get; set; } = -46f;
    public float OpenThresholdDb { get; set; } = -38f;
    public float AttackMs { get; set; } = 15f;
    public float HoldMs { get; set; } = 150f;
    public float ReleaseMs { get; set; } = 180f;
    public NoiseGateSettings Clone() => new()
    {
        Enabled = Enabled,
        CloseThresholdDb = CloseThresholdDb,
        OpenThresholdDb = OpenThresholdDb,
        AttackMs = AttackMs,
        HoldMs = HoldMs,
        ReleaseMs = ReleaseMs
    };
}

public sealed class NoiseSuppressorSettings
{
    public bool Enabled { get; set; } = false;
    public float HighPassHz { get; set; } = 85f;
    public float Strength { get; set; } = 50f;
    public NoiseSuppressorSettings Clone() => new()
    {
        Enabled = Enabled,
        HighPassHz = HighPassHz,
        Strength = Strength
    };
}

public sealed class Eq3BandSettings
{
    public bool Enabled { get; set; } = false;
    public float LowGainDb { get; set; } = 0f;
    public float MidGainDb { get; set; } = 0f;
    public float HighGainDb { get; set; } = 0f;
    public float LowFreqHz { get; set; } = 110f;
    public float MidFreqHz { get; set; } = 1200f;
    public float HighFreqHz { get; set; } = 6000f;
    public Eq3BandSettings Clone() => new()
    {
        Enabled = Enabled,
        LowGainDb = LowGainDb,
        MidGainDb = MidGainDb,
        HighGainDb = HighGainDb,
        LowFreqHz = LowFreqHz,
        MidFreqHz = MidFreqHz,
        HighFreqHz = HighFreqHz
    };
}

public sealed class CompressorSettings
{
    public bool Enabled { get; set; } = false;
    public float ThresholdDb { get; set; } = -18f;
    public float Ratio { get; set; } = 4f;
    public float AttackMs { get; set; } = 10f;
    public float ReleaseMs { get; set; } = 140f;
    public float MakeupGainDb { get; set; } = 3f;
    public CompressorSettings Clone() => new()
    {
        Enabled = Enabled,
        ThresholdDb = ThresholdDb,
        Ratio = Ratio,
        AttackMs = AttackMs,
        ReleaseMs = ReleaseMs,
        MakeupGainDb = MakeupGainDb
    };
}

public sealed class LimiterSettings
{
    public bool Enabled { get; set; } = true;
    public float CeilingDb { get; set; } = -1.0f;
    public float ReleaseMs { get; set; } = 80f;
    public LimiterSettings Clone() => new()
    {
        Enabled = Enabled,
        CeilingDb = CeilingDb,
        ReleaseMs = ReleaseMs
    };
}

public sealed class PitchShiftSettings
{
    public bool Enabled { get; set; } = false;
    public float Semitones { get; set; } = 0f;
    public float Mix { get; set; } = 100f;
    public PitchShiftSettings Clone() => new()
    {
        Enabled = Enabled,
        Semitones = Semitones,
        Mix = Mix
    };
}

public sealed class ReverbSettings
{
    public bool Enabled { get; set; } = false;
    public float RoomSize { get; set; } = 0.55f;
    public float Damping { get; set; } = 0.45f;
    public float Width { get; set; } = 0.85f;
    public float Mix { get; set; } = 28f;
    public ReverbSettings Clone() => new()
    {
        Enabled = Enabled,
        RoomSize = RoomSize,
        Damping = Damping,
        Width = Width,
        Mix = Mix
    };
}

public sealed class EchoSettings
{
    public bool Enabled { get; set; } = false;
    public float DelayMs { get; set; } = 240f;
    public float Feedback { get; set; } = 0.42f;
    public float Mix { get; set; } = 30f;
    public EchoSettings Clone() => new()
    {
        Enabled = Enabled,
        DelayMs = DelayMs,
        Feedback = Feedback,
        Mix = Mix
    };
}

public sealed class RobotSettings
{
    public bool Enabled { get; set; } = false;
    public float CarrierHz { get; set; } = 125f;
    public float Metallic { get; set; } = 0.45f;
    public float Mix { get; set; } = 80f;
    public RobotSettings Clone() => new()
    {
        Enabled = Enabled,
        CarrierHz = CarrierHz,
        Metallic = Metallic,
        Mix = Mix
    };
}

public sealed class RadioSettings
{
    public bool Enabled { get; set; } = false;
    public float Drive { get; set; } = 0.45f;
    public float Bandwidth { get; set; } = 0.55f;
    public float StaticLevel { get; set; } = 0.04f;
    public float Mix { get; set; } = 90f;
    public RadioSettings Clone() => new()
    {
        Enabled = Enabled,
        Drive = Drive,
        Bandwidth = Bandwidth,
        StaticLevel = StaticLevel,
        Mix = Mix
    };
}

public sealed class ChorusSettings
{
    public bool Enabled { get; set; } = false;
    public float RateHz { get; set; } = 1.2f;
    public float DepthMs { get; set; } = 5.5f;
    public float Mix { get; set; } = 40f;
    public ChorusSettings Clone() => new()
    {
        Enabled = Enabled,
        RateHz = RateHz,
        DepthMs = DepthMs,
        Mix = Mix
    };
}

public sealed class TremoloSettings
{
    public bool Enabled { get; set; } = false;
    public float RateHz { get; set; } = 7.5f;
    public float Depth { get; set; } = 0.65f;
    public float Mix { get; set; } = 80f;
    public TremoloSettings Clone() => new()
    {
        Enabled = Enabled,
        RateHz = RateHz,
        Depth = Depth,
        Mix = Mix
    };
}

public sealed class VoicePreset
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = "Studio";
    public string Description { get; set; } = "";
    public bool BuiltIn { get; set; }
    public DspSettings Dsp { get; set; } = new();
}

public sealed class AudioDeviceInfo
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public bool IsDefault { get; set; }
    public bool IsVirtualCable { get; set; }
}

public sealed class TelemetrySnapshot
{
    public float InputPeakDb { get; set; } = -60f;
    public float InputRmsDb { get; set; } = -60f;
    public float OutputPeakDb { get; set; } = -60f;
    public float OutputRmsDb { get; set; } = -60f;
    public float CompressorGrDb { get; set; } = 0f;
    public bool GateOpen { get; set; } = true;
    public bool Clipping { get; set; }
    public bool IsRunning { get; set; }
    public bool IsRecordingTest { get; set; }
    public bool IsPlayingTest { get; set; }
    public bool HasTestRecording { get; set; }
    public float TestRecordingSeconds { get; set; }
    public int SampleRate { get; set; }
    public int EstimatedLatencyMs { get; set; }
    public float[] Waveform { get; set; } = Array.Empty<float>();
    public float[] Spectrum { get; set; } = Array.Empty<float>();
    public string? StatusMessage { get; set; }
    public string? ErrorMessage { get; set; }
}
