namespace WannMic.Audio;

public static class Presets
{
    public static List<VoicePreset> GetBuiltIn() => new()
    {
        new VoicePreset
        {
            Id = "clean",
            Name = "Clean Monitor (Dry)",
            Category = "Studio",
            Description = "Pure low-latency self-monitoring with brickwall safety limiter only.",
            BuiltIn = true,
            Dsp = DspSettings.CreateClean()
        },
        new VoicePreset
        {
            Id = "broadcast",
            Name = "Broadcast / Podcast",
            Category = "Studio",
            Description = "OBS-style noise gate, rumble suppressor, warm 3-band EQ, smooth compression, and limiter.",
            BuiltIn = true,
            Dsp = DspSettings.CreateBroadcast()
        },
        new VoicePreset
        {
            Id = "asmr",
            Name = "Warm Vocal / ASMR",
            Category = "Studio",
            Description = "Intimate proximity warmth, silky top air, gentle leveling, and a whisper of room.",
            BuiltIn = true,
            Dsp = new DspSettings
            {
                InputGain = new() { Enabled = true, GainDb = 3.5f },
                NoiseGate = new() { Enabled = false },
                NoiseSuppressor = new() { Enabled = true, HighPassHz = 65f, Strength = 30f },
                Eq3Band = new() { Enabled = true, LowGainDb = 4.5f, MidGainDb = -1.5f, HighGainDb = 4.0f },
                Compressor = new() { Enabled = true, ThresholdDb = -22f, Ratio = 2.5f, AttackMs = 18f, ReleaseMs = 220f, MakeupGainDb = 4.5f },
                Limiter = new() { Enabled = true, CeilingDb = -1.2f, ReleaseMs = 100f },
                Reverb = new() { Enabled = true, RoomSize = 0.35f, Damping = 0.65f, Width = 0.8f, Mix = 10f }
            }
        },
        new VoicePreset
        {
            Id = "singing",
            Name = "Studio Singing",
            Category = "Studio",
            Description = "Polished vocal chain with wide chorus doubler and lush studio hall reverb.",
            BuiltIn = true,
            Dsp = new DspSettings
            {
                InputGain = new() { Enabled = true, GainDb = 2f },
                NoiseGate = new() { Enabled = true, CloseThresholdDb = -52f, OpenThresholdDb = -44f, AttackMs = 10f, HoldMs = 180f, ReleaseMs = 240f },
                NoiseSuppressor = new() { Enabled = true, HighPassHz = 90f, Strength = 35f },
                Eq3Band = new() { Enabled = true, LowGainDb = 2.0f, MidGainDb = 1.0f, HighGainDb = 3.5f },
                Compressor = new() { Enabled = true, ThresholdDb = -18f, Ratio = 4.0f, AttackMs = 12f, ReleaseMs = 160f, MakeupGainDb = 4.5f },
                Limiter = new() { Enabled = true, CeilingDb = -0.8f, ReleaseMs = 80f },
                Chorus = new() { Enabled = true, RateHz = 0.85f, DepthMs = 4.0f, Mix = 22f },
                Reverb = new() { Enabled = true, RoomSize = 0.68f, Damping = 0.40f, Width = 0.92f, Mix = 26f }
            }
        },
        new VoicePreset
        {
            Id = "radio",
            Name = "Radio / Walkie-Talkie",
            Category = "Effects",
            Description = "Classic tactical comms bandpass, crunchy overdrive, and subtle radio static.",
            BuiltIn = true,
            Dsp = new DspSettings
            {
                InputGain = new() { Enabled = true, GainDb = 2f },
                NoiseGate = new() { Enabled = true, CloseThresholdDb = -44f, OpenThresholdDb = -36f, AttackMs = 8f, HoldMs = 120f, ReleaseMs = 120f },
                Compressor = new() { Enabled = true, ThresholdDb = -20f, Ratio = 6f, AttackMs = 5f, ReleaseMs = 90f, MakeupGainDb = 6f },
                Limiter = new() { Enabled = true, CeilingDb = -1.0f, ReleaseMs = 60f },
                Radio = new() { Enabled = true, Drive = 0.55f, Bandwidth = 0.45f, StaticLevel = 0.045f, Mix = 95f }
            }
        },
        new VoicePreset
        {
            Id = "demon",
            Name = "Deep Demon / Boss",
            Category = "Effects",
            Description = "Thunderous -5.5 semitone pitch drop with dark sub-bass EQ and cavernous reverb.",
            BuiltIn = true,
            Dsp = new DspSettings
            {
                InputGain = new() { Enabled = true, GainDb = 2.5f },
                NoiseGate = new() { Enabled = true, CloseThresholdDb = -46f, OpenThresholdDb = -38f, AttackMs = 10f, HoldMs = 160f, ReleaseMs = 200f },
                Eq3Band = new() { Enabled = true, LowGainDb = 6.5f, MidGainDb = 1.5f, HighGainDb = -3.0f },
                Compressor = new() { Enabled = true, ThresholdDb = -18f, Ratio = 4.5f, AttackMs = 8f, ReleaseMs = 150f, MakeupGainDb = 5f },
                Limiter = new() { Enabled = true, CeilingDb = -0.8f, ReleaseMs = 80f },
                PitchShift = new() { Enabled = true, Semitones = -5.5f, Mix = 100f },
                Reverb = new() { Enabled = true, RoomSize = 0.82f, Damping = 0.35f, Width = 0.95f, Mix = 35f }
            }
        },
        new VoicePreset
        {
            Id = "chipmunk",
            Name = "Chipmunk / Helium",
            Category = "Effects",
            Description = "Playful +7 semitone high-pitched voice with bright clarity.",
            BuiltIn = true,
            Dsp = new DspSettings
            {
                InputGain = new() { Enabled = true, GainDb = 2f },
                NoiseGate = new() { Enabled = true, CloseThresholdDb = -46f, OpenThresholdDb = -38f, AttackMs = 10f, HoldMs = 130f, ReleaseMs = 160f },
                Eq3Band = new() { Enabled = true, LowGainDb = -2.0f, MidGainDb = 1.5f, HighGainDb = 3.5f },
                Compressor = new() { Enabled = true, ThresholdDb = -18f, Ratio = 3.5f, AttackMs = 10f, ReleaseMs = 120f, MakeupGainDb = 3.5f },
                Limiter = new() { Enabled = true, CeilingDb = -1.0f, ReleaseMs = 70f },
                PitchShift = new() { Enabled = true, Semitones = 7.0f, Mix = 100f }
            }
        },
        new VoicePreset
        {
            Id = "robot",
            Name = "Cyber Robot",
            Category = "Effects",
            Description = "Metallic ring-modulated android voice with slapback resonator.",
            BuiltIn = true,
            Dsp = new DspSettings
            {
                InputGain = new() { Enabled = true, GainDb = 2f },
                NoiseGate = new() { Enabled = true, CloseThresholdDb = -45f, OpenThresholdDb = -37f, AttackMs = 8f, HoldMs = 120f, ReleaseMs = 140f },
                Compressor = new() { Enabled = true, ThresholdDb = -18f, Ratio = 5f, AttackMs = 6f, ReleaseMs = 100f, MakeupGainDb = 4.5f },
                Limiter = new() { Enabled = true, CeilingDb = -1.0f, ReleaseMs = 60f },
                Robot = new() { Enabled = true, CarrierHz = 135f, Metallic = 0.6f, Mix = 85f },
                Echo = new() { Enabled = true, DelayMs = 65f, Feedback = 0.30f, Mix = 22f }
            }
        },
        new VoicePreset
        {
            Id = "cathedral",
            Name = "Cathedral Echo",
            Category = "Effects",
            Description = "Massive cathedral hall reverb paired with atmospheric stereo echo.",
            BuiltIn = true,
            Dsp = new DspSettings
            {
                InputGain = new() { Enabled = true, GainDb = 1.5f },
                NoiseSuppressor = new() { Enabled = true, HighPassHz = 95f, Strength = 40f },
                Compressor = new() { Enabled = true, ThresholdDb = -18f, Ratio = 3f, AttackMs = 12f, ReleaseMs = 160f, MakeupGainDb = 3f },
                Limiter = new() { Enabled = true, CeilingDb = -1.0f, ReleaseMs = 80f },
                Reverb = new() { Enabled = true, RoomSize = 0.90f, Damping = 0.25f, Width = 1.0f, Mix = 48f },
                Echo = new() { Enabled = true, DelayMs = 340f, Feedback = 0.45f, Mix = 32f }
            }
        },
        new VoicePreset
        {
            Id = "alien",
            Name = "Alien / Sci-Fi",
            Category = "Effects",
            Description = "Modulated sci-fi tremolo, stereo chorus, and subtle pitch shift.",
            BuiltIn = true,
            Dsp = new DspSettings
            {
                InputGain = new() { Enabled = true, GainDb = 2f },
                Compressor = new() { Enabled = true, ThresholdDb = -18f, Ratio = 3.5f, AttackMs = 10f, ReleaseMs = 140f, MakeupGainDb = 3.5f },
                Limiter = new() { Enabled = true, CeilingDb = -1.0f, ReleaseMs = 80f },
                PitchShift = new() { Enabled = true, Semitones = 2.5f, Mix = 75f },
                Chorus = new() { Enabled = true, RateHz = 2.8f, DepthMs = 8.5f, Mix = 55f },
                Tremolo = new() { Enabled = true, RateHz = 11.5f, Depth = 0.65f, Mix = 70f },
                Reverb = new() { Enabled = true, RoomSize = 0.62f, Damping = 0.35f, Width = 0.95f, Mix = 28f }
            }
        }
    };
}
