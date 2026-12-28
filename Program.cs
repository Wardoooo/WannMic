using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using WannMic.Audio;

namespace WannMic;

internal sealed class MainWindow : Form
{
    private const string AppUrl = "https://wannmic.invalid/index.html";
    private const string PipeName = "WannMic-Desktop-Activate";

    private const int WmHotKey = 0x0312;
    private const uint ModControl = 0x0002;
    private const uint ModShift = 0x0004;
    private const int HotkeyMonitorToggle = 1001;
    private const int HotkeyBypassToggle = 1002;
    private const int HotkeyMuteToggle = 1003;

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private static readonly bool SmokeMode = Environment.GetCommandLineArgs().Contains("--smoke-test");

    private readonly WebView2 _view = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(11, 14, 24) };
    private readonly AudioEngine _audio = new();
    private readonly string _profileDir;
    private AppSettings _settings;
    private readonly System.Windows.Forms.Timer _telemetryTimer = new() { Interval = 33 };
    private readonly System.Windows.Forms.Timer _saveTimer = new() { Interval = 450 };
    private readonly CancellationTokenSource? _pipeCts;
    private NotifyIcon? _trayIcon;
    private ToolStripMenuItem? _trayMonitorItem;
    private ToolStripMenuItem? _trayBypassItem;
    private ToolStripMenuItem? _trayMuteItem;
    private bool _webReady;
    private bool _reallyExiting;
    private string _lastNonOffMonitorMode = "monitor_only";

    [STAThread]
    private static void Main()
    {
        if (SmokeMode) Environment.ExitCode = 1;

        using var mutex = new Mutex(true, SmokeMode ? @"Local\WannMic-Smoke" : @"Local\WannMic-Desktop", out bool first);
        if (!first)
        {
            if (!SmokeMode && ActivatePrimaryInstance()) return;
            MessageBox.Show("WannMic is already running.", "WannMic", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new MainWindow());
    }

    private static bool ActivatePrimaryInstance()
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            client.Connect(1200);
            using var writer = new StreamWriter(client, new UTF8Encoding(false)) { AutoFlush = true };
            writer.WriteLine("__ACTIVATE__");
            return true;
        }
        catch
        {
            return false;
        }
    }

    private MainWindow()
    {
        _profileDir = SettingsStore.GetProfileDir(SmokeMode);
        _settings = SettingsStore.Load(_profileDir);
        if (_settings.MonitorMode != "off")
            _lastNonOffMonitorMode = _settings.MonitorMode;

        Text = "WannMic — Real-Time Voice Monitor & FX Studio";
        BackColor = Color.FromArgb(11, 14, 24);
        Width = 1280;
        Height = 840;
        MinimumSize = new Size(920, 620);
        StartPosition = FormStartPosition.CenterScreen;

        try
        {
            string icoPath = Path.Combine(AppContext.BaseDirectory, "branding", "WannMic.ico");
            if (File.Exists(icoPath))
                Icon = new Icon(icoPath);
            else
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        }
        catch { }

        if (SmokeMode)
        {
            Opacity = 0;
            ShowInTaskbar = false;
            var timeout = new System.Windows.Forms.Timer { Interval = 25000 };
            timeout.Tick += (_, _) => { _reallyExiting = true; Close(); };
            timeout.Start();
            FormClosed += (_, _) => timeout.Dispose();
        }
        else
        {
            SetupTrayIcon();
            _pipeCts = new CancellationTokenSource();
            _ = Task.Run(() => ListenForActivationsAsync(_pipeCts.Token));
        }

        Controls.Add(_view);

        _telemetryTimer.Tick += (_, _) => PushTelemetry();
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            if (!SmokeMode) SettingsStore.Save(_profileDir, _settings);
        };

        HandleCreated += (_, _) =>
        {
            EnableDarkTitleBar();
            if (!SmokeMode) RegisterGlobalHotkeys();
        };

        Shown += OnWindowShown;
        FormClosing += OnWindowClosing;
        FormClosed += OnWindowClosed;
    }

    private void EnableDarkTitleBar()
    {
        try
        {
            int dark = 1;
            _ = DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int));
        }
        catch { }
    }

    private void RegisterGlobalHotkeys()
    {
        try
        {
            RegisterHotKey(Handle, HotkeyMonitorToggle, ModControl | ModShift, (uint)Keys.M);
            RegisterHotKey(Handle, HotkeyBypassToggle, ModControl | ModShift, (uint)Keys.X);
            RegisterHotKey(Handle, HotkeyMuteToggle, ModControl | ModShift, (uint)Keys.U);
        }
        catch { }
    }

    private void UnregisterGlobalHotkeys()
    {
        try
        {
            UnregisterHotKey(Handle, HotkeyMonitorToggle);
            UnregisterHotKey(Handle, HotkeyBypassToggle);
            UnregisterHotKey(Handle, HotkeyMuteToggle);
        }
        catch { }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmHotKey)
        {
            int id = m.WParam.ToInt32();
            if (id == HotkeyMonitorToggle) ToggleMonitorMode();
            else if (id == HotkeyBypassToggle) ToggleBypass();
            else if (id == HotkeyMuteToggle) ToggleMute();
        }
        base.WndProc(ref m);
    }

    private void SetupTrayIcon()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Open WannMic", null, (_, _) => RestoreFromTray());
        menu.Items.Add(new ToolStripSeparator());

        _trayMonitorItem = new ToolStripMenuItem("Hear Yourself (Monitor)", null, (_, _) => ToggleMonitorMode())
        {
            Checked = _settings.MonitorMode != "off"
        };
        _trayBypassItem = new ToolStripMenuItem("Bypass Effects (Dry)", null, (_, _) => ToggleBypass())
        {
            Checked = _settings.BypassAll
        };
        _trayMuteItem = new ToolStripMenuItem("Mute Microphone", null, (_, _) => ToggleMute())
        {
            Checked = _settings.MuteInput
        };

        menu.Items.Add(_trayMonitorItem);
        menu.Items.Add(_trayBypassItem);
        menu.Items.Add(_trayMuteItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit WannMic", null, (_, _) =>
        {
            _reallyExiting = true;
            Close();
        });

        _trayIcon = new NotifyIcon
        {
            Icon = Icon ?? SystemIcons.Application,
            Text = "WannMic — Real-Time Voice Monitor",
            ContextMenuStrip = menu,
            Visible = true
        };
        _trayIcon.DoubleClick += (_, _) => RestoreFromTray();
    }

    private void SyncTrayMenu()
    {
        if (_trayMonitorItem != null) _trayMonitorItem.Checked = _settings.MonitorMode != "off";
        if (_trayBypassItem != null) _trayBypassItem.Checked = _settings.BypassAll;
        if (_trayMuteItem != null) _trayMuteItem.Checked = _settings.MuteInput;
    }

    private void RestoreFromTray()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }

    private async void OnWindowShown(object? sender, EventArgs e)
    {
        try
        {
            string webData = Path.Combine(_profileDir, "WebView2");
            Directory.CreateDirectory(webData);
            var env = await CoreWebView2Environment.CreateAsync(null, webData);
            await _view.EnsureCoreWebView2Async(env);

            var core = _view.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.AreDevToolsEnabled = true;

            string uiDir = Path.Combine(AppContext.BaseDirectory, "ui");
            core.SetVirtualHostNameToFolderMapping("wannmic.invalid", uiDir, CoreWebView2HostResourceAccessKind.Allow);
            core.WebMessageReceived += OnWebMessageReceived;

            core.Navigate(AppUrl);
        }
        catch (Exception ex)
        {
            if (SmokeMode)
            {
                Console.Error.WriteLine($"WebView2 init error: {ex}");
                _reallyExiting = true;
                Close();
            }
            else
            {
                MessageBox.Show($"Failed to initialize WebView2 UI:\n{ex.Message}", "WannMic", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private void OnWindowClosing(object? sender, FormClosingEventArgs e)
    {
        if (!SmokeMode && !_reallyExiting && _settings.MinimizeToTray && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            return;
        }
    }

    private void OnWindowClosed(object? sender, FormClosedEventArgs e)
    {
        _telemetryTimer.Stop();
        _saveTimer.Stop();
        if (!SmokeMode)
        {
            SettingsStore.Save(_profileDir, _settings);
            UnregisterGlobalHotkeys();
        }
        try { _pipeCts?.Cancel(); } catch { }
        _pipeCts?.Dispose();
        _audio.Dispose();
        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
        }
    }

    private async Task ListenForActivationsAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var server = new NamedPipeServerStream(PipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await server.WaitForConnectionAsync(ct);
                using var reader = new StreamReader(server, Encoding.UTF8);
                _ = await reader.ReadLineAsync(ct);
                if (!IsDisposed) BeginInvoke(RestoreFromTray);
            }
            catch (OperationCanceledException) { break; }
            catch { await Task.Delay(300, ct); }
        }
    }

    private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            using var doc = JsonDocument.Parse(e.WebMessageAsJson);
            var root = doc.RootElement;
            if (!root.TryGetProperty("type", out var typeProp)) return;
            string type = typeProp.GetString() ?? "";

            switch (type)
            {
                case "ready":
                    HandleUiReady();
                    break;
                case "refreshDevices":
                    SendDevices();
                    break;
                case "updateDsp":
                    if (root.TryGetProperty("dsp", out var dspEl))
                    {
                        var updated = JsonSerializer.Deserialize<DspSettings>(dspEl.GetRawText(), SettingsStore.JsonOptions);
                        if (updated != null)
                        {
                            _settings.Dsp = updated;
                            if (root.TryGetProperty("activePresetId", out var pId))
                                _settings.ActivePresetId = pId.GetString() ?? "";
                            _audio.ApplyRuntimeSettings(_settings);
                            ScheduleSave();
                        }
                    }
                    break;
                case "updateRouting":
                    HandleUpdateRouting(root);
                    break;
                case "startAudio":
                    StartAudioAndNotify();
                    break;
                case "stopAudio":
                    _audio.Stop();
                    PushTelemetry();
                    break;
                case "applyPreset":
                    if (root.TryGetProperty("presetId", out var presetIdEl))
                        ApplyPreset(presetIdEl.GetString() ?? "");
                    break;
                case "savePreset":
                    if (root.TryGetProperty("name", out var nameEl))
                    {
                        string name = (nameEl.GetString() ?? "").Trim();
                        string desc = root.TryGetProperty("description", out var descEl) ? (descEl.GetString() ?? "").Trim() : "Custom voice chain";
                        SaveCustomPreset(name, desc);
                    }
                    break;
                case "deletePreset":
                    if (root.TryGetProperty("presetId", out var delEl))
                        DeleteCustomPreset(delEl.GetString() ?? "");
                    break;
                case "resetDsp":
                    _settings.Dsp = DspSettings.CreateClean();
                    _settings.ActivePresetId = "clean";
                    _audio.ApplyRuntimeSettings(_settings);
                    ScheduleSave();
                    SendStateSync();
                    break;
                case "testRecordStart":
                    _audio.StartTestRecording();
                    PushTelemetry();
                    break;
                case "testRecordStop":
                    _audio.StopTestRecording();
                    PushTelemetry();
                    break;
                case "testPlayToggle":
                    _audio.ToggleTestPlayback();
                    PushTelemetry();
                    break;
                case "testClear":
                    _audio.ClearTestRecording();
                    PushTelemetry();
                    break;
                case "smokeOk":
                    if (SmokeMode)
                    {
                        Environment.ExitCode = 0;
                        _reallyExiting = true;
                        BeginInvoke(Close);
                    }
                    break;
            }
        }
        catch
        {
        }
    }

    private void HandleUiReady()
    {
        _webReady = true;
        var (inputs, outputs) = AudioEngine.EnumerateDevices();

        // Populate sensible defaults if none saved yet
        if (string.IsNullOrWhiteSpace(_settings.InputDeviceId))
            _settings.InputDeviceId = inputs.FirstOrDefault(d => d.IsDefault)?.Id ?? inputs.FirstOrDefault()?.Id;
        if (string.IsNullOrWhiteSpace(_settings.MonitorDeviceId))
            _settings.MonitorDeviceId = outputs.FirstOrDefault(d => d.IsDefault)?.Id ?? outputs.FirstOrDefault()?.Id;

        if (!SmokeMode && _settings.AutoStartMonitoring && inputs.Count > 0 && outputs.Count > 0)
        {
            _audio.Start(_settings, out _);
        }
        else
        {
            _audio.ApplyRuntimeSettings(_settings);
        }

        SyncTrayMenu();

        var allPresets = BuildPresetList();
        PostJson(new
        {
            type = "init",
            smokeMode = SmokeMode,
            settings = _settings,
            devices = new { inputs, outputs },
            presets = allPresets,
            telemetry = _audio.GetTelemetry(),
            hotkeys = new
            {
                monitor = "Ctrl+Shift+M",
                bypass = "Ctrl+Shift+X",
                mute = "Ctrl+Shift+U"
            }
        });

        _telemetryTimer.Start();
    }

    private void HandleUpdateRouting(JsonElement root)
    {
        bool needRestart = false;

        if (root.TryGetProperty("inputDeviceId", out var inEl))
        {
            string? next = inEl.GetString();
            if (!string.Equals(_settings.InputDeviceId, next, StringComparison.Ordinal))
            {
                _settings.InputDeviceId = next;
                needRestart = true;
            }
        }

        if (root.TryGetProperty("monitorDeviceId", out var monEl))
        {
            string? next = monEl.GetString();
            if (!string.Equals(_settings.MonitorDeviceId, next, StringComparison.Ordinal))
            {
                _settings.MonitorDeviceId = next;
                needRestart = true;
            }
        }

        if (root.TryGetProperty("secondaryDeviceId", out var secEl))
        {
            string? next = secEl.GetString();
            if (string.IsNullOrWhiteSpace(next)) next = null;
            if (!string.Equals(_settings.SecondaryDeviceId, next, StringComparison.Ordinal))
            {
                _settings.SecondaryDeviceId = next;
                needRestart = true;
            }
        }

        if (root.TryGetProperty("bufferMs", out var bufEl))
        {
            int next = Math.Clamp(bufEl.GetInt32(), 10, 100);
            if (_settings.BufferMs != next)
            {
                _settings.BufferMs = next;
                needRestart = true;
            }
        }

        if (root.TryGetProperty("monitorMode", out var modeEl))
        {
            string mode = modeEl.GetString() ?? "monitor_only";
            _settings.MonitorMode = mode;
            if (mode != "off") _lastNonOffMonitorMode = mode;
        }

        if (root.TryGetProperty("muteInput", out var muteEl))
            _settings.MuteInput = muteEl.GetBoolean();

        if (root.TryGetProperty("bypassAll", out var bypassEl))
            _settings.BypassAll = bypassEl.GetBoolean();

        if (root.TryGetProperty("monitorVolumeDb", out var mVolEl))
            _settings.MonitorVolumeDb = (float)mVolEl.GetDouble();

        if (root.TryGetProperty("secondaryVolumeDb", out var sVolEl))
            _settings.SecondaryVolumeDb = (float)sVolEl.GetDouble();

        if (root.TryGetProperty("minimizeToTray", out var trayEl))
            _settings.MinimizeToTray = trayEl.GetBoolean();

        if (root.TryGetProperty("autoStartMonitoring", out var autoEl))
            _settings.AutoStartMonitoring = autoEl.GetBoolean();

        _audio.ApplyRuntimeSettings(_settings);
        SyncTrayMenu();
        ScheduleSave();

        if (needRestart && _audio.IsRunning && !SmokeMode)
        {
            StartAudioAndNotify();
        }
        else
        {
            PushTelemetry();
        }
    }

    private void StartAudioAndNotify()
    {
        if (SmokeMode) return;
        bool ok = _audio.Start(_settings, out string? error);
        if (!ok && !string.IsNullOrEmpty(error))
        {
            PostJson(new { type = "toast", level = "error", message = error });
        }
        PushTelemetry();
    }

    private void ToggleMonitorMode()
    {
        _settings.MonitorMode = _settings.MonitorMode == "off" ? _lastNonOffMonitorMode : "off";
        _audio.ApplyRuntimeSettings(_settings);
        SyncTrayMenu();
        ScheduleSave();
        SendStateSync();
    }

    private void ToggleBypass()
    {
        _settings.BypassAll = !_settings.BypassAll;
        _audio.ApplyRuntimeSettings(_settings);
        SyncTrayMenu();
        ScheduleSave();
        SendStateSync();
    }

    private void ToggleMute()
    {
        _settings.MuteInput = !_settings.MuteInput;
        _audio.ApplyRuntimeSettings(_settings);
        SyncTrayMenu();
        ScheduleSave();
        SendStateSync();
    }

    private void ApplyPreset(string presetId)
    {
        var preset = BuildPresetList().FirstOrDefault(p => p.Id == presetId);
        if (preset == null) return;
        _settings.Dsp = preset.Dsp.Clone();
        _settings.ActivePresetId = preset.Id;
        _audio.ApplyRuntimeSettings(_settings);
        ScheduleSave();
        SendStateSync();
    }

    private void SaveCustomPreset(string name, string description)
    {
        if (string.IsNullOrWhiteSpace(name)) return;
        string id = "custom-" + Guid.NewGuid().ToString("N")[..8];
        var preset = new VoicePreset
        {
            Id = id,
            Name = name,
            Category = "Custom",
            Description = string.IsNullOrWhiteSpace(description) ? "Saved custom voice rack" : description,
            BuiltIn = false,
            Dsp = _settings.Dsp.Clone()
        };
        _settings.CustomPresets.Add(preset);
        _settings.ActivePresetId = id;
        ScheduleSave();
        SendStateSync();
    }

    private void DeleteCustomPreset(string presetId)
    {
        _settings.CustomPresets.RemoveAll(p => p.Id == presetId);
        if (_settings.ActivePresetId == presetId)
            _settings.ActivePresetId = "";
        ScheduleSave();
        SendStateSync();
    }

    private List<VoicePreset> BuildPresetList()
    {
        var list = Presets.GetBuiltIn();
        list.AddRange(_settings.CustomPresets);
        return list;
    }

    private void SendDevices()
    {
        var (inputs, outputs) = AudioEngine.EnumerateDevices();
        PostJson(new { type = "devices", devices = new { inputs, outputs } });
    }

    private void SendStateSync()
    {
        PostJson(new
        {
            type = "state",
            settings = _settings,
            presets = BuildPresetList(),
            telemetry = _audio.GetTelemetry()
        });
    }

    private void PushTelemetry()
    {
        if (!_webReady || !Visible || WindowState == FormWindowState.Minimized) return;
        PostJson(new { type = "telemetry", telemetry = _audio.GetTelemetry() });
    }

    private void ScheduleSave()
    {
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private void PostJson(object payload)
    {
        if (!_webReady || _view.CoreWebView2 == null) return;
        try
        {
            string json = JsonSerializer.Serialize(payload, SettingsStore.JsonOptions);
            _view.CoreWebView2.PostWebMessageAsJson(json);
        }
        catch { }
    }
}
