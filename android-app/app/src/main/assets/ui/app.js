// language: JavaScript, file: app.js, target: PCS5 Remote Play Pro (Android & TV Box)
(function () {
  "use strict";

  const BRIDGE = window.Pcs5Remote || null;

  const QUALITY_PRESETS = {
    smooth:   { fps: 60, q: 60, w: 854 },
    balanced: { fps: 30, q: 72, w: 1280 },
    hd60:     { fps: 60, q: 66, w: 1280 },
    hd:       { fps: 30, q: 82, w: 1600 }
  };

  const LANG_LABELS = {
    "pt-BR": "🇧🇷 Português",
    "en-US": "🇺🇸 English",
    "es-ES": "🇪🇸 Español",
    "fr-FR": "🇫🇷 Français",
    "de-DE": "🇩🇪 Deutsch",
    "it-IT": "🇮🇹 Italiano",
    "ja-JP": "🇯🇵 日本語"
  };

  const I18N = {
    "pt-BR": {
      connectTitle: "Conecte ao seu PC com PCS5",
      connectDesc: "Jogue PS2 e PS3 do seu computador direto no celular ou TV Box em tempo real — com DualSense virtual completo (2 analógicos), controle Bluetooth/USB, 5 slots de Save State, Rewind e temas PS5.",
      btnConnect: "Conectar",
      qualityLabel: "Qualidade do Vídeo:",
      lanKicker: "DESCOBERTA AUTOMÁTICA NA REDE",
      lanTitle: "PCs com PCS5 Abertos",
      btnScan: "🔍 Procurar",
      scanHint: "Abra o PCS5 no seu PC Windows na mesma rede Wi-Fi e toque em Procurar.",
      footerTip: "DualSense Virtual • Gamepad Bluetooth/USB • Temas PS5 • TV Box",
      btnWatchLive: "📺 Tela PC",
      btnDisconnect: "Sair",
      btnPlayNow: "▶ Jogar no Celular / TV",
      liveTileTitle: "Ver Tela do PC Agora",
      liveTileSub: "Transmita imediatamente o que já está aberto no PCS5 do computador.",
      scanning: "Procurando PCs com PCS5 na rede...",
      noneFound: "Nenhum PC encontrado automaticamente. Digite o IP do PC (Wi-Fi ou Radmin VPN) ao lado.",
      connecting: "Conectando ao PCS5 no PC...",
      connError: "Não foi possível conectar. Verifique se o PCS5 está aberto no PC e na mesma rede.",
      launching: "Iniciando jogo no PC..."
    },
    "en-US": {
      connectTitle: "Connect to your PCS5 PC",
      connectDesc: "Play PS2 & PS3 from your PC straight on your phone or TV Box in real time — with DualSense sticks, Bluetooth/USB gamepad, 5 Save Slots, Rewind, and PS5 themes.",
      btnConnect: "Connect",
      qualityLabel: "Video Quality:",
      lanKicker: "AUTOMATIC LAN DISCOVERY",
      lanTitle: "PCs Running PCS5",
      btnScan: "🔍 Scan",
      scanHint: "Open PCS5 on your Windows PC on the same Wi-Fi network and tap Scan.",
      footerTip: "DualSense Touch • Bluetooth/USB Gamepad • PS5 Themes • TV Box",
      btnWatchLive: "📺 PC Screen",
      btnDisconnect: "Exit",
      btnPlayNow: "▶ Play via Remote Play",
      liveTileTitle: "View PC Screen Now",
      liveTileSub: "Stream whatever is currently open in PCS5 on your PC.",
      scanning: "Scanning LAN for PCS5 PCs...",
      noneFound: "No PC found automatically. Enter your PC IP (Wi-Fi or Radmin VPN) on the left.",
      connecting: "Connecting to PCS5 on PC...",
      connError: "Could not connect. Make sure PCS5 is open on your PC on the same network.",
      launching: "Launching game on PC..."
    },
    "es-ES": {
      connectTitle: "Conéctate a tu PC con PCS5",
      connectDesc: "Juega PS2 y PS3 de tu PC en tu móvil o TV Box en tiempo real — con DualSense táctil, mando Bluetooth/USB, 5 Slots de guardado, Rewind y temas PS5.",
      btnConnect: "Conectar",
      qualityLabel: "Calidad de Video:",
      lanKicker: "DETECCIÓN AUTOMÁTICA EN RED",
      lanTitle: "PCs con PCS5 Abierto",
      btnScan: "🔍 Buscar",
      scanHint: "Abre PCS5 en tu PC Windows en el mismo Wi-Fi y pulsa Buscar.",
      footerTip: "DualSense Táctil • Mando Bluetooth/USB • Temas PS5 • TV Box",
      btnWatchLive: "📺 Pantalla PC",
      btnDisconnect: "Salir",
      btnPlayNow: "▶ Jugar Ahora",
      liveTileTitle: "Ver Pantalla del PC",
      liveTileSub: "Transmite al instante lo que ya está abierto en PCS5.",
      scanning: "Buscando PCs con PCS5...",
      noneFound: "Ningún PC detectado. Escribe la IP del PC (Wi-Fi o Radmin VPN).",
      connecting: "Conectando con PCS5...",
      connError: "No se pudo conectar. Verifica que PCS5 esté abierto en tu PC.",
      launching: "Iniciando juego en el PC..."
    }
  };

  const state = {
    screen: "connect",
    isTv: false,
    gamepads: [],
    baseUrl: "",
    hostName: "",
    currentTitle: "PCS5",
    platformFilter: "ALL",
    searchQuery: "",
    activeSlot: 1,
    slowmoActive: false,
    games: [],
    tiles: [],
    selectedIdx: 0,
    touchVisible: true,
    quickMenuOpen: false,
    settings: {
      lang: "pt-BR",
      theme: "blue",
      quality: "balanced",
      videoFit: "contain",
      padLayout: "full",
      padOpacity: 75,
      padSize: "md",
      haptic: true,
      autoHidePad: true,
      showPing: true,
      favorites: [],
      recentHosts: []
    }
  };

  function t(key) {
    const pack = I18N[state.settings.lang] || I18N["pt-BR"];
    return pack[key] || I18N["pt-BR"][key] || key;
  }

  function escapeHtml(s) {
    return String(s || "")
      .replace(/&/g, "&amp;")
      .replace(/</g, "&lt;")
      .replace(/>/g, "&gt;")
      .replace(/"/g, "&quot;");
  }

  let toastTimer = null;
  function showToast(msg) {
    const el = document.getElementById("toast");
    if (!el) return;
    el.textContent = msg;
    el.classList.add("show");
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => el.classList.remove("show"), 2800);
  }

  function persistSettings() {
    if (BRIDGE && BRIDGE.saveSettings) {
      try {
        BRIDGE.saveSettings(JSON.stringify(state.settings));
      } catch (_) {}
    }
  }

  function applySettingsVisuals() {
    document.body.setAttribute("data-theme", state.settings.theme || "blue");
    const root = document.documentElement;
    root.style.setProperty("--pad-opacity", String((state.settings.padOpacity || 75) / 100));
    const scaleMap = { sm: "0.86", md: "1", lg: "1.14" };
    root.style.setProperty("--pad-scale", scaleMap[state.settings.padSize] || "1");

    const padEl = document.getElementById("touch-pad");
    if (padEl) {
      padEl.classList.remove("layout-full", "layout-classic", "layout-minimal");
      padEl.classList.add(`layout-${state.settings.padLayout || "full"}`);
    }

    const video = document.getElementById("stream-video");
    if (video) video.classList.toggle("fill", state.settings.videoFit === "cover");

    const pingEl = document.getElementById("stream-ping-badge");
    if (pingEl) pingEl.classList.toggle("hidden", !state.settings.showPing);

    document.querySelectorAll("[data-theme-pick]").forEach((b) => {
      b.classList.toggle("active", b.getAttribute("data-theme-pick") === state.settings.theme);
    });
    document.querySelectorAll("[data-q]").forEach((b) => {
      b.classList.toggle("active", b.getAttribute("data-q") === state.settings.quality);
    });
    document.querySelectorAll("[data-fit]").forEach((b) => {
      b.classList.toggle("active", b.getAttribute("data-fit") === state.settings.videoFit);
    });
    document.querySelectorAll("[data-layout]").forEach((b) => {
      b.classList.toggle("active", b.getAttribute("data-layout") === state.settings.padLayout);
    });
    document.querySelectorAll("[data-size]").forEach((b) => {
      b.classList.toggle("active", b.getAttribute("data-size") === state.settings.padSize);
    });

    const opVal = document.getElementById("opacity-val");
    if (opVal) opVal.textContent = `${state.settings.padOpacity}%`;
    const opRange = document.getElementById("range-opacity");
    if (opRange) opRange.value = String(state.settings.padOpacity);

    const chkH = document.getElementById("chk-haptic");
    if (chkH) chkH.checked = !!state.settings.haptic;
    const chkA = document.getElementById("chk-autohide-pad");
    if (chkA) chkA.checked = !!state.settings.autoHidePad;
    const chkP = document.getElementById("chk-show-ping");
    if (chkP) chkP.checked = !!state.settings.showPing;

    renderRecentHosts();
    applyTranslations();
  }

  function applyTranslations() {
    document.querySelectorAll("[data-i18n]").forEach((el) => {
      const key = el.getAttribute("data-i18n");
      el.textContent = t(key);
    });
  }

  function renderRecentHosts() {
    const wrap = document.getElementById("recent-hosts-wrap");
    if (!wrap) return;
    const list = Array.isArray(state.settings.recentHosts) ? state.settings.recentHosts : [];
    if (list.length === 0) {
      wrap.innerHTML = "";
      return;
    }
    wrap.innerHTML = list
      .slice(0, 4)
      .map(
        (h) =>
          `<button class="recent-chip" data-recent="${escapeHtml(h.url)}" type="button">⚡ ${escapeHtml(h.name || h.url)}</button>`
      )
      .join("");
    wrap.querySelectorAll(".recent-chip").forEach((btn) => {
      btn.addEventListener("click", () => {
        const url = btn.getAttribute("data-recent");
        document.getElementById("host-input").value = url;
        connectToPc(url);
      });
    });
  }

  function rememberRecentHost(name, url) {
    const list = Array.isArray(state.settings.recentHosts) ? state.settings.recentHosts : [];
    const filtered = list.filter((x) => x.url !== url);
    filtered.unshift({ name: name || url, url });
    state.settings.recentHosts = filtered.slice(0, 5);
    persistSettings();
    renderRecentHosts();
  }

  function showScreen(name) {
    state.screen = name;
    document.querySelectorAll(".screen").forEach((s) => {
      s.classList.toggle("active", s.id === `screen-${name}`);
    });
  }

  function normalizeHostUrl(raw) {
    let v = String(raw || "").trim().replace(/\/+$/, "");
    if (!v) return "";
    if (!/^https?:\/\//i.test(v)) v = `http://${v}`;
    try {
      const u = new URL(v);
      if (!u.port) u.port = "5178";
      return `${u.protocol}//${u.hostname}:${u.port}`;
    } catch (_) {
      return v;
    }
  }

  function refreshGamepadsStatus() {
    let pads = [];
    if (BRIDGE && BRIDGE.getGamepads) {
      try {
        pads = JSON.parse(BRIDGE.getGamepads()) || [];
      } catch (_) {}
    }
    if (pads.length === 0 && navigator.getGamepads) {
      const navPads = Array.from(navigator.getGamepads() || []).filter(Boolean);
      pads = navPads.map((p) => p.id || "Gamepad");
    }
    state.gamepads = pads;

    const pill = document.getElementById("gamepad-pill");
    const status = document.getElementById("settings-gamepad-status");
    if (pads.length > 0) {
      if (pill) {
        pill.textContent = `🎮 ${pads[0].slice(0, 18)}`;
        pill.classList.add("ok");
      }
      if (status) status.textContent = `✅ Conectado: ${pads.join(", ")}`;
    } else {
      if (pill) {
        pill.textContent = "🎮 Sem Controle BT";
        pill.classList.remove("ok");
      }
      if (status) {
        status.textContent = "Nenhum controle Bluetooth/USB detectado. Pareie DualSense, Xbox, Gamesir ou Ipega pelo Bluetooth do celular.";
      }
    }
  }

  async function connectToPc(rawHost) {
    const url = normalizeHostUrl(rawHost);
    if (!url) {
      showToast(t("connError"));
      return;
    }
    showToast(t("connecting"));
    try {
      const controller = new AbortController();
      const timer = setTimeout(() => controller.abort(), 4500);
      const res = await fetch(`${url}/api/ping`, { signal: controller.signal });
      clearTimeout(timer);
      if (!res.ok) throw new Error("HTTP " + res.status);
      const data = await res.json();

      state.baseUrl = url;
      state.hostName = data.host || url;
      if (BRIDGE && BRIDGE.saveHost) BRIDGE.saveHost(url);
      rememberRecentHost(state.hostName, url);

      const pill = document.getElementById("connected-host-pill");
      if (pill) pill.textContent = `● ${state.hostName}`;

      await loadPcLibrary();
      showScreen("library");
    } catch (_) {
      showToast(t("connError"));
    }
  }

  function isFavorite(id) {
    return Array.isArray(state.settings.favorites) && state.settings.favorites.includes(id);
  }

  function toggleFavorite(id) {
    const favs = Array.isArray(state.settings.favorites) ? state.settings.favorites : [];
    const idx = favs.indexOf(id);
    if (idx >= 0) favs.splice(idx, 1);
    else favs.push(id);
    state.settings.favorites = favs;
    persistSettings();
    rebuildLibraryTiles();
  }

  async function loadPcLibrary() {
    try {
      const res = await fetch(`${state.baseUrl}/api/games`);
      const data = await res.json();
      const rawGames = Array.isArray(data) ? data : (data.games || []);
      state.games = rawGames.map((g) => {
        let cover = g.cover || g.coverUrl || "";
        if (cover && cover.startsWith("/")) cover = `${state.baseUrl}${cover}`;
        return {
          type: "game",
          id: g.id || g.path || g.title,
          title: g.title || g.name || "Jogo",
          platform: (g.platform || "PS2").toUpperCase(),
          serial: g.serial || "",
          path: g.path || g.gamePath || "",
          cover
        };
      });
    } catch (_) {
      state.games = [];
    }
    rebuildLibraryTiles();
  }

  function rebuildLibraryTiles() {
    const q = (state.searchQuery || "").trim().toLowerCase();
    const filtered = state.games.filter((g) => {
      if (state.platformFilter === "FAV" && !isFavorite(g.id)) return false;
      if (state.platformFilter === "PS2" && g.platform !== "PS2") return false;
      if (state.platformFilter === "PS3" && g.platform !== "PS3") return false;
      if (q && !g.title.toLowerCase().includes(q) && !g.serial.toLowerCase().includes(q)) return false;
      return true;
    });

    state.tiles = [
      {
        type: "live",
        id: "__live",
        icon: "📺",
        title: t("liveTileTitle"),
        subtitle: t("liveTileSub")
      },
      ...filtered
    ];
    state.selectedIdx = Math.min(state.selectedIdx, Math.max(0, state.tiles.length - 1));
    renderLibraryCarousel();
    renderLibraryHero();
  }

  function renderLibraryCarousel() {
    const wrap = document.getElementById("game-carousel");
    if (!wrap) return;
    wrap.innerHTML = state.tiles
      .map((tile, idx) => {
        const sel = idx === state.selectedIdx ? " selected" : "";
        if (tile.type === "live") {
          return `
            <button class="tile${sel}" data-idx="${idx}" type="button">
              <div class="tile-icon">${tile.icon}</div>
              <div class="tile-label">${escapeHtml(tile.title)}</div>
            </button>
          `;
        }
        const badgeCls = tile.platform === "PS3" ? "tile-badge ps3" : "tile-badge";
        const favStar = isFavorite(tile.id) ? `<span class="tile-fav">⭐</span>` : "";
        const art = tile.cover
          ? `<img class="tile-cover" src="${escapeHtml(tile.cover)}" alt="${escapeHtml(tile.title)}" onerror="this.style.display='none'" />`
          : `<div class="tile-icon">💿</div><div class="tile-label">${escapeHtml(tile.title)}</div>`;
        return `
          <button class="tile${sel}" data-idx="${idx}" type="button">
            <span class="${badgeCls}">${escapeHtml(tile.platform)}</span>
            ${favStar}
            ${art}
          </button>
        `;
      })
      .join("");

    wrap.querySelectorAll(".tile").forEach((btn) => {
      btn.addEventListener("click", () => {
        const idx = Number(btn.getAttribute("data-idx"));
        if (idx === state.selectedIdx) activateLibraryTile();
        else {
          state.selectedIdx = idx;
          renderLibraryCarousel();
          renderLibraryHero();
        }
      });
    });

    const active = wrap.querySelector(".tile.selected");
    if (active && active.scrollIntoView) {
      active.scrollIntoView({ behavior: "smooth", inline: "center", block: "nearest" });
    }
  }

  function renderLibraryHero() {
    const tile = state.tiles[state.selectedIdx];
    if (!tile) return;
    const badges = document.getElementById("lib-hero-badges");
    const title = document.getElementById("lib-hero-title");
    const sub = document.getElementById("lib-hero-sub");
    const actions = document.getElementById("lib-hero-actions");

    if (tile.type === "live") {
      badges.innerHTML = `<span class="pill ok">● ${escapeHtml(state.hostName)}</span><span class="pill">PS2 & PS3 Live</span>`;
      title.textContent = tile.title;
      sub.textContent = tile.subtitle;
      actions.innerHTML = `<button class="ps5-btn primary" id="btn-hero-go">${escapeHtml(t("btnWatchLive"))}</button>`;
      document.getElementById("btn-hero-go").onclick = () => openLiveStream(tile.title);
    } else {
      const fav = isFavorite(tile.id);
      badges.innerHTML = `
        <span class="pill ok">${escapeHtml(tile.platform)}</span>
        ${tile.serial ? `<span class="pill">${escapeHtml(tile.serial)}</span>` : ""}
        ${fav ? `<span class="pill">⭐ Favorito</span>` : ""}
      `;
      title.textContent = tile.title;
      sub.textContent = `${state.hostName} • Remote Play`;
      actions.innerHTML = `
        <button class="ps5-btn primary" id="btn-hero-go">${escapeHtml(t("btnPlayNow"))}</button>
        <button class="ps5-btn secondary" id="btn-hero-fav">${fav ? "★ Remover Favorito" : "☆ Favoritar"}</button>
      `;
      document.getElementById("btn-hero-go").onclick = () => launchPcGame(tile);
      document.getElementById("btn-hero-fav").onclick = () => toggleFavorite(tile.id);
    }
  }

  async function activateLibraryTile() {
    const tile = state.tiles[state.selectedIdx];
    if (!tile) return;
    if (tile.type === "live") openLiveStream(tile.title);
    else await launchPcGame(tile);
  }

  async function launchPcGame(tile) {
    showToast(t("launching"));
    try {
      await fetch(`${state.baseUrl}/api/launch`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          id: tile.id,
          gamePath: tile.path,
          path: tile.path,
          title: tile.title,
          serial: tile.serial,
          platform: tile.platform.toLowerCase(),
          mode: tile.platform === "PS3" ? "ps3" : "default"
        })
      });
    } catch (_) {}
    openLiveStream(tile.title);
  }

  function startStreamVideo() {
    const preset = QUALITY_PRESETS[state.settings.quality] || QUALITY_PRESETS.balanced;
    const img = document.getElementById("stream-video");
    img.src = `${state.baseUrl}/stream?fps=${preset.fps}&q=${preset.q}&w=${preset.w}&t=${Date.now()}`;
  }

  let pingInterval = null;
  function openLiveStream(title) {
    state.currentTitle = title || state.hostName;
    const badge = document.getElementById("stream-status-badge");
    if (badge) badge.textContent = `● ${state.currentTitle.slice(0, 22)}`;
    const qTitle = document.getElementById("quick-game-title");
    if (qTitle) qTitle.textContent = state.currentTitle;

    refreshGamepadsStatus();
    const shouldHide = state.isTv || (state.settings.autoHidePad && state.gamepads.length > 0);
    state.touchVisible = !shouldHide;
    document.getElementById("touch-pad").classList.toggle("hidden", !state.touchVisible);

    startStreamVideo();
    showScreen("stream");

    clearInterval(pingInterval);
    pingInterval = setInterval(async () => {
      if (state.screen !== "stream" || !state.baseUrl || !state.settings.showPing) return;
      const t0 = performance.now();
      try {
        await fetch(`${state.baseUrl}/api/ping`);
        const ms = Math.round(performance.now() - t0);
        const dot = ms <= 35 ? "🟢" : (ms <= 90 ? "🟡" : "🔴");
        const el = document.getElementById("stream-ping-badge");
        if (el) el.textContent = `${dot} ${ms} ms`;
        const qStat = document.getElementById("qm-live-stat");
        if (qStat) qStat.textContent = `${dot} ${ms} ms`;
      } catch (_) {}
    }, 2800);
  }

  function closeLiveStream(stopGameOnPc) {
    clearInterval(pingInterval);
    setQuickMenuOpen(false);
    const img = document.getElementById("stream-video");
    if (img) img.src = "";
    if (stopGameOnPc && state.baseUrl) {
      fetch(`${state.baseUrl}/api/stop`, { method: "POST" }).catch(() => {});
    }
    showScreen("library");
  }

  function setQuickMenuOpen(open) {
    state.quickMenuOpen = open;
    const el = document.getElementById("quick-menu-overlay");
    if (el) el.classList.toggle("open", open);
  }

  function triggerHaptic() {
    if (state.settings.haptic && navigator.vibrate) {
      try {
        navigator.vibrate(14);
      } catch (_) {}
    }
  }

  function sendInput(button, pressed) {
    if (!state.baseUrl) return;
    fetch(`${state.baseUrl}/api/input`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ button, pressed })
    }).catch(() => {});
  }

  function triggerPcQuickMenu() {
    sendInput("PS", true);
    setTimeout(() => sendInput("PS", false), 120);
  }

  function takeSnapshot() {
    try {
      const img = document.getElementById("stream-video");
      if (!img || !img.naturalWidth) {
        showToast("Aguarde o vídeo carregar para capturar.");
        return;
      }
      const canvas = document.createElement("canvas");
      canvas.width = img.naturalWidth;
      canvas.height = img.naturalHeight;
      canvas.getContext("2d").drawImage(img, 0, 0);
      const a = document.createElement("a");
      a.href = canvas.toDataURL("image/png");
      a.download = `PCS5_${Date.now()}.png`;
      a.click();
      showToast("📸 Captura salva!");
    } catch (_) {
      showToast("📸 Captura solicitada!");
    }
  }

  function wireDualStick(zoneId, knobId, prefix) {
    const zone = document.getElementById(zoneId);
    const knob = document.getElementById(knobId);
    if (!zone || !knob) return;

    let activeTouchId = null;
    const dirs = { UP: false, DOWN: false, LEFT: false, RIGHT: false };

    function setDir(d, active) {
      if (dirs[d] !== active) {
        dirs[d] = active;
        sendInput(prefix + d, active);
      }
    }

    function updateFromClientPoint(cx, cy) {
      const rect = zone.getBoundingClientRect();
      const centerX = rect.left + rect.width / 2;
      const centerY = rect.top + rect.height / 2;
      const maxR = rect.width * 0.36;
      let dx = cx - centerX;
      let dy = cy - centerY;
      const dist = Math.hypot(dx, dy);
      if (dist > maxR) {
        dx = (dx / dist) * maxR;
        dy = (dy / dist) * maxR;
      }
      knob.style.transform = `translate(${dx}px, ${dy}px)`;

      const nx = dx / maxR;
      const ny = dy / maxR;
      setDir("LEFT", nx < -0.35);
      setDir("RIGHT", nx > 0.35);
      setDir("UP", ny < -0.35);
      setDir("DOWN", ny > 0.35);
    }

    function releaseStick() {
      activeTouchId = null;
      knob.style.transform = "translate(0px, 0px)";
      setDir("LEFT", false);
      setDir("RIGHT", false);
      setDir("UP", false);
      setDir("DOWN", false);
    }

    zone.addEventListener("touchstart", (e) => {
      e.preventDefault();
      if (activeTouchId !== null) return;
      const touch = e.changedTouches[0];
      activeTouchId = touch.identifier;
      triggerHaptic();
      updateFromClientPoint(touch.clientX, touch.clientY);
    }, { passive: false });

    zone.addEventListener("touchmove", (e) => {
      e.preventDefault();
      for (const touch of e.changedTouches) {
        if (touch.identifier === activeTouchId) {
          updateFromClientPoint(touch.clientX, touch.clientY);
          break;
        }
      }
    }, { passive: false });

    zone.addEventListener("touchend", (e) => {
      for (const touch of e.changedTouches) {
        if (touch.identifier === activeTouchId) {
          releaseStick();
          break;
        }
      }
    }, { passive: false });

    zone.addEventListener("touchcancel", releaseStick, { passive: false });
  }

  function wireTouchPad() {
    document.querySelectorAll("#touch-pad .pad-btn").forEach((btn) => {
      const code = btn.getAttribute("data-btn");
      const down = (e) => {
        e.preventDefault();
        btn.classList.add("pressed");
        triggerHaptic();
        sendInput(code, true);
      };
      const up = (e) => {
        e.preventDefault();
        btn.classList.remove("pressed");
        sendInput(code, false);
      };
      btn.addEventListener("touchstart", down, { passive: false });
      btn.addEventListener("touchend", up, { passive: false });
      btn.addEventListener("touchcancel", up, { passive: false });
      btn.addEventListener("mousedown", down);
      btn.addEventListener("mouseup", up);
      btn.addEventListener("mouseleave", (e) => {
        if (btn.classList.contains("pressed")) up(e);
      });
    });

    wireDualStick("stick-left", "knob-left", "L");
    wireDualStick("stick-right", "knob-right", "R");
  }

  function scanLan() {
    const list = document.getElementById("discovered-list");
    if (list) list.innerHTML = `<div class="empty-hint">${escapeHtml(t("scanning"))}</div>`;
    if (BRIDGE && BRIDGE.discoverPcs) BRIDGE.discoverPcs();
    else setTimeout(() => window.onPcs5Discovered([]), 500);
  }

  window.onPcs5Discovered = function (pcs) {
    const list = document.getElementById("discovered-list");
    if (!list) return;
    if (!Array.isArray(pcs) || pcs.length === 0) {
      list.innerHTML = `<div class="empty-hint">${escapeHtml(t("noneFound"))}</div>`;
      return;
    }
    list.innerHTML = pcs
      .map(
        (pc) => `
        <button class="pc-item" data-url="http://${escapeHtml(pc.ip)}:${pc.port || 5178}" type="button">
          <div>
            <div class="pc-name">💻 ${escapeHtml(pc.host || "PCS5 PC")}</div>
            <div class="pc-ip">${escapeHtml(pc.ip)}:${pc.port || 5178} • v${escapeHtml(pc.version || "2.1")}</div>
          </div>
          <span class="ps5-btn primary small">${escapeHtml(t("btnConnect"))}</span>
        </button>
      `
      )
      .join("");

    list.querySelectorAll(".pc-item").forEach((el) => {
      el.addEventListener("click", () => {
        const url = el.getAttribute("data-url");
        document.getElementById("host-input").value = url;
        connectToPc(url);
      });
    });
  };

  window.onPcs5RemoteKey = function (button, isDown) {
    if (state.screen === "stream") {
      if (state.quickMenuOpen) {
        if (isDown && button === "CIRCLE") setQuickMenuOpen(false);
        return;
      }
      sendInput(button, isDown);
      return;
    }

    if (!isDown) return;
    if (state.screen === "library") {
      if (button === "LEFT" || button === "LLEFT") {
        state.selectedIdx = Math.max(0, state.selectedIdx - 1);
        renderLibraryCarousel();
        renderLibraryHero();
      } else if (button === "RIGHT" || button === "LRIGHT") {
        state.selectedIdx = Math.min(state.tiles.length - 1, state.selectedIdx + 1);
        renderLibraryCarousel();
        renderLibraryHero();
      } else if (button === "CROSS") {
        activateLibraryTile();
      } else if (button === "CIRCLE") {
        showScreen("connect");
      }
    }
  };

  function renderSettingsLangPills() {
    const wrap = document.getElementById("settings-lang-pills");
    if (!wrap) return;
    wrap.innerHTML = Object.keys(LANG_LABELS)
      .map(
        (code) =>
          `<button class="q-pill${state.settings.lang === code ? " active" : ""}" data-lang="${code}" type="button">${LANG_LABELS[code]}</button>`
      )
      .join("");
    wrap.querySelectorAll("[data-lang]").forEach((btn) => {
      btn.addEventListener("click", () => {
        state.settings.lang = btn.getAttribute("data-lang");
        persistSettings();
        applySettingsVisuals();
        renderSettingsLangPills();
      });
    });
  }

  function openSettings() {
    refreshGamepadsStatus();
    renderSettingsLangPills();
    applySettingsVisuals();
    document.getElementById("settings-modal").classList.add("open");
  }

  function closeSettings() {
    document.getElementById("settings-modal").classList.remove("open");
  }

  function updateClock() {
    const d = new Date();
    const el = document.getElementById("clock");
    if (el) el.textContent = `${String(d.getHours()).padStart(2, "0")}:${String(d.getMinutes()).padStart(2, "0")}`;
  }

  function boot() {
    if (BRIDGE && BRIDGE.getDeviceInfo) {
      try {
        const info = JSON.parse(BRIDGE.getDeviceInfo());
        state.isTv = !!info.isTv;
        if (info.savedHost) document.getElementById("host-input").value = info.savedHost;
        if (info.settingsJson) {
          const parsed = JSON.parse(info.settingsJson);
          state.settings = Object.assign(state.settings, parsed);
        }
      } catch (_) {}
    }

    const devPill = document.getElementById("device-pill");
    if (devPill) devPill.textContent = state.isTv ? "📺 TV Box" : "📱 Android";

    // Themes
    document.querySelectorAll("[data-theme-pick]").forEach((btn) => {
      btn.addEventListener("click", () => {
        state.settings.theme = btn.getAttribute("data-theme-pick");
        persistSettings();
        applySettingsVisuals();
      });
    });

    // Quality pills
    document.querySelectorAll("[data-q]").forEach((btn) => {
      btn.addEventListener("click", () => {
        state.settings.quality = btn.getAttribute("data-q");
        persistSettings();
        applySettingsVisuals();
        if (state.screen === "stream") startStreamVideo();
      });
    });

    // Video fit & Layout & Size pills
    document.querySelectorAll("[data-fit]").forEach((btn) => {
      btn.addEventListener("click", () => {
        state.settings.videoFit = btn.getAttribute("data-fit");
        persistSettings();
        applySettingsVisuals();
      });
    });
    document.querySelectorAll("[data-layout]").forEach((btn) => {
      btn.addEventListener("click", () => {
        state.settings.padLayout = btn.getAttribute("data-layout");
        persistSettings();
        applySettingsVisuals();
      });
    });
    document.querySelectorAll("[data-size]").forEach((btn) => {
      btn.addEventListener("click", () => {
        state.settings.padSize = btn.getAttribute("data-size");
        persistSettings();
        applySettingsVisuals();
      });
    });

    // Save State Slot selector
    document.querySelectorAll("#qm-slot-pills [data-slot]").forEach((btn) => {
      btn.addEventListener("click", () => {
        state.activeSlot = Number(btn.getAttribute("data-slot")) || 1;
        document.querySelectorAll("#qm-slot-pills [data-slot]").forEach((b) =>
          b.classList.toggle("active", Number(b.getAttribute("data-slot")) === state.activeSlot)
        );
      });
    });

    // Sliders & checkboxes
    document.getElementById("range-opacity").addEventListener("input", (e) => {
      state.settings.padOpacity = Number(e.target.value) || 75;
      persistSettings();
      applySettingsVisuals();
    });
    document.getElementById("chk-haptic").addEventListener("change", (e) => {
      state.settings.haptic = !!e.target.checked;
      persistSettings();
    });
    document.getElementById("chk-autohide-pad").addEventListener("change", (e) => {
      state.settings.autoHidePad = !!e.target.checked;
      persistSettings();
    });
    document.getElementById("chk-show-ping").addEventListener("change", (e) => {
      state.settings.showPing = !!e.target.checked;
      persistSettings();
      applySettingsVisuals();
    });

    // Library filters & search
    document.querySelectorAll("#platform-filters .f-pill").forEach((btn) => {
      btn.addEventListener("click", () => {
        state.platformFilter = btn.getAttribute("data-plat");
        document.querySelectorAll("#platform-filters .f-pill").forEach((b) =>
          b.classList.toggle("active", b.getAttribute("data-plat") === state.platformFilter)
        );
        rebuildLibraryTiles();
      });
    });
    document.getElementById("lib-search-input").addEventListener("input", (e) => {
      state.searchQuery = e.target.value || "";
      rebuildLibraryTiles();
    });

    // Main buttons
    document.getElementById("btn-connect").addEventListener("click", () => connectToPc(document.getElementById("host-input").value));
    document.getElementById("btn-scan").addEventListener("click", scanLan);
    document.getElementById("btn-watch-live").addEventListener("click", () => openLiveStream(state.hostName));
    document.getElementById("btn-refresh-lib").addEventListener("click", loadPcLibrary);
    document.getElementById("btn-disconnect").addEventListener("click", () => showScreen("connect"));

    document.getElementById("btn-open-settings-home").addEventListener("click", openSettings);
    document.getElementById("btn-open-settings-lib").addEventListener("click", openSettings);
    document.getElementById("btn-close-settings").addEventListener("click", closeSettings);

    document.getElementById("btn-open-guide").addEventListener("click", () => {
      document.getElementById("guide-modal").classList.add("open");
    });
    document.getElementById("btn-close-guide").addEventListener("click", () => {
      document.getElementById("guide-modal").classList.remove("open");
    });

    // Stream HUD
    document.getElementById("btn-stream-quick").addEventListener("click", () => setQuickMenuOpen(true));
    document.getElementById("btn-stream-snap").addEventListener("click", takeSnapshot);
    document.getElementById("btn-toggle-pad").addEventListener("click", () => {
      state.touchVisible = !state.touchVisible;
      document.getElementById("touch-pad").classList.toggle("hidden", !state.touchVisible);
    });
    document.getElementById("btn-stream-lib").addEventListener("click", () => closeLiveStream(false));

    // In-game Quick Menu actions
    document.getElementById("qm-resume").addEventListener("click", () => setQuickMenuOpen(false));
    document.getElementById("qm-pc-menu").addEventListener("click", () => {
      setQuickMenuOpen(false);
      triggerPcQuickMenu();
    });
    document.getElementById("qm-save").addEventListener("click", () => {
      fetch(`${state.baseUrl}/api/emu/savestate`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ slot: state.activeSlot })
      }).then(() => showToast(`💾 Estado salvo no Slot ${state.activeSlot}!`)).catch(() => {});
      setQuickMenuOpen(false);
    });
    document.getElementById("qm-load").addEventListener("click", () => {
      fetch(`${state.baseUrl}/api/emu/loadstate`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ slot: state.activeSlot })
      }).then(() => showToast(`📂 Estado carregado do Slot ${state.activeSlot}!`)).catch(() => {});
      setQuickMenuOpen(false);
    });
    document.getElementById("qm-rewind").addEventListener("click", () => {
      fetch(`${state.baseUrl}/api/emu/rewind`, { method: "POST" })
        .then(() => showToast("⏪ Voltando 6 segundos...")).catch(() => {});
      setQuickMenuOpen(false);
    });
    document.getElementById("qm-slowmo").addEventListener("click", () => {
      state.slowmoActive = !state.slowmoActive;
      fetch(`${state.baseUrl}/api/emu/slowmo`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ enabled: state.slowmoActive })
      }).then(() => showToast(state.slowmoActive ? "🐢 Câmera Lenta: ON" : "⚡ Velocidade Normal")).catch(() => {});
      setQuickMenuOpen(false);
    });
    document.getElementById("qm-snap").addEventListener("click", () => {
      setQuickMenuOpen(false);
      takeSnapshot();
    });
    document.getElementById("qm-fit").addEventListener("click", () => {
      state.settings.videoFit = state.settings.videoFit === "cover" ? "contain" : "cover";
      persistSettings();
      applySettingsVisuals();
    });
    document.getElementById("qm-pad").addEventListener("click", () => {
      state.touchVisible = !state.touchVisible;
      document.getElementById("touch-pad").classList.toggle("hidden", !state.touchVisible);
      setQuickMenuOpen(false);
    });
    document.getElementById("qm-settings").addEventListener("click", () => {
      setQuickMenuOpen(false);
      openSettings();
    });
    document.getElementById("qm-lib").addEventListener("click", () => closeLiveStream(false));
    document.getElementById("qm-stop").addEventListener("click", () => closeLiveStream(true));

    wireTouchPad();
    applySettingsVisuals();
    refreshGamepadsStatus();
    updateClock();
    setInterval(updateClock, 15000);
    setInterval(refreshGamepadsStatus, 4000);
    scanLan();
  }

  document.addEventListener("DOMContentLoaded", boot);
})();
