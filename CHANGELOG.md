# Changelog

All notable changes to **WannMic** are documented in this file.

## [1.0.0] — Initial Release

### Added
- **OBS-Style Real-Time Voice Monitoring**: Ultra-low-latency Windows WASAPI shared-mode audio loop with instant switching between **Off**, **Monitor Only**, and **Monitor + Route** (simultaneous monitoring on headphones plus routing to virtual cables such as VB-Audio Virtual Cable or VoiceMeeter for Discord/OBS/games).
- **OBS Studio Filter Rack**:
  - Input Gain / Pre-Amp (`-24 dB` to `+24 dB`) with click-free gain smoothing
  - Noise Suppression & High-Pass Rumble Filter (20–250 Hz Butterworth HPF + adaptive broadband noise floor downward expander)
  - Noise Gate with hysteresis (separate Open/Close thresholds, Attack, Hold, Release) and live Gate Open LED
  - 3-Band Studio Equalizer (Low Shelf, Mid Presence, High Shelf)
  - Soft-Knee Dynamics Compressor with live Gain Reduction meter
  - Brickwall Safety Limiter to protect ears while monitoring
- **Real-Time Creative Voice Effects**:
  - Dual-tap crossfading Pitch Shifter (`-12` to `+12` semitones)
  - True-stereo Schroeder/Freeverb Hall Reverb
  - Stereo Ping-Pong Damped Echo
  - Cyber Robot Ring Modulator + Metallic Comb Resonator
  - Tactical Radio / Walkie-Talkie Bandpass + Overdrive + Voice-Gated Static
  - Quadrature-LFO Stereo Chorus / Doubler
  - Alien Stereo Tremolo
- **10 Built-In Voice Presets + Custom Presets**: Clean Monitor (Dry), Broadcast / Podcast, Warm Vocal / ASMR, Studio Singing, Radio / Walkie-Talkie, Deep Demon / Boss, Chipmunk / Helium, Cyber Robot, Cathedral Echo, and Alien / Sci-Fi, plus Save/Delete custom user presets persisted locally in `%LOCALAPPDATA%\WannMic\settings.json`.
- **Live Studio Metering & Mic Check**: Real-time Input/Output peak & RMS dB meters, Compressor Gain Reduction meter, 60fps Waveform & 24-band Spectrum Analyzer, and a built-in 15-second **Mic Check** record & playback auditioner.
- **Desktop Integration**: Global Windows hotkeys (`Ctrl+Shift+M` Monitor, `Ctrl+Shift+X` Dry Bypass, `Ctrl+Shift+U` Mute), System Tray mode, automatic sample-rate resampling, clock-drift latency clamping, and `--smoke-test` self-check.
