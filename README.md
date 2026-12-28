# WannMic

A low-latency, offline Windows voice monitoring and real-time voice effects studio inspired by **OBS Studio's Audio Monitoring & Filter Rack**. Hear yourself cleanly through your headphones, apply studio broadcast filters or creative voice effects in real time, and optionally route your processed voice straight into a virtual cable (such as **VB-Audio Virtual Cable** or **VoiceMeeter**) for Discord, OBS, Zoom, or games.

Built with **.NET 8 WinForms**, **Microsoft Edge WebView2**, **NAudio WASAPI**, and a custom zero-allocation 32-bit float C# DSP engine. No account, cloud service, or subscription required.

---

## Features

### OBS-Style Self-Monitoring & Virtual Routing
- **Three monitoring modes**:
  - **Off** — live meters and Mic Check stay active while speaker monitoring is silenced.
  - **Monitor Only** — hear your live processed voice through your headphones with configurable WASAPI buffer latency (`10 ms` – `80 ms`).
  - **Monitor + Route** — hear yourself on headphones *and* simultaneously feed your processed voice into a secondary output such as **VB-Audio Virtual Cable** so Discord, OBS, or games receive your exact studio/FX voice.
- **Automatic sample-rate bridging & clock-drift clamping** — seamlessly pairs mismatched capture/render sample rates (e.g., 44.1 kHz mic to 48 kHz headset) without pitch drift or accumulating delay.
- **Mic Check Audition** — record up to 15 seconds of your effected voice in RAM and play it back with one click to test your sound without speaker feedback.

### OBS Studio Filter Rack
1. **Input Gain / Pre-Amp** (`-24 dB` to `+24 dB`) with click-free parameter smoothing.
2. **Noise Suppression & Rumble Filter** — Butterworth High-Pass Filter (`20–250 Hz`) + adaptive broadband noise-floor expander for fan/AC hum.
3. **Noise Gate** — separate Open/Close hysteresis thresholds, Attack, Hold, Release, and live `GATE OPEN` / `GATED` indicator.
4. **3-Band Studio EQ** — Low Shelf, Mid Presence Peaking, and High Shelf (`±15 dB`).
5. **Dynamics Compressor** — soft-knee compression with Ratio, Attack, Release, Makeup Gain, and a live Gain Reduction (`COMP GR`) meter.
6. **Safety Limiter** — fast brickwall ceiling to prevent painful clipping while monitoring yourself.

### Real-Time Creative Voice Effects
- **Pitch Shifter / Voice Changer** (`-12` to `+12` semitones — Deep Demon to Chipmunk)
- **Stereo Hall Reverb** (true-stereo Freeverb room/hall/cathedral)
- **Stereo Ping-Pong Echo** (damped slapback & canyon delay)
- **Cyber Robot / Ring Modulator** (ring modulation + metallic comb resonator)
- **Radio / Walkie-Talkie** (speech bandpass + overdrive + voice-gated static)
- **Stereo Chorus / Doubler** (quadrature LFO voice thickening)
- **Alien Tremolo** (stereo amplitude pulse modulation)

### Presets, Hotkeys & Tray Integration
- **10 Built-In Presets** (`Clean Monitor`, `Broadcast / Podcast`, `Warm Vocal / ASMR`, `Studio Singing`, `Radio / Walkie-Talkie`, `Deep Demon / Boss`, `Chipmunk / Helium`, `Cyber Robot`, `Cathedral Echo`, `Alien / Sci-Fi`) plus unlimited **Custom Presets** persisted to `%LOCALAPPDATA%\WannMic\settings.json`.
- **Global Windows Hotkeys** (work even while gaming or in another app):
  - `Ctrl + Shift + M` — Toggle **Hear Yourself** monitoring ON/OFF
  - `Ctrl + Shift + X` — Toggle **A/B Dry Bypass** (compare raw mic vs processed voice)
  - `Ctrl + Shift + U` — Toggle **Mute Mic**
- **Minimize to Windows System Tray** with right-click quick controls.

---

## Run from Source

Requires Windows 10/11 x64, the **.NET 8 SDK**, and the **Microsoft Edge WebView2 Evergreen Runtime** (pre-installed on Windows 11).

```powershell
dotnet restore
dotnet run
```

## Run Tests & Smoke Check

```powershell
# Run the DSP & audio pipeline unit test suite
dotnet test .\tests\WannMic.Tests\WannMic.Tests.csproj -c Release

# Build and run the desktop WebView2 smoke test
dotnet build .\WannMic.csproj -c Release
.\bin\Release\net8.0-windows\WannMic.exe --smoke-test
```

## Build Portable Release Package

To run all unit tests, publish a self-contained `win-x64` build under `out/`, verify `--smoke-test`, and produce a portable `.zip` + `SHA256SUMS.txt` under `out-release/`:

```powershell
.\scripts\package-windows.ps1
```

To regenerate the multi-resolution application icon (`branding/WannMic.ico` and `branding/WannMic.png`):

```powershell
.\scripts\build-icon.ps1
```

---

## Signal Processing Chain

```text
Microphone (WASAPI Capture)
  → Mono Downmix & Sample-Rate Resampler
  → Input Gain → Noise Suppressor (HPF + Adaptive Expander) → Noise Gate
  → 3-Band EQ → Soft-Knee Compressor
  → Pitch Shifter → Cyber Robot → Radio / Walkie-Talkie
  → Stereo Chorus → Alien Tremolo → Ping-Pong Echo → Stereo Freeverb
  → Brickwall Safety Limiter
  ├── Monitor Output (WASAPI Headphones / Speakers)
  ├── Secondary Route (Optional VB-Audio Virtual Cable / VoiceMeeter)
  └── Mic Check Buffer + Live Meters / Waveform / 24-Band Spectrum
```
