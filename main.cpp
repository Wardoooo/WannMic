#define WIN32_LEAN_AND_MEAN
#define NOMINMAX

#include <windows.h>
#include <audioclient.h>
#include <avrt.h>
#include <conio.h>
#include <mmdeviceapi.h>
#include <mmreg.h>
#include <ksmedia.h>

#include <algorithm>
#include <atomic>
#include <cmath>
#include <cstdint>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <iostream>
#include <string>
#include <vector>

#ifndef AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM
#define AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM 0x80000000
#endif
#ifndef AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY
#define AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY 0x08000000
#endif

namespace {

// PKEY_Device_FriendlyName & KSDATAFORMAT_SUBTYPE_IEEE_FLOAT defined directly so both MSVC and MinGW link cleanly.
constexpr PROPERTYKEY kDeviceFriendlyName = {
    {0xa45c254e, 0xdf1c, 0x4efd, {0x80, 0x20, 0x67, 0xd1, 0x46, 0xa8, 0x50, 0xe0}},
    14
};

constexpr GUID kSubformatIeeeFloat = {
    0x00000003, 0x0000, 0x0010, {0x80, 0x00, 0x00, 0xaa, 0x00, 0x38, 0x9b, 0x71}
};

std::atomic<bool> g_running{true};

BOOL WINAPI ConsoleCtrlHandler(DWORD signal) {
    if (signal == CTRL_C_EVENT || signal == CTRL_BREAK_EVENT || signal == CTRL_CLOSE_EVENT) {
        g_running.store(false, std::memory_order_relaxed);
        return TRUE;
    }
    return FALSE;
}

template <typename T>
struct ComPtr {
    T* ptr = nullptr;
    ComPtr() = default;
    ~ComPtr() { Reset(); }
    ComPtr(const ComPtr&) = delete;
    ComPtr& operator=(const ComPtr&) = delete;
    ComPtr(ComPtr&& other) noexcept : ptr(other.ptr) { other.ptr = nullptr; }
    ComPtr& operator=(ComPtr&& other) noexcept {
        if (this != &other) {
            Reset();
            ptr = other.ptr;
            other.ptr = nullptr;
        }
        return *this;
    }
    void Reset() {
        if (ptr) {
            ptr->Release();
            ptr = nullptr;
        }
    }
    T** Put() {
        Reset();
        return &ptr;
    }
    T* operator->() const { return ptr; }
    explicit operator bool() const { return ptr != nullptr; }
};

struct DeviceEntry {
    std::wstring id;
    std::wstring name;
    bool isDefault = false;
};

struct Options {
    int inIndex = -1;
    int outIndex = -1;
    int latencyMs = 20;
    float gainDb = 0.0f;
    bool listOnly = false;
    bool checkOnly = false;
};

std::string WideToUtf8(const std::wstring& w) {
    if (w.empty()) return {};
    int len = WideCharToMultiByte(CP_UTF8, 0, w.c_str(), static_cast<int>(w.size()), nullptr, 0, nullptr, nullptr);
    if (len <= 0) return {};
    std::string out(static_cast<size_t>(len), '\0');
    WideCharToMultiByte(CP_UTF8, 0, w.c_str(), static_cast<int>(w.size()), out.data(), len, nullptr, nullptr);
    return out;
}

std::wstring GetDeviceName(IMMDevice* dev) {
    ComPtr<IPropertyStore> props;
    if (FAILED(dev->OpenPropertyStore(STGM_READ, props.Put()))) {
        return L"(Unknown device)";
    }
    PROPVARIANT var;
    PropVariantInit(&var);
    std::wstring name = L"(Unknown device)";
    if (SUCCEEDED(props->GetValue(kDeviceFriendlyName, &var)) && var.vt == VT_LPWSTR && var.pwszVal) {
        name = var.pwszVal;
    }
    PropVariantClear(&var);
    return name;
}

std::wstring GetDeviceId(IMMDevice* dev) {
    LPWSTR rawId = nullptr;
    if (FAILED(dev->GetId(&rawId)) || !rawId) return {};
    std::wstring id = rawId;
    CoTaskMemFree(rawId);
    return id;
}

std::vector<DeviceEntry> EnumerateDevices(IMMDeviceEnumerator* enumerator, EDataFlow flow) {
    std::vector<DeviceEntry> list;

    std::wstring defaultId;
    ComPtr<IMMDevice> defDev;
    ERole preferredRole = (flow == eCapture) ? eCommunications : eMultimedia;
    if (SUCCEEDED(enumerator->GetDefaultAudioEndpoint(flow, preferredRole, defDev.Put())) ||
        SUCCEEDED(enumerator->GetDefaultAudioEndpoint(flow, eMultimedia, defDev.Put()))) {
        defaultId = GetDeviceId(defDev.ptr);
    }

    ComPtr<IMMDeviceCollection> collection;
    if (FAILED(enumerator->EnumAudioEndpoints(flow, DEVICE_STATE_ACTIVE, collection.Put()))) {
        return list;
    }

    UINT count = 0;
    collection->GetCount(&count);
    for (UINT i = 0; i < count; ++i) {
        ComPtr<IMMDevice> dev;
        if (SUCCEEDED(collection->Item(i, dev.Put()))) {
            std::wstring id = GetDeviceId(dev.ptr);
            list.push_back(DeviceEntry{id, GetDeviceName(dev.ptr), !defaultId.empty() && id == defaultId});
        }
    }
    return list;
}

bool IsFloat32Format(const WAVEFORMATEX* fmt) {
    if (!fmt || fmt->wBitsPerSample != 32) return false;
    if (fmt->wFormatTag == WAVE_FORMAT_IEEE_FLOAT) return true;
    if (fmt->wFormatTag == WAVE_FORMAT_EXTENSIBLE && fmt->cbSize >= 22) {
        const auto* ext = reinterpret_cast<const WAVEFORMATEXTENSIBLE*>(fmt);
        return IsEqualGUID(ext->SubFormat, kSubformatIeeeFloat) != 0;
    }
    return false;
}

// Byte-aligned frame ring buffer with latency ceiling to prevent clock drift buildup.
class FrameRingBuffer {
public:
    FrameRingBuffer(size_t capacityFrames, size_t maxLatencyFrames, size_t frameBytes)
        : frameBytes_(frameBytes),
          capacity_(std::max<size_t>(capacityFrames, 512)),
          maxLatency_(std::clamp<size_t>(maxLatencyFrames, 256, capacity_)),
          data_(capacity_ * frameBytes_, 0) {}

