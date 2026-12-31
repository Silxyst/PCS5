// language: JavaScript, file: app.js, target: PCS5 Remote Play (Android & TV Box)
(function () {
  "use strict";

  const BRIDGE = window.Pcs5Remote || null;

  const QUALITY_PRESETS = {
    smooth: { fps: 50, q: 62, w: 854 },
    balanced: { fps: 30, q: 72, w: 1280 },
    hd: { fps: 30, q: 82, w: 1600 }
  };

  const I18N = {
    "pt-BR": {
      connectTitle: "Conecte ao seu PC com PCS5",
      connectDesc: "Jogue toda a sua biblioteca de PS2 e PS3 do computador direto no celular ou TV Box em tempo real — sem ocupar espaço, sem BIOS no celular e com controle na tela ou Bluetooth.",
      btnConnect: "Conectar",
      qualityLabel: "Qualidade do Vídeo:",
      lanKicker: "DESCOBERTA AUTOMÁTICA NA REDE",
      lanTitle: "PCs com PCS5 Abertos",
      btnScan: "🔍 Procurar",
      scanHint: "Abra o PCS5 no seu PC Windows na mesma rede Wi-Fi e toque em Procurar.",
      footerTip: "Compatível com Celular, Tablet, TV Box, DualSense e Xbox",
      btnWatchLive: "📺 Ver Tela do PC",
      btnRefresh: "↻ Atualizar",
      btnDisconnect: "Desconectar",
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
      connectDesc: "Play your full PC PlayStation 2 & PlayStation 3 library straight on your phone or TV Box in real time — zero storage or BIOS needed on mobile.",
      btnConnect: "Connect",
      qualityLabel: "Stream Quality:",
      lanKicker: "AUTOMATIC LAN DISCOVERY",
      lanTitle: "PCs Running PCS5",
      btnScan: "🔍 Scan",
      scanHint: "Open PCS5 on your Windows PC on the same Wi-Fi network and tap Scan.",
      footerTip: "Works on Phone, Tablet, TV Box, DualSense & Xbox Controllers",
      btnWatchLive: "📺 View PC Screen",
      btnRefresh: "↻ Refresh",
      btnDisconnect: "Disconnect",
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
      connectDesc: "Juega tu biblioteca de PS2 y PS3 del PC directo en tu móvil o TV Box en tiempo real — sin espacio ni BIOS en el teléfono.",
      btnConnect: "Conectar",
      qualityLabel: "Calidad de Video:",
      lanKicker: "DETECCIÓN AUTOMÁTICA EN RED",
      lanTitle: "PCs con PCS5 Abierto",
      btnScan: "🔍 Buscar",
      scanHint: "Abre PCS5 en tu PC Windows en el mismo Wi-Fi y pulsa Buscar.",
      footerTip: "Compatible con Móvil, Tablet, TV Box, DualSense y Xbox",
      btnWatchLive: "📺 Ver Pantalla PC",
      btnRefresh: "↻ Actualizar",
      btnDisconnect: "Desconectar",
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
    lang: "pt-BR",
    quality: "balanced",
    isTv: false,
    baseUrl: "",
    hostName: "",
    games: [],
    tiles: [],
    selectedIdx: 0,
    touchVisible: true
  };

  function t(key) {
    const pack = I18N[state.lang] || I18N["pt-BR"];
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
    toastTimer = setTimeout(() => el.classList.remove("show"), 3000);
  }

  function showScreen(name) {
    state.screen = name;
    document.querySelectorAll(".screen").forEach((s) => {
      s.classList.toggle("active", s.id === `screen-${name}`);
    });
  }

  function normalizeHostUrl(raw) {
    let v = String(raw || "").trim();
    if (!v) return "";
    v = v.replace(/\/+$/, "");
    if (!/^https?:\/\//i.test(v)) v = `http://${v}`;
    try {
      const u = new URL(v);
      if (!u.port) u.port = "5178";
      return `${u.protocol}//${u.hostname}:${u.port}`;
    } catch (_) {
      return v;
    }
  }

  function applyTranslations() {
    document.querySelectorAll("[data-i18n]").forEach((el) => {
      const key = el.getAttribute("data-i18n");
      el.textContent = t(key);
    });
  }

  function renderLangButtons() {
    const wrap = document.getElementById("lang-pills");
    if (!wrap) return;
    const langs = [
      ["pt-BR", "PT"],
      ["en-US", "EN"],
      ["es-ES", "ES"]
    ];
    wrap.innerHTML = langs
      .map(
        ([code, label]) =>
          `<button class="lang-btn${state.lang === code ? " active" : ""}" data-lang="${code}" type="button">${label}</button>`
      )
      .join("");
    wrap.querySelectorAll(".lang-btn").forEach((btn) => {
      btn.addEventListener("click", () => {
        state.lang = btn.getAttribute("data-lang");
        if (BRIDGE && BRIDGE.saveLanguage) BRIDGE.saveLanguage(state.lang);
        applyTranslations();
        renderLangButtons();
      });
    });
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

      const pill = document.getElementById("connected-host-pill");
      if (pill) pill.textContent = `● ${state.hostName}`;

      await loadPcLibrary();
      showScreen("library");
    } catch (_) {
      showToast(t("connError"));
    }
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
          path: g.path || "",
          cover
        };
      });
    } catch (_) {
      state.games = [];
    }

    state.tiles = [
      {
        type: "live",
        id: "__live",
        icon: "📺",
        title: t("liveTileTitle"),
        subtitle: t("liveTileSub")
      },
      ...state.games
    ];
    state.selectedIdx = 0;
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
        const art = tile.cover
          ? `<img class="tile-cover" src="${escapeHtml(tile.cover)}" alt="${escapeHtml(tile.title)}" onerror="this.style.display='none'" />`
          : `<div class="tile-icon">💿</div><div class="tile-label">${escapeHtml(tile.title)}</div>`;
        return `
          <button class="tile${sel}" data-idx="${idx}" type="button">
            <span class="${badgeCls}">${escapeHtml(tile.platform)}</span>
            ${art}
          </button>
        `;
      })
      .join("");

    wrap.querySelectorAll(".tile").forEach((btn) => {
      btn.addEventListener("click", () => {
        const idx = Number(btn.getAttribute("data-idx"));
        if (idx === state.selectedIdx) {
          activateLibraryTile();
        } else {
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
      badges.innerHTML = `
        <span class="pill ok">${escapeHtml(tile.platform)}</span>
        ${tile.serial ? `<span class="pill">${escapeHtml(tile.serial)}</span>` : ""}
      `;
      title.textContent = tile.title;
      sub.textContent = `${state.hostName} • Remote Play`;
      actions.innerHTML = `<button class="ps5-btn primary" id="btn-hero-go">${escapeHtml(t("btnPlayNow"))}</button>`;
      document.getElementById("btn-hero-go").onclick = () => launchPcGame(tile);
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
        body: JSON.stringify({ id: tile.id, path: tile.path, platform: tile.platform })
      });
    } catch (_) {}
    openLiveStream(tile.title);
  }

  function openLiveStream(title) {
    const preset = QUALITY_PRESETS[state.quality] || QUALITY_PRESETS.balanced;
    const img = document.getElementById("stream-video");
    const badge = document.getElementById("stream-status-badge");
    if (badge) badge.textContent = `● AO VIVO • ${title || state.hostName}`;

    const touchEl = document.getElementById("touch-pad");
    state.touchVisible = !state.isTv;
    if (touchEl) touchEl.classList.toggle("hidden", !state.touchVisible);

    img.src = `${state.baseUrl}/stream?fps=${preset.fps}&q=${preset.q}&w=${preset.w}&t=${Date.now()}`;
    showScreen("stream");
  }

  function closeLiveStream(stopGameOnPc) {
    const img = document.getElementById("stream-video");
    if (img) img.src = "";
    if (stopGameOnPc && state.baseUrl) {
      fetch(`${state.baseUrl}/api/stop`, { method: "POST" }).catch(() => {});
    }
    showScreen("library");
  }

  function sendInput(button, pressed) {
    if (!state.baseUrl) return;
    fetch(`${state.baseUrl}/api/input`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ button, pressed })
    }).catch(() => {});
  }

  function wireTouchPad() {
    document.querySelectorAll("#touch-pad .pad-btn").forEach((btn) => {
      const code = btn.getAttribute("data-btn");
      const down = (e) => {
        e.preventDefault();
        btn.classList.add("pressed");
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
  }

  function scanLan() {
    const list = document.getElementById("discovered-list");
    if (list) list.innerHTML = `<div class="empty-hint">${escapeHtml(t("scanning"))}</div>`;
    if (BRIDGE && BRIDGE.discoverPcs) {
      BRIDGE.discoverPcs();
    } else {
      setTimeout(() => window.onPcs5Discovered([]), 500);
    }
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

  // Native Android D-Pad / Bluetooth Gamepad / TV Remote bridge
  window.onPcs5RemoteKey = function (button, isDown) {
    if (state.screen === "stream") {
      if (button === "CIRCLE" && isDown && state.isTv) {
        sendInput("CIRCLE", true);
        return;
      }
      sendInput(button, isDown);
      return;
    }

    if (!isDown) return;
    if (state.screen === "library") {
      if (button === "LEFT") {
        state.selectedIdx = Math.max(0, state.selectedIdx - 1);
        renderLibraryCarousel();
        renderLibraryHero();
      } else if (button === "RIGHT") {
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
        if (info.lang && I18N[info.lang]) state.lang = info.lang;
        if (info.quality && QUALITY_PRESETS[info.quality]) state.quality = info.quality;
        if (info.savedHost) document.getElementById("host-input").value = info.savedHost;
      } catch (_) {}
    }

    const devPill = document.getElementById("device-pill");
    if (devPill) devPill.textContent = state.isTv ? "📺 TV Box" : "📱 Android";

    document.querySelectorAll("#quality-pills .q-pill").forEach((btn) => {
      btn.classList.toggle("active", btn.getAttribute("data-q") === state.quality);
      btn.addEventListener("click", () => {
        state.quality = btn.getAttribute("data-q");
        if (BRIDGE && BRIDGE.saveQuality) BRIDGE.saveQuality(state.quality);
        document.querySelectorAll("#quality-pills .q-pill").forEach((b) =>
          b.classList.toggle("active", b.getAttribute("data-q") === state.quality)
        );
      });
    });

    document.getElementById("btn-connect").addEventListener("click", () => {
      connectToPc(document.getElementById("host-input").value);
    });
    document.getElementById("btn-scan").addEventListener("click", scanLan);
    document.getElementById("btn-watch-live").addEventListener("click", () => openLiveStream(state.hostName));
    document.getElementById("btn-refresh-lib").addEventListener("click", loadPcLibrary);
    document.getElementById("btn-disconnect").addEventListener("click", () => showScreen("connect"));

    document.getElementById("btn-toggle-pad").addEventListener("click", () => {
      state.touchVisible = !state.touchVisible;
      document.getElementById("touch-pad").classList.toggle("hidden", !state.touchVisible);
    });
    document.getElementById("btn-stream-ps").addEventListener("click", () => {
      sendInput("PS", true);
      setTimeout(() => sendInput("PS", false), 120);
    });
    document.getElementById("btn-stream-lib").addEventListener("click", () => closeLiveStream(false));
    document.getElementById("btn-stream-stop").addEventListener("click", () => closeLiveStream(true));

    wireTouchPad();
    applyTranslations();
    renderLangButtons();
    updateClock();
    setInterval(updateClock, 15000);
    scanLan();
  }

  document.addEventListener("DOMContentLoaded", boot);
})();
