# WannMic

Minimal pure C++20 Windows terminal tool to hear yourself in real time (microphone → headphones/speakers) using native WASAPI. No UI, no third-party libraries, no fluff.

Good for white/brown noise when studying especially if you have a nice mic and nice keyboard.
ASMR helps you focus better, at least, for me. 
This script helps me review and code while suppressing my ADHD.

## Build

**MinGW-w64 (`g++`):**
```powershell
g++ -O2 -std=c++20 -Wall -Wextra main.cpp -o wannmic.exe -lole32 -lavrt
```

**MSVC (`cl` in Developer PowerShell):**
```powershell
cl /O2 /std:c++20 /EHsc /W4 main.cpp /Fe:wannmic.exe ole32.lib avrt.lib
```

**CMake:**
```powershell
cmake -S . -B build
cmake --build build --config Release
```

## Run

```powershell
.\wannmic.exe
```

### Options
- `--list` — list available Windows microphones and outputs
- `--in <index>` — pick input microphone by index
- `--out <index>` — pick output headphones/speakers by index
- `--gain <dB>` — monitor gain (`-36` to `+18` dB, default `0`)
- `--latency <ms>` — WASAPI buffer latency (`10`–`100` ms, default `20`)

### Live Keys
- `m` — mute / unmute
- `+` / `-` — adjust gain (±3 dB)
- `q` or `Ctrl+C` — quit
