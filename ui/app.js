(() => {
  const post = (payload) => {
    if (window.chrome && window.chrome.webview) {
      window.chrome.webview.postMessage(payload);
    }
  };

  // Module schema matching C# DspSettings (camelCase JSON)
  const FX_MODULES = [
    {
      key: "inputGain",
      group: "studio",
      tag: "OBS",
      title: "Input Gain / Pre-Amp",
      desc: "Boost quiet mics or pad hot interfaces before filters.",
      params: [
        { key: "gainDb", label: "Gain", min: -24, max: 24, step: 0.5, fmt: (v) => `${v >= 0 ? "+" : ""}${v.toFixed(1)} dB` }
      ]
    },
    {
      key: "noiseSuppressor",
      group: "studio",
      tag: "OBS",
      title: "Noise Suppression & Rumble",
      desc: "High-pass filter cuts desk thumps + adaptive fan hum reducer.",
      params: [
        { key: "highPassHz", label: "High-Pass Cutoff", min: 20, max: 250, step: 5, fmt: (v) => `${Math.round(v)} Hz` },
        { key: "strength", label: "Suppression Strength", min: 0, max: 100, step: 1, fmt: (v) => `${Math.round(v)}%` }
      ]
    },
    {
      key: "noiseGate",
      group: "studio",
      tag: "OBS",
      title: "Noise Gate",
      desc: "Silences keyboard clicks & background noise between phrases.",
      params: [
        { key: "closeThresholdDb", label: "Close Threshold", min: -70, max: -5, step: 1, fmt: (v) => `${Math.round(v)} dB` },
        { key: "openThresholdDb", label: "Open Threshold", min: -65, max: 0, step: 1, fmt: (v) => `${Math.round(v)} dB` },
        { key: "attackMs", label: "Attack Time", min: 1, max: 100, step: 1, fmt: (v) => `${Math.round(v)} ms` },
        { key: "holdMs", label: "Hold Time", min: 10, max: 500, step: 10, fmt: (v) => `${Math.round(v)} ms` },
        { key: "releaseMs", label: "Release Time", min: 20, max: 600, step: 10, fmt: (v) => `${Math.round(v)} ms` }
      ]
    },
    {
      key: "eq3Band",
      group: "studio",
      tag: "OBS",
      title: "3-Band Studio EQ",
      desc: "Shape vocal warmth, mid clarity, and broadcast air.",
      params: [
        { key: "lowGainDb", label: "Low Shelf (Bass)", min: -15, max: 15, step: 0.5, fmt: (v) => `${v >= 0 ? "+" : ""}${v.toFixed(1)} dB` },
        { key: "midGainDb", label: "Mid Presence", min: -15, max: 15, step: 0.5, fmt: (v) => `${v >= 0 ? "+" : ""}${v.toFixed(1)} dB` },
        { key: "highGainDb", label: "High Shelf (Air)", min: -15, max: 15, step: 0.5, fmt: (v) => `${v >= 0 ? "+" : ""}${v.toFixed(1)} dB` }
      ]
    },
    {
      key: "compressor",
      group: "studio",
      tag: "OBS",
      title: "Dynamics Compressor",
      desc: "Evens out whispers and loud shouts for pro broadcast punch.",
      params: [
        { key: "thresholdDb", label: "Threshold", min: -40, max: 0, step: 0.5, fmt: (v) => `${v.toFixed(1)} dB` },
        { key: "ratio", label: "Ratio", min: 1, max: 16, step: 0.5, fmt: (v) => `${v.toFixed(1)} : 1` },
        { key: "attackMs", label: "Attack", min: 1, max: 80, step: 1, fmt: (v) => `${Math.round(v)} ms` },
        { key: "releaseMs", label: "Release", min: 20, max: 600, step: 10, fmt: (v) => `${Math.round(v)} ms` },
        { key: "makeupGainDb", label: "Makeup Gain", min: 0, max: 18, step: 0.5, fmt: (v) => `+${v.toFixed(1)} dB` }
      ]
    },
    {
      key: "limiter",
      group: "studio",
      tag: "OBS",
      title: "Safety Limiter",
      desc: "Brickwall ear-protection ceiling prevents sudden clipping.",
      params: [
        { key: "ceilingDb", label: "Ceiling", min: -12, max: -0.2, step: 0.2, fmt: (v) => `${v.toFixed(1)} dB` },
        { key: "releaseMs", label: "Release", min: 15, max: 350, step: 5, fmt: (v) => `${Math.round(v)} ms` }
      ]
    },
    {
      key: "pitchShift",
      group: "creative",
      tag: "FX",
      title: "Pitch Shifter / Voice Changer",
      desc: "Real-time deep demon (-12) to chipmunk (+12) pitch shift.",
      params: [
        { key: "semitones", label: "Pitch Shift", min: -12, max: 12, step: 0.5, fmt: (v) => `${v > 0 ? "+" : ""}${v.toFixed(1)} st` },
        { key: "mix", label: "Wet Mix", min: 0, max: 100, step: 1, fmt: (v) => `${Math.round(v)}%` }
      ]
    },
    {
      key: "reverb",
      group: "creative",
      tag: "FX",
      title: "Stereo Hall Reverb",
      desc: "True stereo Freeverb room, studio hall, and cathedral space.",
      params: [
        { key: "roomSize", label: "Room Size", min: 0, max: 1, step: 0.02, fmt: (v) => `${Math.round(v * 100)}%` },
        { key: "damping", label: "High Damping", min: 0, max: 1, step: 0.02, fmt: (v) => `${Math.round(v * 100)}%` },
        { key: "width", label: "Stereo Width", min: 0, max: 1, step: 0.02, fmt: (v) => `${Math.round(v * 100)}%` },
        { key: "mix", label: "Wet Mix", min: 0, max: 100, step: 1, fmt: (v) => `${Math.round(v)}%` }
      ]
    },
    {
      key: "echo",
      group: "creative",
      tag: "FX",
      title: "Stereo Ping-Pong Echo",
      desc: "Warm analog-damped slapback and canyon delay repeats.",
      params: [
        { key: "delayMs", label: "Delay Time", min: 40, max: 800, step: 5, fmt: (v) => `${Math.round(v)} ms` },
        { key: "feedback", label: "Feedback", min: 0, max: 0.82, step: 0.02, fmt: (v) => `${Math.round(v * 100)}%` },
        { key: "mix", label: "Wet Mix", min: 0, max: 100, step: 1, fmt: (v) => `${Math.round(v)}%` }
      ]
    },
    {
      key: "robot",
      group: "creative",
      tag: "FX",
      title: "Cyber Robot / Ring Mod",
      desc: "Sci-fi ring modulation blended with a metallic comb resonator.",
      params: [
        { key: "carrierHz", label: "Carrier Pitch", min: 30, max: 500, step: 5, fmt: (v) => `${Math.round(v)} Hz` },
        { key: "metallic", label: "Metallic Resonance", min: 0, max: 0.85, step: 0.02, fmt: (v) => `${Math.round(v * 100)}%` },
        { key: "mix", label: "Wet Mix", min: 0, max: 100, step: 1, fmt: (v) => `${Math.round(v)}%` }
      ]
    },
    {
      key: "radio",
      group: "creative",
      tag: "FX",
      title: "Radio / Walkie-Talkie",
      desc: "Tactical comms bandpass, gritty drive, and voice-gated static.",
      params: [
        { key: "drive", label: "Overdrive Grit", min: 0, max: 1, step: 0.02, fmt: (v) => `${Math.round(v * 100)}%` },
        { key: "bandwidth", label: "Band Width", min: 0, max: 1, step: 0.02, fmt: (v) => `${Math.round(v * 100)}%` },
        { key: "staticLevel", label: "Radio Static", min: 0, max: 0.2, step: 0.005, fmt: (v) => `${Math.round(v * 500)}%` },
        { key: "mix", label: "Wet Mix", min: 0, max: 100, step: 1, fmt: (v) => `${Math.round(v)}%` }
      ]
    },
    {
      key: "chorus",
      group: "creative",
      tag: "FX",
      title: "Stereo Chorus / Doubler",
      desc: "Quadrature LFO stereo voice thickening for singing & streaming.",
      params: [
        { key: "rateHz", label: "LFO Rate", min: 0.2, max: 6, step: 0.1, fmt: (v) => `${v.toFixed(1)} Hz` },
        { key: "depthMs", label: "Mod Depth", min: 1, max: 14, step: 0.5, fmt: (v) => `${v.toFixed(1)} ms` },
        { key: "mix", label: "Wet Mix", min: 0, max: 100, step: 1, fmt: (v) => `${Math.round(v)}%` }
      ]
    },
    {
      key: "tremolo",
      group: "creative",
      tag: "FX",
      title: "Alien Tremolo",
      desc: "Stereo amplitude pulse for sci-fi, underwater, and alien voices.",
      params: [
        { key: "rateHz", label: "Pulse Rate", min: 1, max: 20, step: 0.5, fmt: (v) => `${v.toFixed(1)} Hz` },
        { key: "depth", label: "Mod Depth", min: 0, max: 1, step: 0.02, fmt: (v) => `${Math.round(v * 100)}%` },
        { key: "mix", label: "Wet Mix", min: 0, max: 100, step: 1, fmt: (v) => `${Math.round(v)}%` }
      ]
    }
  ];

  const state = {
    settings: null,
    devices: { inputs: [], outputs: [] },
    presets: [],
    telemetry: null,
    activeTab: "all",
    vizMode: "wave",
    lastMonitorMode: "monitor_only",
    toastTimer: null
  };

  const $ = (id) => document.getElementById(id);

  // Canvas Visualizer
  const vizCanvas = $("vizCanvas");
  const vizCtx = vizCanvas.getContext("2d");

  function dbToPct(db) {
    const clamped = Math.max(-60, Math.min(0, db ?? -60));
    return ((clamped + 60) / 60) * 100;
  }

  function showToast(msg, level = "info") {
    const t = $("toast");
    t.textContent = msg;
    t.className = `toast ${level === "error" ? "error" : ""}`;
    clearTimeout(state.toastTimer);
    state.toastTimer = setTimeout(() => t.classList.add("hidden"), 3400);
  }

  function renderDevices() {
    const { inputs, outputs } = state.devices;
    const s = state.settings;

    const selIn = $("selInput");
    selIn.innerHTML = "";
    if (!inputs.length) {
      selIn.innerHTML = `<option value="">No microphones detected</option>`;
    } else {
      inputs.forEach((d) => {
        const opt = document.createElement("option");
        opt.value = d.id;
        opt.textContent = `${d.name}${d.isDefault ? " (Default)" : ""}`;
        if (s && s.inputDeviceId === d.id) opt.selected = true;
        selIn.appendChild(opt);
      });
    }

    const selMon = $("selMonitor");
    selMon.innerHTML = "";
    if (!outputs.length) {
      selMon.innerHTML = `<option value="">No speakers/headphones detected</option>`;
    } else {
      outputs.forEach((d) => {
        const opt = document.createElement("option");
        opt.value = d.id;
        opt.textContent = `${d.name}${d.isDefault ? " (Default)" : ""}`;
        if (s && s.monitorDeviceId === d.id) opt.selected = true;
        selMon.appendChild(opt);
      });
    }

    const selSec = $("selSecondary");
    selSec.innerHTML = `<option value="">None (Monitor headphones only)</option>`;
    outputs.forEach((d) => {
      const opt = document.createElement("option");
      opt.value = d.id;
      opt.textContent = `${d.isVirtualCable ? "[Virtual] " : ""}${d.name}`;
      if (s && s.secondaryDeviceId === d.id) opt.selected = true;
      selSec.appendChild(opt);
    });
  }

  function renderRoutingControls() {
    const s = state.settings;
    if (!s) return;

    if (s.monitorMode !== "off") state.lastMonitorMode = s.monitorMode;

    // Hero monitor button
    const monOn = s.monitorMode !== "off";
    const heroBtn = $("btnMonitorHero");
    heroBtn.classList.toggle("off", !monOn);
    $("btnMonitorLabel").textContent =
      s.monitorMode === "monitor_and_route"
        ? "Hear Yourself + Route: ON"
        : monOn
          ? "Hear Yourself: ON"
          : "Hear Yourself: OFF";

    $("btnBypass").classList.toggle("active", !!s.bypassAll);
    $("bypassBanner").classList.toggle("hidden", !s.bypassAll);
    $("btnMute").classList.toggle("active", !!s.muteInput);
    $("btnMute").querySelector("span").textContent = s.muteInput ? "Mic Muted" : "Mute Mic";

    // Segmented mode buttons
    document.querySelectorAll("#monitorModeGroup button").forEach((b) => {
      b.classList.toggle("active", b.dataset.mode === s.monitorMode);
    });

    const routeVisible = s.monitorMode === "monitor_and_route";
    $("secondaryField").classList.toggle("hidden", !routeVisible);
    $("secondaryVolField").classList.toggle("hidden", !routeVisible);

    $("selBuffer").value = String(s.bufferMs || 20);
    $("rngMonitorVol").value = String(s.monitorVolumeDb ?? 0);
    $("valMonitorVol").textContent = `${(s.monitorVolumeDb ?? 0) >= 0 ? "+" : ""}${(s.monitorVolumeDb ?? 0).toFixed(1)} dB`;

    $("rngSecondaryVol").value = String(s.secondaryVolumeDb ?? 0);
    $("valSecondaryVol").textContent = `${(s.secondaryVolumeDb ?? 0) >= 0 ? "+" : ""}${(s.secondaryVolumeDb ?? 0).toFixed(1)} dB`;

    $("chkTray").checked = !!s.minimizeToTray;
  }

  function renderPresets() {
    const list = $("presetList");
    list.innerHTML = "";
    const activeId = state.settings?.activePresetId || "";

    state.presets.forEach((p) => {
      const btn = document.createElement("button");
      btn.className = `preset-chip ${p.id === activeId ? "active" : ""}`;
      btn.title = p.description || p.name;
      btn.innerHTML = `
        <span class="preset-chip-name">${escapeHtml(p.name)}</span>
        <span class="preset-chip-cat">${escapeHtml(p.category || "Custom")}</span>
      `;
      btn.addEventListener("click", () => {
        post({ type: "applyPreset", presetId: p.id });
      });

      if (!p.builtIn) {
        const del = document.createElement("button");
        del.className = "preset-del";
        del.title = "Delete custom preset";
        del.textContent = "×";
        del.addEventListener("click", (ev) => {
          ev.stopPropagation();
          post({ type: "deletePreset", presetId: p.id });
        });
        btn.appendChild(del);
      }

      list.appendChild(btn);
    });
  }

  function renderFxRack() {
    const grid = $("fxGrid");
    grid.innerHTML = "";
    const dsp = state.settings?.dsp;
    if (!dsp) return;

    const studioCount = FX_MODULES.filter((m) => m.group === "studio").length;
    const creativeCount = FX_MODULES.filter((m) => m.group === "creative").length;
    $("countAll").textContent = String(FX_MODULES.length);
    $("countStudio").textContent = String(studioCount);
    $("countCreative").textContent = String(creativeCount);

    FX_MODULES.forEach((mod) => {
      if (state.activeTab !== "all" && mod.group !== state.activeTab) return;
      const modData = dsp[mod.key] || { enabled: false };

      const card = document.createElement("article");
      card.className = `fx-card ${mod.group} ${modData.enabled ? "enabled" : ""}`;
      card.dataset.module = mod.key;

      const head = document.createElement("div");
      head.className = "fx-head";
      head.innerHTML = `
        <div>
          <div class="fx-title-row">
            <span class="fx-tag">${mod.tag}</span>
            <span class="fx-title">${mod.title}</span>
          </div>
          <div class="fx-desc">${mod.desc}</div>
        </div>
        <label class="switch" title="Enable or bypass ${mod.title}">
          <input type="checkbox" ${modData.enabled ? "checked" : ""} />
          <span class="slider-pill"></span>
        </label>
      `;

      const toggleInput = head.querySelector("input");
      toggleInput.addEventListener("change", () => {
        state.settings.dsp[mod.key].enabled = toggleInput.checked;
        state.settings.activePresetId = "";
        card.classList.toggle("enabled", toggleInput.checked);
        pushDspUpdate();
        renderPresets();
      });

      const controls = document.createElement("div");
      controls.className = "fx-controls";

      mod.params.forEach((p) => {
        const val = typeof modData[p.key] === "number" ? modData[p.key] : p.min;
        const row = document.createElement("div");
        row.className = "param-row";
        row.innerHTML = `
          <div class="param-head">
            <span>${p.label}</span>
            <span class="param-val">${p.fmt(val)}</span>
          </div>
          <input type="range" min="${p.min}" max="${p.max}" step="${p.step}" value="${val}" />
        `;

        const range = row.querySelector("input");
        const valSpan = row.querySelector(".param-val");
        range.addEventListener("input", () => {
          const num = parseFloat(range.value);
          valSpan.textContent = p.fmt(num);
          state.settings.dsp[mod.key][p.key] = num;
          state.settings.activePresetId = "";

          // Auto-enable module when user tweaks a creative effect slider from off
          if (!state.settings.dsp[mod.key].enabled) {
            state.settings.dsp[mod.key].enabled = true;
            toggleInput.checked = true;
            card.classList.add("enabled");
          }

          pushDspUpdate();
        });

        controls.appendChild(row);
      });

      card.appendChild(head);
      card.appendChild(controls);
      grid.appendChild(card);
    });
  }

  function pushDspUpdate() {
    post({
      type: "updateDsp",
      dsp: state.settings.dsp,
      activePresetId: state.settings.activePresetId
    });
  }

  function pushRoutingUpdate(partial) {
    Object.assign(state.settings, partial);
    renderRoutingControls();
    post({ type: "updateRouting", ...partial });
  }

  function renderTelemetry(t) {
    if (!t) return;
    state.telemetry = t;

    const dot = $("statusDot");
    dot.classList.toggle("live", !!t.isRunning);
    dot.classList.toggle("error", !!t.errorMessage);
    $("statusText").textContent = t.statusMessage || (t.isRunning ? "Live" : "Stopped");
    $("latencyBadge").textContent = t.isRunning ? `~${t.estimatedLatencyMs} ms` : "OFF";
    $("btnPower").classList.toggle("running", !!t.isRunning);

    const errBanner = $("errorBanner");
    if (t.errorMessage) {
      errBanner.textContent = t.errorMessage;
      errBanner.classList.remove("hidden");
    } else {
      errBanner.classList.add("hidden");
    }

    // Meters
    const inPct = dbToPct(t.inputRmsDb);
    const inPeakPct = dbToPct(t.inputPeakDb);
    $("meterInBar").style.width = `${inPct.toFixed(1)}%`;
    $("meterInPeak").style.left = `${Math.min(99, inPeakPct).toFixed(1)}%`;
    $("meterInDb").textContent = `${Math.round(t.inputPeakDb)} dB`;

    const outPct = dbToPct(t.outputRmsDb);
    const outPeakPct = dbToPct(t.outputPeakDb);
    $("meterOutBar").style.width = `${outPct.toFixed(1)}%`;
    $("meterOutPeak").style.left = `${Math.min(99, outPeakPct).toFixed(1)}%`;
    $("meterOutDb").textContent = `${Math.round(t.outputPeakDb)} dB`;

    const gr = Math.max(0, Math.min(24, t.compressorGrDb || 0));
    $("meterGrBar").style.width = `${(gr / 24) * 100}%`;
    $("meterGrDb").textContent = gr > 0.1 ? `-${gr.toFixed(1)} dB` : "0.0 dB";

    const gateEl = $("ledGate");
    gateEl.textContent = t.gateOpen ? "GATE OPEN" : "GATED";
    gateEl.className = `led ${t.gateOpen ? "led-open" : "led-closed"}`;

    $("ledClip").classList.toggle("hidden", !t.clipping);

    // Mic check controls
    const recBtn = $("btnRecTest");
    recBtn.classList.toggle("recording", !!t.isRecordingTest);
    recBtn.textContent = t.isRecordingTest ? "Stop Rec" : "Record Test";

    const playBtn = $("btnPlayTest");
    playBtn.disabled = !t.hasTestRecording || t.isRecordingTest;
    playBtn.textContent = t.isPlayingTest ? "Stop Play" : "Play Back";

    $("btnClearTest").disabled = !t.hasTestRecording || t.isRecordingTest;
    $("micCheckInfo").textContent = t.isRecordingTest
      ? `Recording ${t.testRecordingSeconds.toFixed(1)}s / 15s`
      : t.hasTestRecording
        ? `Clip ready (${t.testRecordingSeconds.toFixed(1)}s)`
        : "Record up to 15s";

    drawVisualizer(t);
  }

  function drawVisualizer(t) {
    const w = vizCanvas.width;
    const h = vizCanvas.height;
    vizCtx.clearRect(0, 0, w, h);

    // Subtle studio grid lines
    vizCtx.strokeStyle = "rgba(148, 163, 184, 0.09)";
    vizCtx.lineWidth = 1;
    vizCtx.beginPath();
    vizCtx.moveTo(0, h / 2);
    vizCtx.lineTo(w, h / 2);
    vizCtx.stroke();

    if (state.vizMode === "spec" && Array.isArray(t.spectrum) && t.spectrum.length) {
      const bars = t.spectrum;
      const gap = 3;
      const barW = (w - gap * (bars.length + 1)) / bars.length;
      const grad = vizCtx.createLinearGradient(0, h, 0, 6);
      grad.addColorStop(0, "#0284c7");
      grad.addColorStop(0.55, "#38bdf8");
      grad.addColorStop(1, "#a855f7");
      vizCtx.fillStyle = grad;

      for (let i = 0; i < bars.length; i++) {
        const val = Math.max(0.03, Math.min(1, bars[i]));
        const bh = val * (h - 14);
        const x = gap + i * (barW + gap);
        const y = h - bh - 4;
        vizCtx.fillRect(x, y, barW, bh);
      }
      return;
    }

    // Waveform mode
    const wave = t.waveform || [];
    if (!wave.length) return;

    const grad = vizCtx.createLinearGradient(0, 0, w, 0);
    grad.addColorStop(0, "#38bdf8");
    grad.addColorStop(0.5, "#818cf8");
    grad.addColorStop(1, "#a855f7");

    vizCtx.strokeStyle = grad;
    vizCtx.lineWidth = 2;
    vizCtx.beginPath();
    const step = w / Math.max(1, wave.length - 1);
    for (let i = 0; i < wave.length; i++) {
      const x = i * step;
      const y = h * 0.5 - Math.max(-1, Math.min(1, wave[i] * 1.45)) * (h * 0.44);
      if (i === 0) vizCtx.moveTo(x, y);
      else vizCtx.lineTo(x, y);
    }
    vizCtx.stroke();
  }

  function escapeHtml(str) {
    return String(str)
      .replaceAll("&", "&amp;")
      .replaceAll("<", "&lt;")
      .replaceAll(">", "&gt;")
      .replaceAll('"', "&quot;");
  }

  // Event bindings
  $("btnMonitorHero").addEventListener("click", () => {
    if (!state.settings) return;
    const next = state.settings.monitorMode === "off" ? state.lastMonitorMode : "off";
    pushRoutingUpdate({ monitorMode: next });
  });

  $("btnBypass").addEventListener("click", () => {
    if (!state.settings) return;
    pushRoutingUpdate({ bypassAll: !state.settings.bypassAll });
  });

  $("btnMute").addEventListener("click", () => {
    if (!state.settings) return;
    pushRoutingUpdate({ muteInput: !state.settings.muteInput });
  });

  $("btnPower").addEventListener("click", () => {
    if (state.telemetry?.isRunning) post({ type: "stopAudio" });
    else post({ type: "startAudio" });
  });

  $("btnRefreshDevices").addEventListener("click", () => {
    post({ type: "refreshDevices" });
    showToast("Rescanned Windows audio devices");
  });

  $("selInput").addEventListener("change", (e) => pushRoutingUpdate({ inputDeviceId: e.target.value }));
  $("selMonitor").addEventListener("change", (e) => pushRoutingUpdate({ monitorDeviceId: e.target.value }));
  $("selSecondary").addEventListener("change", (e) => pushRoutingUpdate({ secondaryDeviceId: e.target.value }));
  $("selBuffer").addEventListener("change", (e) => pushRoutingUpdate({ bufferMs: parseInt(e.target.value, 10) }));

  $("rngMonitorVol").addEventListener("input", (e) => {
    pushRoutingUpdate({ monitorVolumeDb: parseFloat(e.target.value) });
  });

  $("rngSecondaryVol").addEventListener("input", (e) => {
    pushRoutingUpdate({ secondaryVolumeDb: parseFloat(e.target.value) });
  });

  $("chkTray").addEventListener("change", (e) => {
    pushRoutingUpdate({ minimizeToTray: e.target.checked });
  });

  document.querySelectorAll("#monitorModeGroup button").forEach((btn) => {
    btn.addEventListener("click", () => {
      pushRoutingUpdate({ monitorMode: btn.dataset.mode });
    });
  });

  document.querySelectorAll(".rack-tab").forEach((tab) => {
    tab.addEventListener("click", () => {
      state.activeTab = tab.dataset.tab;
      document.querySelectorAll(".rack-tab").forEach((t) => t.classList.toggle("active", t === tab));
      renderFxRack();
    });
  });

  $("btnVizWave").addEventListener("click", () => {
    state.vizMode = "wave";
    $("btnVizWave").classList.add("active");
    $("btnVizSpec").classList.remove("active");
  });

  $("btnVizSpec").addEventListener("click", () => {
    state.vizMode = "spec";
    $("btnVizSpec").classList.add("active");
    $("btnVizWave").classList.remove("active");
  });

  // Mic Check actions
  $("btnRecTest").addEventListener("click", () => {
    if (state.telemetry?.isRecordingTest) post({ type: "testRecordStop" });
    else post({ type: "testRecordStart" });
  });

  $("btnPlayTest").addEventListener("click", () => post({ type: "testPlayToggle" }));
  $("btnClearTest").addEventListener("click", () => post({ type: "testClear" }));

  // Preset modal
  $("btnResetDsp").addEventListener("click", () => {
    post({ type: "resetDsp" });
    showToast("Reset voice chain to Clean Monitor (Dry)");
  });

  $("btnSavePreset").addEventListener("click", () => {
    $("inpPresetName").value = "";
    $("inpPresetDesc").value = "";
    $("presetModal").classList.remove("hidden");
    $("inpPresetName").focus();
  });

  $("btnCancelPreset").addEventListener("click", () => $("presetModal").classList.add("hidden"));

  $("btnConfirmPreset").addEventListener("click", () => {
    const name = $("inpPresetName").value.trim();
    if (!name) {
      showToast("Please enter a preset name", "error");
      return;
    }
    const description = $("inpPresetDesc").value.trim();
    post({ type: "savePreset", name, description });
    $("presetModal").classList.add("hidden");
    showToast(`Saved preset "${name}"`);
  });

  $("inpPresetName").addEventListener("keydown", (e) => {
    if (e.key === "Enter") $("btnConfirmPreset").click();
    if (e.key === "Escape") $("btnCancelPreset").click();
  });

  // Incoming messages from .NET host
  if (window.chrome && window.chrome.webview) {
    window.chrome.webview.addEventListener("message", (ev) => {
      const msg = ev.data;
      if (!msg || !msg.type) return;

      switch (msg.type) {
        case "init":
          state.settings = msg.settings;
          state.devices = msg.devices || { inputs: [], outputs: [] };
          state.presets = msg.presets || [];
          renderDevices();
          renderRoutingControls();
          renderPresets();
          renderFxRack();
          renderTelemetry(msg.telemetry);
          if (msg.smokeMode) {
            setTimeout(() => post({ type: "smokeOk" }), 120);
          }
          break;
        case "devices":
          state.devices = msg.devices || { inputs: [], outputs: [] };
          renderDevices();
          break;
        case "state":
          state.settings = msg.settings;
          if (msg.presets) state.presets = msg.presets;
          renderRoutingControls();
          renderPresets();
          renderFxRack();
          if (msg.telemetry) renderTelemetry(msg.telemetry);
          break;
        case "telemetry":
          renderTelemetry(msg.telemetry);
          break;
        case "toast":
          showToast(msg.message, msg.level);
          break;
      }
    });
  }

  // Handshake with C# desktop shell
  post({ type: "ready" });
})();