    void Push(const uint8_t* src, size_t frames) {
        if (frames == 0) return;
        if (frames >= capacity_) {
            src += (frames - capacity_) * frameBytes_;
            frames = capacity_;
            readPos_ = 0;
            writePos_ = 0;
            count_ = 0;
        }

        size_t first = std::min(frames, capacity_ - writePos_);
        std::memcpy(data_.data() + writePos_ * frameBytes_, src, first * frameBytes_);
        size_t rem = frames - first;
        if (rem > 0) {
            std::memcpy(data_.data(), src + first * frameBytes_, rem * frameBytes_);
        }

        writePos_ = (writePos_ + frames) % capacity_;
        if (count_ + frames > capacity_) {
            size_t overflow = count_ + frames - capacity_;
            readPos_ = (readPos_ + overflow) % capacity_;
            count_ = capacity_;
        } else {
            count_ += frames;
        }

        // Clamp buffered audio so capture/render clock drift never adds latency over time.
        if (count_ > maxLatency_) {
            size_t drop = count_ - maxLatency_;
            readPos_ = (readPos_ + drop) % capacity_;
            count_ -= drop;
        }
    }

    size_t Pop(uint8_t* dst, size_t frames) {
        size_t toRead = std::min(frames, count_);
        if (toRead > 0) {
            size_t first = std::min(toRead, capacity_ - readPos_);
            std::memcpy(dst, data_.data() + readPos_ * frameBytes_, first * frameBytes_);
            size_t rem = toRead - first;
            if (rem > 0) {
                std::memcpy(dst + first * frameBytes_, data_.data(), rem * frameBytes_);
            }
            readPos_ = (readPos_ + toRead) % capacity_;
            count_ -= toRead;
        }
        if (toRead < frames) {
            std::memset(dst + toRead * frameBytes_, 0, (frames - toRead) * frameBytes_);
        }
        return toRead;
    }

private:
    size_t frameBytes_;
    size_t capacity_;
    size_t maxLatency_;
    std::vector<uint8_t> data_;
    size_t readPos_ = 0;
    size_t writePos_ = 0;
    size_t count_ = 0;
};

void PrintUsage() {
    std::cout
        << "WannMic - minimal pure-C++ Windows terminal mic monitor (hear yourself)\n"
        << "Usage:\n"
        << "  wannmic.exe [options]\n\n"
        << "Options:\n"
        << "  --list           List available microphones and outputs\n"
        << "  --in <index>     Select input microphone index (default: system default)\n"
        << "  --out <index>    Select output playback index (default: system default)\n"
        << "  --gain <dB>      Monitor gain in dB (default: 0, range: -36 to +18)\n"
        << "  --latency <ms>   WASAPI buffer in ms (default: 20, range: 10 to 100)\n"
        << "  --check          Verify WASAPI devices and exit\n"
        << "  -h, --help       Show this help\n";
}

bool ParseArgs(int argc, char** argv, Options& opt) {
    for (int i = 1; i < argc; ++i) {
        std::string arg = argv[i];
        if (arg == "-h" || arg == "--help") {
            PrintUsage();
            std::exit(0);
        } else if (arg == "--list") {
            opt.listOnly = true;
        } else if (arg == "--check") {
            opt.checkOnly = true;
        } else if (arg == "--in" && i + 1 < argc) {
            opt.inIndex = std::atoi(argv[++i]);
        } else if (arg == "--out" && i + 1 < argc) {
            opt.outIndex = std::atoi(argv[++i]);
        } else if (arg == "--latency" && i + 1 < argc) {
            opt.latencyMs = std::clamp(std::atoi(argv[++i]), 10, 100);
        } else if (arg == "--gain" && i + 1 < argc) {
            opt.gainDb = std::clamp(std::strtof(argv[++i], nullptr), -36.0f, 18.0f);
        } else {
            std::cerr << "Unknown argument: " << arg << "\n";
            PrintUsage();
            return false;
        }
    }
    return true;
}

void PrintDevices(const std::vector<DeviceEntry>& inputs, const std::vector<DeviceEntry>& outputs) {
    std::cout << "Input Microphones:\n";
    for (size_t i = 0; i < inputs.size(); ++i) {
        std::cout << "  [" << i << "] " << WideToUtf8(inputs[i].name)
                  << (inputs[i].isDefault ? " (default)" : "") << "\n";
    }
    std::cout << "\nOutput Speakers / Headphones:\n";
    for (size_t i = 0; i < outputs.size(); ++i) {
        std::cout << "  [" << i << "] " << WideToUtf8(outputs[i].name)
                  << (outputs[i].isDefault ? " (default)" : "") << "\n";
    }
}

bool ResolveDevice(
    IMMDeviceEnumerator* enumerator,
    const std::vector<DeviceEntry>& list,
    int requestedIndex,
    EDataFlow flow,
    ComPtr<IMMDevice>& outDev,
    std::wstring& outName
) {
    if (list.empty()) return false;

    int chosen = requestedIndex;
    if (chosen < 0) {
        for (size_t i = 0; i < list.size(); ++i) {
            if (list[i].isDefault) {
                chosen = static_cast<int>(i);
                break;
            }
        }
        if (chosen < 0) chosen = 0;
    }

    if (chosen >= static_cast<int>(list.size())) {
        std::cerr << "Device index " << chosen << " out of range (0-" << (list.size() - 1) << ").\n";
        return false;
    }

    if (FAILED(enumerator->GetDevice(list[static_cast<size_t>(chosen)].id.c_str(), outDev.Put()))) {
        ERole role = (flow == eCapture) ? eCommunications : eMultimedia;
        if (FAILED(enumerator->GetDefaultAudioEndpoint(flow, role, outDev.Put()))) {
            return false;
        }
    }
    outName = list[static_cast<size_t>(chosen)].name;
    return true;
}

} // namespace

