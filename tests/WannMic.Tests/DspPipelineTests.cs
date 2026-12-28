using WannMic.Audio;
using WannMic.Audio.Effects;
using Xunit;

namespace WannMic.Tests;

public class DspPipelineTests
{
    private const int SampleRate = 48000;

    private static float[] GenerateSine(float freqHz, float amp, int samples, int sampleRate = SampleRate)
    {
        var buf = new float[samples];
        for (int i = 0; i < samples; i++)
            buf[i] = amp * MathF.Sin(2f * MathF.PI * freqHz * i / sampleRate);
        return buf;
    }

    private static float ComputeRms(ReadOnlySpan<float> data)
    {
        double sum = 0;
        for (int i = 0; i < data.Length; i++)
            sum += data[i] * data[i];
        return (float)Math.Sqrt(sum / Math.Max(1, data.Length));
    }

    [Fact]
    public void NoiseGate_ClosesOnQuietNoiseAndOpensOnSpeech()
    {
        var gate = new NoiseGateEffect();
        var s = new NoiseGateSettings
        {
            Enabled = true,
            CloseThresholdDb = -40f,
            OpenThresholdDb = -30f,
            AttackMs = 5f,
            HoldMs = 20f,
            ReleaseMs = 30f
        };

        // Feed quiet -55 dB signal for 0.3s -> gate should close
        float quietAmp = DspUtils.DbToLinear(-55f);
        var quietOut = new float[SampleRate / 3];
        for (int i = 0; i < quietOut.Length; i++)
            quietOut[i] = gate.Process(quietAmp * MathF.Sin(2f * MathF.PI * 300f * i / SampleRate), SampleRate, s);

        Assert.False(gate.IsOpen);
        float tailRms = ComputeRms(quietOut.AsSpan(quietOut.Length - 2000));
        Assert.True(tailRms < quietAmp * 0.25f, $"Expected gate attenuation, got RMS {tailRms}");

        // Feed loud -12 dB speech tone -> gate should open quickly
        float loudAmp = DspUtils.DbToLinear(-12f);
        var loudOut = new float[SampleRate / 5];
        for (int i = 0; i < loudOut.Length; i++)
            loudOut[i] = gate.Process(loudAmp * MathF.Sin(2f * MathF.PI * 440f * i / SampleRate), SampleRate, s);

        Assert.True(gate.IsOpen);
        float openRms = ComputeRms(loudOut.AsSpan(loudOut.Length - 2000));
        Assert.True(openRms > loudAmp * 0.55f, $"Expected open gate output, got RMS {openRms}");
    }

    [Fact]
    public void NoiseSuppressor_AttenuatesSubBassRumbleWhilePassingVoice()
    {
        var sup = new NoiseSuppressorEffect();
        var s = new NoiseSuppressorSettings { Enabled = true, HighPassHz = 120f, Strength = 0f };

        var rumble = GenerateSine(30f, 0.5f, 8000);
        var rumbleOut = new float[rumble.Length];
        for (int i = 0; i < rumble.Length; i++)
            rumbleOut[i] = sup.Process(rumble[i], SampleRate, s);

        sup.Reset();
        var voice = GenerateSine(1000f, 0.5f, 8000);
        var voiceOut = new float[voice.Length];
        for (int i = 0; i < voice.Length; i++)
            voiceOut[i] = sup.Process(voice[i], SampleRate, s);

        float rumbleRms = ComputeRms(rumbleOut.AsSpan(2000));
        float voiceRms = ComputeRms(voiceOut.AsSpan(2000));
        Assert.True(rumbleRms < voiceRms * 0.2f, $"Rumble RMS {rumbleRms} should be strongly below Voice RMS {voiceRms}");
    }

    [Fact]
    public void Compressor_ReducesLoudPeaksAndReportsGainReduction()
    {
        var comp = new CompressorEffect();
        var s = new CompressorSettings
        {
            Enabled = true,
            ThresholdDb = -20f,
            Ratio = 6f,
            AttackMs = 5f,
            ReleaseMs = 80f,
            MakeupGainDb = 0f
        };

        var loud = GenerateSine(440f, 0.8f, 8000);
        var output = new float[loud.Length];
        for (int i = 0; i < loud.Length; i++)
            output[i] = comp.Process(loud[i], SampleRate, s);

        Assert.True(comp.GainReductionDb > 5f, $"Expected >5 dB GR, got {comp.GainReductionDb}");
        Assert.True(ComputeRms(output.AsSpan(2000)) < ComputeRms(loud.AsSpan(2000)) * 0.6f);
    }

    [Fact]
    public void Limiter_EnforcesStrictCeilingOnHotSignal()
    {
        var lim = new LimiterEffect();
        var s = new LimiterSettings { Enabled = true, CeilingDb = -3f, ReleaseMs = 50f };
        float ceiling = DspUtils.DbToLinear(-3f);

        for (int i = 0; i < 4000; i++)
        {
            float l = 2.5f * MathF.Sin(2f * MathF.PI * 500f * i / SampleRate);
            float r = -2.2f * MathF.Cos(2f * MathF.PI * 500f * i / SampleRate);
            lim.ProcessStereo(ref l, ref r, SampleRate, s);

            Assert.InRange(l, -ceiling - 1e-4f, ceiling + 1e-4f);
            Assert.InRange(r, -ceiling - 1e-4f, ceiling + 1e-4f);
        }
    }