int main(int argc, char** argv) {
    SetConsoleOutputCP(CP_UTF8);

    Options opt;
    if (!ParseArgs(argc, argv, opt)) return 1;

    HRESULT hr = CoInitializeEx(nullptr, COINIT_MULTITHREADED);
    if (FAILED(hr)) {
        std::cerr << "CoInitializeEx failed (0x" << std::hex << hr << ")\n";
        return 1;
    }

    auto comCleanup = []() { CoUninitialize(); };

    ComPtr<IMMDeviceEnumerator> enumerator;
    hr = CoCreateInstance(
        __uuidof(MMDeviceEnumerator),
        nullptr,
        CLSCTX_ALL,
        __uuidof(IMMDeviceEnumerator),
        reinterpret_cast<void**>(enumerator.Put())
    );
    if (FAILED(hr)) {
        std::cerr << "Failed to create MMDeviceEnumerator (0x" << std::hex << hr << ")\n";
        comCleanup();
        return 1;
    }

    auto inputs = EnumerateDevices(enumerator.ptr, eCapture);
    auto outputs = EnumerateDevices(enumerator.ptr, eRender);

    if (opt.listOnly) {
        PrintDevices(inputs, outputs);
        comCleanup();
        return 0;
    }

    if (opt.checkOnly) {
        std::cout << "WASAPI OK: " << inputs.size() << " input(s), " << outputs.size() << " output(s)\n";
        comCleanup();
        return 0;
    }

    ComPtr<IMMDevice> captureDev;
    ComPtr<IMMDevice> renderDev;
    std::wstring inName, outName;

    if (!ResolveDevice(enumerator.ptr, inputs, opt.inIndex, eCapture, captureDev, inName)) {
        std::cerr << "No active microphone input device found.\n";
        comCleanup();
        return 1;
    }
    if (!ResolveDevice(enumerator.ptr, outputs, opt.outIndex, eRender, renderDev, outName)) {
        std::cerr << "No active playback output device found.\n";
        comCleanup();
        return 1;
    }

    ComPtr<IAudioClient> renderClient;
    ComPtr<IAudioClient> captureClient;
    if (FAILED(renderDev->Activate(__uuidof(IAudioClient), CLSCTX_ALL, nullptr, reinterpret_cast<void**>(renderClient.Put()))) ||
        FAILED(captureDev->Activate(__uuidof(IAudioClient), CLSCTX_ALL, nullptr, reinterpret_cast<void**>(captureClient.Put())))) {
        std::cerr << "Failed to activate WASAPI IAudioClient.\n";
        comCleanup();
        return 1;
    }

    WAVEFORMATEX* mixFmt = nullptr;
    if (FAILED(renderClient->GetMixFormat(&mixFmt)) || !mixFmt) {
        std::cerr << "Failed to query output mix format.\n";
        comCleanup();
        return 1;
    }

    const REFERENCE_TIME bufferHns = static_cast<REFERENCE_TIME>(opt.latencyMs) * 10000;

    HANDLE renderEvent = CreateEventW(nullptr, FALSE, FALSE, nullptr);
    HANDLE captureEvent = CreateEventW(nullptr, FALSE, FALSE, nullptr);

    hr = renderClient->Initialize(
        AUDCLNT_SHAREMODE_SHARED,
        AUDCLNT_STREAMFLAGS_EVENTCALLBACK,
        bufferHns,
        0,
        mixFmt,
        nullptr
    );
    if (FAILED(hr)) {
        std::cerr << "Render Initialize failed (0x" << std::hex << hr << ")\n";
        CoTaskMemFree(mixFmt);
        CloseHandle(renderEvent);
        CloseHandle(captureEvent);
        comCleanup();
        return 1;
    }
    renderClient->SetEventHandle(renderEvent);

    // Ask WASAPI to auto-convert microphone format/sample-rate directly into the render mix format.
    DWORD captureFlags = AUDCLNT_STREAMFLAGS_EVENTCALLBACK |
                         AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM |
                         AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY;
    hr = captureClient->Initialize(
        AUDCLNT_SHAREMODE_SHARED,
        captureFlags,
        bufferHns,
        0,
        mixFmt,
        nullptr
    );
    bool captureUsesEvent = true;
    if (FAILED(hr)) {
        // Fallback without event callback for quirky drivers.
        captureUsesEvent = false;
        captureFlags = AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM | AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY;
        hr = captureClient->Initialize(
            AUDCLNT_SHAREMODE_SHARED,
            captureFlags,
            bufferHns,
            0,
            mixFmt,
            nullptr
        );
        if (FAILED(hr)) {
            std::cerr << "Capture Initialize failed (0x" << std::hex << hr << ")\n";
            CoTaskMemFree(mixFmt);
            CloseHandle(renderEvent);
            CloseHandle(captureEvent);
            comCleanup();
            return 1;
        }
    } else {
        captureClient->SetEventHandle(captureEvent);
    }

    ComPtr<IAudioRenderClient> renderSvc;
    ComPtr<IAudioCaptureClient> captureSvc;
    if (FAILED(renderClient->GetService(__uuidof(IAudioRenderClient), reinterpret_cast<void**>(renderSvc.Put()))) ||
        FAILED(captureClient->GetService(__uuidof(IAudioCaptureClient), reinterpret_cast<void**>(captureSvc.Put())))) {
        std::cerr << "Failed to acquire WASAPI capture/render services.\n";
        CoTaskMemFree(mixFmt);
        CloseHandle(renderEvent);
        CloseHandle(captureEvent);
        comCleanup();
        return 1;
    }

    UINT32 renderBufFrames = 0;
    renderClient->GetBufferSize(&renderBufFrames);

    // Pre-fill render buffer with silence so playback starts cleanly.
    BYTE* initDst = nullptr;
    if (SUCCEEDED(renderSvc->GetBuffer(renderBufFrames, &initDst))) {
        std::memset(initDst, 0, static_cast<size_t>(renderBufFrames) * mixFmt->nBlockAlign);
        renderSvc->ReleaseBuffer(renderBufFrames, AUDCLNT_BUFFERFLAGS_SILENT);
    }

    const size_t frameBytes = mixFmt->nBlockAlign;
    const size_t sampleRate = mixFmt->nSamplesPerSec;
    const size_t channels = mixFmt->nChannels;
    const bool isFloat32 = IsFloat32Format(mixFmt);

    const size_t maxLatencyFrames = std::max<size_t>(
        renderBufFrames,
        (sampleRate * static_cast<size_t>(opt.latencyMs) / 1000) * 2
    );
    FrameRingBuffer ring(sampleRate / 2, maxLatencyFrames, frameBytes);
    std::vector<uint8_t> scratch;

    SetConsoleCtrlHandler(ConsoleCtrlHandler, TRUE);

    DWORD mmcssTaskIdx = 0;
    HANDLE mmcssHandle = AvSetMmThreadCharacteristicsW(L"Pro Audio", &mmcssTaskIdx);

    if (FAILED(captureClient->Start()) || FAILED(renderClient->Start())) {
        std::cerr << "Failed to start WASAPI streams.\n";
        if (mmcssHandle) AvRevertMmThreadCharacteristics(mmcssHandle);
        CoTaskMemFree(mixFmt);
        CloseHandle(renderEvent);
        CloseHandle(captureEvent);
        comCleanup();
        return 1;
    }

    bool muted = false;
    float gainDb = opt.gainDb;
    auto gainLinear = [&]() -> float {
        return muted ? 0.0f : std::pow(10.0f, gainDb / 20.0f);
    };

    std::cout << "WannMic Live (" << sampleRate << " Hz, " << channels << "ch, " << opt.latencyMs << " ms)\n"
              << "  Mic : " << WideToUtf8(inName) << "\n"
              << "  Out : " << WideToUtf8(outName) << "\n"
              << "Controls: [m] mute  [+/-] gain (" << gainDb << " dB)  [q / Ctrl+C] quit\n"
              << std::flush;

    HANDLE waitHandles[2] = {captureEvent, renderEvent};

    while (g_running.load(std::memory_order_relaxed)) {
        if (captureUsesEvent) {
            WaitForMultipleObjects(2, waitHandles, FALSE, 25);
        } else {
            WaitForSingleObject(renderEvent, 10);
        }

        // Drain all captured mic packets into the ring buffer.
        UINT32 packetFrames = 0;
        while (SUCCEEDED(captureSvc->GetNextPacketSize(&packetFrames)) && packetFrames > 0) {
            BYTE* src = nullptr;
            UINT32 numFrames = 0;
            DWORD flags = 0;
            if (FAILED(captureSvc->GetBuffer(&src, &numFrames, &flags, nullptr, nullptr))) {
                break;
            }

            const size_t bytes = static_cast<size_t>(numFrames) * frameBytes;
            if (scratch.size() < bytes) scratch.resize(bytes);

            if ((flags & AUDCLNT_BUFFERFLAGS_SILENT) || muted) {
                std::memset(scratch.data(), 0, bytes);
                ring.Push(scratch.data(), numFrames);
            } else if (isFloat32 && std::fabs(gainDb) > 0.01f) {
                const float g = gainLinear();
                const auto* inF = reinterpret_cast<const float*>(src);
                auto* outF = reinterpret_cast<float*>(scratch.data());
                const size_t totalSamples = static_cast<size_t>(numFrames) * channels;
                for (size_t i = 0; i < totalSamples; ++i) {
                    outF[i] = std::clamp(inF[i] * g, -1.0f, 1.0f);
                }
                ring.Push(scratch.data(), numFrames);
            } else {
                ring.Push(src, numFrames);
            }

            captureSvc->ReleaseBuffer(numFrames);
        }

        // Feed available frames to the output headphones/speakers.
        UINT32 padding = 0;
        if (SUCCEEDED(renderClient->GetCurrentPadding(&padding)) && renderBufFrames > padding) {
            UINT32 avail = renderBufFrames - padding;
            BYTE* dst = nullptr;
            if (SUCCEEDED(renderSvc->GetBuffer(avail, &dst))) {
                size_t popped = ring.Pop(dst, avail);
                renderSvc->ReleaseBuffer(avail, popped == 0 ? AUDCLNT_BUFFERFLAGS_SILENT : 0);
            }
        }

        // Non-blocking keyboard controls.
        while (_kbhit()) {
            int ch = _getch();
            if (ch == 'q' || ch == 'Q' || ch == 3) {
                g_running.store(false, std::memory_order_relaxed);
            } else if (ch == 'm' || ch == 'M') {
                muted = !muted;
                std::cout << (muted ? "  [Muted]\n" : "  [Unmuted]\n");
            } else if (ch == '+' || ch == '=') {
                gainDb = std::min(18.0f, gainDb + 3.0f);
                std::cout << "  Gain: " << gainDb << " dB\n";
            } else if (ch == '-' || ch == '_') {
                gainDb = std::max(-36.0f, gainDb - 3.0f);
                std::cout << "  Gain: " << gainDb << " dB\n";
            }
        }
    }

    captureClient->Stop();
    renderClient->Stop();
    if (mmcssHandle) AvRevertMmThreadCharacteristics(mmcssHandle);
    CoTaskMemFree(mixFmt);
    CloseHandle(renderEvent);
    CloseHandle(captureEvent);
    comCleanup();
    std::cout << "Stopped.\n";
    return 0;
}