    [Fact]
    public void ReverbAndEcho_ProduceDecayingStereoTailAfterImpulse()
    {
        var reverb = new ReverbEffect();
        var revSet = new ReverbSettings { Enabled = true, RoomSize = 0.75f, Damping = 0.4f, Width = 0.9f, Mix = 50f };

        float tailEnergyRev = 0f;
        for (int i = 0; i < 12000; i++)
        {
            float l = i == 0 ? 1f : 0f;
            float r = i == 0 ? 1f : 0f;
            reverb.ProcessStereo(ref l, ref r, SampleRate, revSet);
            if (i > 2000) tailEnergyRev += l * l + r * r;
        }
        Assert.True(tailEnergyRev > 1e-4f, "Expected audible reverb tail after impulse");

        var echo = new EchoEffect();
        var echoSet = new EchoSettings { Enabled = true, DelayMs = 100f, Feedback = 0.5f, Mix = 60f };
        int delayIdx = (int)(0.100f * SampleRate);
        float maxAtEcho = 0f;
        for (int i = 0; i < delayIdx + 1000; i++)
        {
            float l = i == 10 ? 0.9f : 0f;
            float r = i == 10 ? 0.9f : 0f;
            echo.ProcessStereo(ref l, ref r, SampleRate, echoSet);
            if (i >= delayIdx && i <= delayIdx + 25)
                maxAtEcho = MathF.Max(maxAtEcho, MathF.Abs(l));
        }
        Assert.True(maxAtEcho > 0.2f, $"Expected echo repeat near sample {delayIdx}, got {maxAtEcho}");
    }

    [Fact]
    public void PitchShifter_ProducesCleanAudioAcrossSemitoneRange()
    {
        var shifter = new PitchShifterEffect();
        var input = GenerateSine(220f, 0.5f, 8000);

        foreach (float st in new[] { -7f, -3f, 4f, 9f })
        {
            shifter.Reset();
            var s = new PitchShiftSettings { Enabled = true, Semitones = st, Mix = 100f };
            var output = new float[input.Length];
            for (int i = 0; i < input.Length; i++)
            {
                output[i] = shifter.Process(input[i], SampleRate, s);
                Assert.False(float.IsNaN(output[i]) || float.IsInfinity(output[i]));
            }
            float rms = ComputeRms(output.AsSpan(3000));
            Assert.True(rms > 0.15f, $"Pitch shifter at {st} st produced too low RMS: {rms}");
        }
    }

    [Fact]
    public void RingBuffer_ClampsLatencyCeilingAndMaintainsOrder()
    {
        var ring = new FloatRingBuffer(capacitySamples: 2048, maxBufferedSamples: 512);
        var src = new float[800];
        for (int i = 0; i < src.Length; i++) src[i] = i;

        ring.Write(src);
        Assert.True(ring.Count <= 512, $"Expected ring count <= 512, got {ring.Count}");

        var dst = new float[512];
        int read = ring.Read(dst);
        Assert.Equal(512, read);
        // Should contain the most recent 512 samples (indices 288..799)
        Assert.Equal(288f, dst[0]);
        Assert.Equal(799f, dst[511]);
    }

    [Fact]
    public void LinearResampler_Converts44100To48000Accurately()
    {
        var resampler = new LinearResampler();
        var input = GenerateSine(440f, 0.6f, 4410, 44100); // 100ms @ 44.1 kHz
        var output = new float[6000];

        int count = resampler.Resample(input, 44100, 48000, output);
        Assert.InRange(count, 4780, 4815); // ~4800 samples for 100ms @ 48 kHz
        float rms = ComputeRms(output.AsSpan(100, count - 200));
        Assert.InRange(rms, 0.35f, 0.50f);
    }

    [Fact]
    public void DspChain_AllBuiltInPresetsRunCleanlyWithBypassAndMute()
    {
        var chain = new DspChain();
        var input = GenerateSine(260f, 0.35f, 4800);
        var stereo = new float[input.Length * 2];

        var presets = Presets.GetBuiltIn();
        Assert.True(presets.Count >= 10);

        foreach (var preset in presets)
        {
            chain.Reset();
            chain.UpdateSettings(preset.Dsp, muteInput: false, bypassAll: false);
            chain.ProcessBlock(input, stereo, SampleRate);

            for (int i = 0; i < stereo.Length; i++)
            {
                Assert.False(float.IsNaN(stereo[i]) || float.IsInfinity(stereo[i]),
                    $"Preset '{preset.Name}' produced invalid float at sample {i}");
            }

            var snap = new TelemetrySnapshot();
            chain.FillTelemetry(snap);
            Assert.True(snap.OutputPeakDb > -55f, $"Preset '{preset.Name}' produced silent output");
            Assert.Equal(24, snap.Spectrum.Length);
            Assert.Equal(96, snap.Waveform.Length);
        }

        // Verify Mute silences output
        chain.UpdateSettings(DspSettings.CreateBroadcast(), muteInput: true, bypassAll: false);
        chain.Reset();
        chain.ProcessBlock(input, stereo, SampleRate);
        Assert.True(ComputeRms(stereo) < 1e-4f, "Expected muted output to be silent");
    }
}
