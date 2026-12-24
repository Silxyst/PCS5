// language: JavaScript, file: web-ps5-ui/public/app.js, target: PCS5 PlayStation 5 Console OS
function escapeHtml(str) {
  return String(str ?? '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}

const state = {
  config: null,
  games: [],
  projectStatus: null,
  systemStats: null,
  captures: [],
  galleryFilter: 'all',
  lightboxItem: null,
  gameOptionsTarget: null,
  selectedSlot: 0, // 0 = Boas-vindas (Welcome Hub), 1..N = Jogos, N+1..N+3 = Utilitários
  activeTab: 'games',
  hubScrolled: false,
  homeFocusZone: 'strip', // 'strip' | 'hub' | 'topbar' | 'media'
  controlCenterOpen: false,
  settingsOpen: false,
  libraryOpen: false,
  projectOpen: false,
  galleryOpen: false,
  switcherOpen: false,
  gameOptionsOpen: false,
  profileOpen: false,
  trophiesOpen: false,
  storeOpen: false,
  netplayOpen: false,
  userSwitcherOpen: false,
  pcsx2Ready: false,
  hasLocalGames: false,
  lastPadMove: 0,
  detectedLayout: null,
  connectedPads: [],
  prevButtonsByPad: {},
};

let externalGameRunning = false;
let externalGameFocused = false;

function getActiveGame() {
  if (state.selectedSlot >= 1 && state.selectedSlot <= state.games.length) {
    return state.games[state.selectedSlot - 1];
  }
  return null;
}

const CONTROLLER_GLYPHS = {
  playstation: {
    name: 'PlayStation',
    confirm: '✕',
    cancel: '○',
    favorite: '□',
    library: '△',
    prevTab: 'L1',
    nextTab: 'R1',
    guide: 'PS / Share',
    options: 'Options',
    nav: 'D-Pad',
    confirmCls: 'ps-btn',
    cancelCls: 'ps-btn',
    favCls: 'ps-btn',
    libCls: 'ps-btn',
  },
  xbox: {
    name: 'Xbox',
    confirm: 'A',
    cancel: 'B',
    favorite: 'X',
    library: 'Y',
    prevTab: 'LB',
    nextTab: 'RB',
    guide: 'Xbox / View',
    options: 'Menu',
    nav: 'D-Pad',
    confirmCls: 'xbox-a',
    cancelCls: 'xbox-b',
    favCls: 'xbox-x',
    libCls: 'xbox-y',
  },
  nintendo: {
    name: 'Nintendo Switch',
    confirm: 'A',
    cancel: 'B',
    favorite: 'Y',
    library: 'X',
    prevTab: 'L',
    nextTab: 'R',
    guide: 'Home / −',
    options: '+',
    nav: 'D-Pad',
    confirmCls: 'nin-btn',
    cancelCls: 'nin-btn',
    favCls: 'nin-btn',
    libCls: 'nin-btn',
  },
  generic: {
    name: 'USB / DirectInput',
    confirm: 'B1',
    cancel: 'B2',
    favorite: 'B3',
    library: 'B4',
    prevTab: 'L1',
    nextTab: 'R1',
    guide: 'Select',
    options: 'Start',
    nav: 'D-Pad',
    confirmCls: '',
    cancelCls: '',
    favCls: '',
    libCls: '',
  },
  keyboard: {
    name: 'Teclado / Mouse',
    confirm: 'Enter',
    cancel: 'Esc',
    favorite: 'F',
    library: '/',
    prevTab: 'Q',
    nextTab: 'E',
    guide: 'Tab',
    options: 'F2',
    nav: '← →',
    confirmCls: '',
    cancelCls: '',
    favCls: '',
    libCls: '',
  },
};

const DEFAULT_CUSTOMIZATION = {
  preset: 'ps5-classic',
  accentColor: '#58c4ff',
  focusRingColor: '#ffffff',
  bgMode: 'dynamic',
  customWallpaper: '',
  avatarImage: '',
  avatarGradient: 'linear-gradient(135deg, #0070d1 0%, #38bdf8 100%)',
  tileScale: 100,
  glassBlur: 26,
  vignetteOpacity: 92,
  showWaves: true,
  showDust: true,
  showTrophyWidget: true,
  showFooterHints: true,
  showBootSplash: true,
  ambientVolume: 100,
  sfxVolume: 100,
};

const THEME_PRESETS = {
  'ps5-classic': {
    accentColor: '#58c4ff',
    focusRingColor: '#ffffff',
    avatarGradient: 'linear-gradient(135deg, #0070d1 0%, #58c4ff 100%)',
    waveA: 'rgba(245, 205, 118, 0.07)',
    waveB: 'rgba(88, 196, 255, 0.08)',
  },
  'ps-30th': {
    accentColor: '#d1d5db',
    focusRingColor: '#f3f4f6',
    avatarGradient: 'linear-gradient(135deg, #4b5563 0%, #9ca3af 100%)',
    waveA: 'rgba(209, 213, 219, 0.09)',
    waveB: 'rgba(156, 163, 175, 0.07)',
  },
  'obsidian-gold': {
    accentColor: '#f5c451',
    focusRingColor: '#fde68a',
    avatarGradient: 'linear-gradient(135deg, #92400e 0%, #f5c451 100%)',
    waveA: 'rgba(245, 196, 81, 0.1)',
    waveB: 'rgba(255, 240, 180, 0.06)',
  },
  'crimson-ds': {
    accentColor: '#fb3b6e',
    focusRingColor: '#ffe4e6',
    avatarGradient: 'linear-gradient(135deg, #881337 0%, #fb3b6e 100%)',
    waveA: 'rgba(251, 59, 110, 0.09)',
    waveB: 'rgba(253, 164, 175, 0.06)',
  },
  'emerald-pulse': {
    accentColor: '#34d399',
    focusRingColor: '#d1fae5',
    avatarGradient: 'linear-gradient(135deg, #065f46 0%, #34d399 100%)',
    waveA: 'rgba(52, 211, 153, 0.09)',
    waveB: 'rgba(110, 231, 183, 0.06)',
  },
  'violet-neon': {
    accentColor: '#c084fc',
    focusRingColor: '#f3e8ff',
    avatarGradient: 'linear-gradient(135deg, #581c87 0%, #c084fc 100%)',
    waveA: 'rgba(192, 132, 252, 0.09)',
    waveB: 'rgba(232, 121, 249, 0.06)',
  },
};

const ambientSettings = {
  showWaves: true,
  showDust: true,
  waveA: 'rgba(245, 205, 118, 0.07)',
  waveB: 'rgba(88, 196, 255, 0.08)',
};

const $ = (id) => document.getElementById(id);

function showToast(msg, duration = 3400) {
  const el = $('toast');
  el.textContent = msg;
  el.classList.add('show');
  clearTimeout(showToast._timer);
  showToast._timer = setTimeout(() => el.classList.remove('show'), duration);
}

function formatPlayTime(minutes = 0) {
  if (!minutes) return 'Pronto para jogar';
  const h = Math.floor(minutes / 60);
  const m = minutes % 60;
  return h > 0 ? `${h}h ${m}m jogados` : `${m}m jogados`;
}

function upscaleLabel(scale) {
  const map = { 1: '480p', 2: '720p', 3: '1080p', 4: '1440p', 6: '4K', 8: '5K' };
  return `${scale}x ${map[scale] || 'HD'}`;
}

let lastClockText = '';
function updateClock() {
  if (externalGameFocused) return;
  const now = new Date();
  const formatted = now.toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' });
  if (formatted !== lastClockText) {
    lastClockText = formatted;
    $('clock').textContent = formatted;
  }
}
setInterval(updateClock, 2000);
updateClock();

// Authentic PS5 Volumetric Silk-Wave Ribbons + Floating Golden Dust
(function initPS5Ambient() {
  const canvas = $('ambient-canvas');
  const ctx = canvas.getContext('2d');
  let w = 0;
  let h = 0;

  const dust = Array.from({ length: 64 }, (_, i) => ({
    x: Math.random(),
    y: Math.random(),
    r: 0.7 + Math.random() * 1.9,
    vx: 0.00005 + Math.random() * 0.00014,
    vy: -0.00008 - Math.random() * 0.00008,
    phase: Math.random() * Math.PI * 2,
    gold: i % 2 === 0,
  }));

  function resize() {
    w = canvas.width = window.innerWidth;
    h = canvas.height = window.innerHeight;
  }
  window.addEventListener('resize', resize);
  resize();

  function drawSilkWave(t, yBase, amp, freq, colorA, colorB, lineWidth) {
    ctx.save();
    ctx.beginPath();
    for (let x = 0; x <= w; x += 28) {
      const nx = x / w;
      const y = yBase + Math.sin(nx * freq + t * 0.45) * amp + Math.cos(nx * (freq * 0.6) - t * 0.3) * (amp * 0.5);
      if (x === 0) ctx.moveTo(x, y);
      else ctx.lineTo(x, y);
    }
    const grad = ctx.createLinearGradient(0, yBase - amp, w, yBase + amp);
    grad.addColorStop(0, 'rgba(0,0,0,0)');
    grad.addColorStop(0.25, colorA);
    grad.addColorStop(0.75, colorB);
    grad.addColorStop(1, 'rgba(0,0,0,0)');
    ctx.strokeStyle = grad;
    ctx.lineWidth = lineWidth;
    ctx.stroke();
    ctx.restore();
  }

  function frame(ts) {
    if (externalGameFocused || document.hidden) {
      setTimeout(() => requestAnimationFrame(frame), 350);
      return;
    }
    ctx.clearRect(0, 0, w, h);
    const t = ts * 0.001;

    if (ambientSettings.showWaves) {
      drawSilkWave(t, h * 0.46, 52, 3.2, ambientSettings.waveA, ambientSettings.waveB, 44);
      drawSilkWave(t + 1.8, h * 0.54, 42, 2.7, ambientSettings.waveB, ambientSettings.waveA, 28);
    }

    if (ambientSettings.showDust) {
      for (const p of dust) {
        p.x = (p.x + p.vx) % 1;
        p.y = (p.y + p.vy + 1) % 1;
        const alpha = 0.14 + 0.42 * (0.5 + 0.5 * Math.sin(t * 1.4 + p.phase));
        ctx.beginPath();
        ctx.arc(p.x * w, p.y * h, p.r, 0, Math.PI * 2);
        ctx.fillStyle = p.gold
          ? `rgba(255, 220, 145, ${alpha})`
          : `rgba(130, 210, 255, ${alpha * 0.85})`;
        ctx.fill();
      }
    }
    requestAnimationFrame(frame);
  }
  requestAnimationFrame(frame);
})();

async function api(url, opts = {}) {
  const res = await fetch(url, {
    headers: { 'Content-Type': 'application/json' },
    ...opts,
  });
  const data = await res.json();
  if (!res.ok) throw new Error(data.error || 'Erro na requisição');
  return data;
}

async function loadAll() {
  state.config = await api('/api/config');
  window.ps5Audio.setEnabled(state.config.uiAudio);
  const cust = { ...DEFAULT_CUSTOMIZATION, ...(state.config.customization || {}) };
  if (!cust.showBootSplash) {
    $('boot-splash').classList.add('hidden');
  }
  const [gameData, projectStatus, systemStats] = await Promise.all([
    api('/api/games'),
    api('/api/project-status').catch(() => null),
    api('/api/system-stats').catch(() => null),
  ]);
  state.games = gameData.games;
  state.pcsx2Ready = gameData.pcsx2Ready;
  state.hasLocalGames = gameData.hasLocalGames;
  state.projectStatus = projectStatus;
  state.systemStats = systemStats;
  if (state.selectedSlot > state.games.length) state.selectedSlot = 0;

  syncConfigUI();
  applyCustomization();
  if (window.pcs5I18n && state.config.language && window.pcs5I18n.current !== state.config.language) {
    window.pcs5I18n.apply(state.config.language);
  }
  refreshConnectedPads();
  renderCarousel();
  renderHero();
  renderProjectStatus(projectStatus);
  renderSystemStats(systemStats);
  renderLibraryGrid();
  if (typeof maybeShowBootUserSelect === 'function') {
    const splash = $('boot-splash');
    if (bootDismissed || !splash || splash.classList.contains('hidden')) {
      maybeShowBootUserSelect();
    }
  }
}

function applyCustomization() {
  const cust = { ...DEFAULT_CUSTOMIZATION, ...((state.config && state.config.customization) || {}) };
  const root = document.documentElement;
  const preset = THEME_PRESETS[cust.preset] || THEME_PRESETS['ps5-classic'];

  root.style.setProperty('--ps5-cyan', cust.accentColor || preset.accentColor);
  root.style.setProperty('--ps5-focus-ring', cust.focusRingColor || preset.focusRingColor);
  root.style.setProperty('--tile-scale', String((Number(cust.tileScale) || 100) / 100));
  root.style.setProperty('--glass-blur', `${Number(cust.glassBlur ?? 26)}px`);
  root.style.setProperty('--vignette-alpha', String((Number(cust.vignetteOpacity ?? 92)) / 100));

  ambientSettings.showWaves = cust.showWaves !== false;
  ambientSettings.showDust = cust.showDust !== false;
  ambientSettings.waveA = preset.waveA;
  ambientSettings.waveB = preset.waveB;

  const avatar = $('avatar-btn');
  if (cust.avatarImage) {
    avatar.classList.add('has-img');
    avatar.style.background = '';
    avatar.style.backgroundImage = `url('/api/cover?file=${encodeURIComponent(cust.avatarImage)}')`;
    avatar.style.backgroundSize = 'cover';
    avatar.style.backgroundPosition = 'center';
    avatar.style.backgroundRepeat = 'no-repeat';
  } else {
    avatar.classList.remove('has-img');
    avatar.style.backgroundImage = '';
    avatar.style.backgroundSize = '';
    avatar.style.backgroundPosition = '';
    avatar.style.backgroundRepeat = '';
    avatar.style.background = cust.avatarGradient || preset.avatarGradient;
  }

  $('trophy-widget').classList.toggle('hidden', cust.showTrophyWidget === false);
  $('footer-bar').classList.toggle('hidden', cust.showFooterHints === false);
  $('hero-upscale-chip').style.color = cust.accentColor || preset.accentColor;

  window.ps5Audio.setVolumes(cust.ambientVolume ?? 100, cust.sfxVolume ?? 100);
}

function setElText(id, text) { const el = $(id); if (el) el.textContent = text; }
function setElVal(id, val) { const el = $(id); if (el) el.value = val; }
function setElCheck(id, checked) { const el = $(id); if (el) el.checked = Boolean(checked); }
function onEl(id, ev, fn) { const el = $(id); if (el) el.addEventListener(ev, fn); }

function syncConfigUI() {
  const c = state.config;
  if (!c) return;
  $('avatar-btn').textContent = (c.username || 'A')[0].toUpperCase();
  $('avatar-btn').title = `Perfil: ${c.username || 'AN0N'}`;
  $('hero-upscale-chip').textContent = `${upscaleLabel(c.upscale || 3)} • ${c.renderer || 'Software'}`;
  $('cc-pcsx2-status').textContent = 'PCS5 GPU Engine (Vulkan 1.3 / DX12)';

  setElText('cfg-pcsx2-label', c.pcsx2Path || 'Não configurado');
  setElText('cfg-bios-label', c.biosDir || 'Não configurado');
  setElVal('cfg-renderer', c.renderer || 'Software');
  setElVal('cfg-upscale', String(c.upscale || 3));
  setElCheck('cfg-widescreen', c.widescreen !== false);
  setElCheck('cfg-rewind-enabled', c.rewindEnabled === true);
  setElVal('cfg-anisotropy', String(c.anisotropy ?? 16));
  setElCheck('cfg-vsync', c.vsync !== false);
  setElCheck('cfg-nointerlace', c.noInterlacing !== false);
  setElCheck('cfg-showfps', Boolean(c.showFps));
  setElCheck('cfg-showres', Boolean(c.showResolution));
  setElCheck('cfg-fullscreen', Boolean(c.fullscreen));
  setElVal('cfg-username', c.username || 'AN0N');
  const lang = c.language || 'pt-BR';
  setElVal('cfg-language', lang);
  setElVal('cfg-discord-client-id', c.discordClientId || '');
  setElCheck('cfg-obs-mode', Boolean(c.obsGameCaptureMode));
  setElCheck('cfg-minimize-tray', Boolean(c.minimizeToTrayOnClose));
  setElCheck('cfg-auto-update-check', c.autoUpdateCheck !== false);
  setElCheck('cfg-auto-update-download', c.autoUpdateDownload !== false);
  setElCheck('cfg-auto-update-install', c.autoUpdateInstall !== false);
  window.pcs5I18n?.apply(lang);
  setElVal('cfg-emu-vol', String(c.emuVolume ?? 100));
  setElText('val-emu-vol', `${c.emuVolume ?? 100}%`);
  setElCheck('cfg-fastboot', Boolean(c.fastBoot));
  setElCheck('cfg-cheats', Boolean(c.cheats));
  setElCheck('cfg-uiaudio', Boolean(c.uiAudio));
  setElCheck('cfg-showcase', Boolean(c.showShowcaseWhenEmpty));
  setElCheck('cfg-discord-rpc', c.discordRpcEnabled !== false);
  setElCheck('cfg-clip-recorder', c.clipRecorderEnabled !== false);
  setElCheck('cfg-trophy-popups', c.trophyPopupsEnabled !== false);
  setElCheck('cfg-rewind-enabled', c.rewindEnabled !== false);
  setElCheck('cfg-user-select-boot', Boolean(c.showUserSelectOnBoot));
  setElCheck('cfg-cloud-autosync', Boolean(c.cloudAutoSync));
  setElText('cloud-sync-dir-label', c.cloudSyncDir || 'Nenhuma pasta de nuvem configurada ainda.');
  setElText('cc-toggle-sfx', `Efeitos UI: ${c.uiAudio ? 'ON' : 'OFF'}`);
  setElText('cc-toggle-ambient', `Música Ambiente: ${window.ps5Audio.ambientEnabled ? 'ON' : 'OFF'}`);

  const cust = { ...DEFAULT_CUSTOMIZATION, ...(c.customization || {}) };
  document.querySelectorAll('#preset-grid .preset-card').forEach((card) => {
    card.classList.toggle('active', card.dataset.preset === cust.preset);
  });
  $('cfg-accent').value = cust.accentColor || '#58c4ff';
  $('cfg-focus-ring').value = cust.focusRingColor || '#ffffff';
  $('cfg-bg-mode').value = cust.bgMode || 'dynamic';
  $('cfg-wallpaper-label').textContent = cust.customWallpaper
    ? formatWallpaperLabel(cust.customWallpaper)
    : 'Nenhuma mídia selecionada';
  $('cfg-avatar-label').textContent = cust.avatarImage
    ? cust.avatarImage.split('\\').pop()
    : 'Avatar padrão com inicial';
  $('cfg-tile-scale').value = String(cust.tileScale ?? 100);
  $('val-tile-scale').textContent = `${cust.tileScale ?? 100}%`;
  $('cfg-glass-blur').value = String(cust.glassBlur ?? 26);
  $('val-glass-blur').textContent = `${cust.glassBlur ?? 26}px`;
  $('cfg-vignette').value = String(cust.vignetteOpacity ?? 92);
  $('val-vignette').textContent = `${cust.vignetteOpacity ?? 92}%`;
  $('cfg-ambient-vol').value = String(cust.ambientVolume ?? 100);
  $('val-ambient-vol').textContent = `${cust.ambientVolume ?? 100}%`;
  $('cfg-sfx-vol').value = String(cust.sfxVolume ?? 100);
  $('val-sfx-vol').textContent = `${cust.sfxVolume ?? 100}%`;
  $('cfg-waves').checked = cust.showWaves !== false;
  $('cfg-dust').checked = cust.showDust !== false;
  $('cfg-trophy-widget').checked = cust.showTrophyWidget !== false;
  $('cfg-footer-hints').checked = cust.showFooterHints !== false;
  $('cfg-boot-splash').checked = cust.showBootSplash !== false;

  const ctrlLayout = c.controllerLayout || 'auto';
  $('cfg-controller-layout').value = ctrlLayout;
  $('cfg-swap-confirm').checked = Boolean(c.swapConfirmCancel);
  document.querySelectorAll('#cc-layout-group button').forEach((btn) => {
    btn.classList.toggle('active', btn.dataset.layout === ctrlLayout);
  });
  updateControllerPrompts();

  document.querySelectorAll('#cc-upscale-group button').forEach((btn) => {
    const active = Number(btn.dataset.scale) === Number(c.upscale);
    btn.style.background = active ? '#ffffff' : 'rgba(255,255,255,0.1)';
    btn.style.color = active ? '#050814' : '#ffffff';
  });

  const activeProf = c.performanceProfile || 'balanced';
  document.querySelectorAll('#cc-profile-group button').forEach((btn) => {
    btn.classList.toggle('active', btn.dataset.profile === activeProf);
  });
}

async function saveConfigPatch(patch) {
  state.config = await api('/api/config', {
    method: 'POST',
    body: JSON.stringify(patch),
  });
  window.ps5Audio.setEnabled(state.config.uiAudio);
  syncConfigUI();
  applyCustomization();
}

async function saveCustomizationPatch(patch) {
  await saveConfigPatch({ customization: patch });
}

function tileBackgroundStyle(game) {
  if (game.coverUrl) return `background-image: url('${game.coverUrl}');`;
  const [c1, c2, c3] = game.gradient || ['#102446', '#1e3a8a', '#060b18'];
  return `background: linear-gradient(145deg, ${c1} 0%, ${c2} 55%, ${c3} 100%);`;
}

function renderCarousel() {
  const strip = $('game-strip');
  const frag = document.createDocumentFragment();

  // Slot 0: Official PS5 Welcome Hub ("Boas-vindas") with 2x2 PlayStation Shapes SVG
  const welcomeTile = document.createElement('div');
  welcomeTile.className = `game-tile utility-tile ${state.selectedSlot === 0 ? 'active' : ''}`;
  welcomeTile.innerHTML = `
    <div class="game-tile-inner">
      <svg width="34" height="34" viewBox="0 0 32 32" fill="none" stroke="currentColor" stroke-width="2.1" stroke-linecap="round" stroke-linejoin="round">
        <rect x="4" y="4" width="9" height="9" rx="1"/>
        <polygon points="23,4 28,13 18,13"/>
        <path d="M4.5 19.5l8 8M12.5 19.5l-8 8"/>
        <circle cx="23" cy="23.5" r="4.5"/>
      </svg>
    </div>
  `;
  welcomeTile.addEventListener('click', () => {
    if (state.selectedSlot === 0) openProjectInspector();
    else selectSlot(0);
  });
  frag.appendChild(welcomeTile);

  const hasRealGames = state.games.some((g) => !g.isBuiltinDemo);
  state.games.forEach((game, idx) => {
    const slot = idx + 1;
    // Hide the built-in tech demo tile once the user has real PS2/PS3 games installed
    if (hasRealGames && game.isBuiltinDemo) return;
    const platFilter = state.homePlatformFilter || 'all';
    const gamePlat = (game.platform || 'ps2').toLowerCase();
    if (platFilter !== 'all' && gamePlat !== platFilter) return;
    const tile = document.createElement('div');
    tile.className = `game-tile ${state.selectedSlot === slot ? 'active' : ''}`;
    const hasCover = Boolean(game.coverUrl);
    tile.innerHTML = `
      <div class="game-tile-inner">
        <div class="tile-art ${hasCover ? '' : 'no-cover'}" style="${tileBackgroundStyle(game)}">
          ${game.platform === 'ps3' ? '<span class="tile-platform-badge ps3">PS3</span>' : ''}
          ${game.favorite ? '<span class="tile-fav-dot">★</span>' : ''}
          ${!hasCover ? `<div class="tile-monogram">${escapeHtml(game.title)}</div>` : ''}
          <span class="tile-disc-icon">◎</span>
        </div>
      </div>
    `;
    tile.addEventListener('click', () => {
      if (state.selectedSlot === slot) launchSelectedGame('default');
      else selectSlot(slot);
    });
    frag.appendChild(tile);
  });

  // Project & BIOS Inspector utility tile (matching PS5 Media Gallery tile)
  const inspSlot = state.games.length + 1;
  const inspTile = document.createElement('div');
  inspTile.className = `game-tile utility-tile ${state.selectedSlot === inspSlot ? 'active' : ''}`;
  inspTile.dataset.utility = 'inspector';
  inspTile.title = 'Inspetor do Sistema PCS5 & BIOS';
  inspTile.innerHTML = `
    <div class="game-tile-inner">
      <svg width="26" height="26" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9"><rect x="3" y="4" width="18" height="14" rx="2"/><path d="M8 20h8"/><path d="M9 11l2 2 4-4"/></svg>
      <div style="font-size:10.5px;">Sistema</div>
    </div>
  `;
  inspTile.addEventListener('click', () => {
    selectSlot(inspSlot);
    openProjectInspector();
  });
  frag.appendChild(inspTile);

  // Media Gallery utility tile
  const galSlot = state.games.length + 2;
  const galTile = document.createElement('div');
  galTile.className = `game-tile utility-tile ${state.selectedSlot === galSlot ? 'active' : ''}`;
  galTile.dataset.utility = 'gallery';
  galTile.title = 'Galeria de Mídia PCS5 (F5)';
  galTile.innerHTML = `
    <div class="game-tile-inner">
      <svg width="26" height="26" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9"><rect x="3" y="4" width="18" height="16" rx="2"/><circle cx="8.5" cy="9.5" r="1.5"/><path d="M21 15l-5-5L5 20"/></svg>
      <div style="font-size:10.5px;">Galeria</div>
    </div>
  `;
  galTile.addEventListener('click', () => {
    selectSlot(galSlot);
    openGallery();
  });
  frag.appendChild(galTile);

  // PS5 Game Library utility tile (matching PS5 9-dot + controller icon)
  const libSlot = state.games.length + 3;
  const libTile = document.createElement('div');
  libTile.className = `game-tile utility-tile ${state.selectedSlot === libSlot ? 'active' : ''}`;
  libTile.dataset.utility = 'library';
  libTile.title = 'Biblioteca de Jogos';
  libTile.innerHTML = `
    <div class="game-tile-inner">
      <svg width="24" height="24" viewBox="0 0 24 24" fill="currentColor">
        <circle cx="5" cy="5" r="1.6"/><circle cx="10.5" cy="5" r="1.6"/><circle cx="16" cy="5" r="1.6"/>
        <circle cx="5" cy="10.5" r="1.6"/><circle cx="10.5" cy="10.5" r="1.6"/><circle cx="16" cy="10.5" r="1.6"/>
        <path d="M11 14c-1.5 0-2.7 1-3 2.5L7.3 20c-.2 1 .6 2 1.6 2 .8 0 1.4-.5 1.7-1.2l.4-.8h5l.4.8c.3.7.9 1.2 1.7 1.2 1 0 1.8-1 1.6-2l-.7-3.5C18.7 15 17.5 14 16 14h-5z"/>
      </svg>
      <div style="font-size:10.5px;">Biblioteca</div>
    </div>
  `;
  libTile.addEventListener('click', () => {
    selectSlot(libSlot);
    openLibrary();
  });
  frag.appendChild(libTile);
  strip.replaceChildren(frag);
}

function renderActivityCards(game) {
  const strip = $('activity-strip');
  $('hub-game-name').textContent = game.title;
  const c = state.config || {};
  const ov = game.override || {};
  const effectiveUpscale = ov.upscale || c.upscale || 3;
  const effectiveRenderer = ov.renderer || c.renderer || 'OpenGL';
  const cards = [
    {
      tag: 'RETOMAR ATIVIDADE',
      title: 'Iniciar com Fast Boot',
      desc: 'Pula a abertura da BIOS e entra direto no jogo.',
      action: () => launchSelectedGame('fastboot'),
    },
    {
      tag: 'EXPERIÊNCIA CLÁSSICA',
      title: 'Full Boot (Abertura PS2)',
      desc: 'Inicia com a sequência original de boot do PlayStation 2.',
      action: () => launchSelectedGame('fullboot'),
    },
    {
      tag: 'PERFIL DO JOGO',
      title: `Upscaling ${upscaleLabel(effectiveUpscale)} • ${effectiveRenderer}`,
      desc: ov.profile || ov.upscale || ov.renderer
        ? 'Perfil exclusivo deste jogo ativo • Clique para personalizar.'
        : 'Usando perfil global • Clique para personalizar este jogo.',
      action: () => openGameOptions(game),
    },
    {
      tag: 'COLEÇÃO',
      title: game.favorite ? 'Remover dos Favoritos' : 'Fixar nos Favoritos',
      desc: 'Mantém este título fixado no início da sua barra PS5.',
      action: () => toggleFavorite(),
    },
  ];

  const renderCardsList = (list) => {
    const frag = document.createDocumentFragment();
    list.forEach((item) => {
      const el = document.createElement('div');
      el.className = 'activity-card';
      if (item.thumb) {
        el.style.backgroundImage = `linear-gradient(180deg, rgba(8,14,28,0.52), rgba(6,10,22,0.92)), url('${item.thumb}')`;
        el.style.backgroundSize = 'cover';
        el.style.backgroundPosition = 'center';
      }
      el.innerHTML = `
        <div>
          <div class="activity-tag">${item.tag}</div>
          <h4>${item.title}</h4>
        </div>
        <p>${item.desc}</p>
      `;
      el.addEventListener('click', item.action);
      frag.appendChild(el);
    });
    strip.replaceChildren(frag);
  };

  renderCardsList(cards);

  if (game.path && !game.showcase) {
    api(`/api/activities?path=${encodeURIComponent(game.path)}`)
      .then((res) => {
        if (!res || !Array.isArray(res.items) || res.items.length === 0) return;
        const customCards = res.items.map((a) => ({
          tag: `🔖 CARTÃO DE ATIVIDADE • SLOT ${a.slot + 1}`,
          title: a.title,
          desc: 'Clique para pular direto para este momento exato do jogo.',
          thumb: a.thumbnailUrl,
          action: async () => {
            showToast(`🔖 Carregando "${a.title}"...`, 3200);
            const r = await api('/api/activities/launch', { method: 'POST', body: JSON.stringify({ id: a.id }) }).catch((e) => ({ ok: false, error: e.message }));
            if (r && r.ok) {
              if (r.externalRenderer) { externalGameRunning = true; externalGameFocused = true; }
            } else {
              showToast(r?.error || 'Falha ao abrir Cartão de Atividade');
            }
          },
        }));
        renderCardsList([...customCards, ...cards]);
      })
      .catch(() => {});
  }

  if (!game.showcase && game.serial && game.serial !== 'PS2-DISC') {
    api(`/api/game/savestates?serial=${encodeURIComponent(game.serial)}`)
      .then((res) => {
        if (!res || !Array.isArray(res.slots) || res.slots.length === 0) return;
        const latest = res.slots[0];
        const when = new Date(latest.modifiedAt).toLocaleString('pt-BR', { dateStyle: 'short', timeStyle: 'short' });
        const quickResumeCard = {
          tag: 'QUICK RESUME • SAVE STATE',
          title: `Retomar Slot ${latest.slot + 1}`,
          desc: `Salvo em ${when} • Carrega o jogo direto do ponto salvo via PINE.`,
          action: () => launchSelectedGame('fastboot', latest.slot),
        };
        renderCardsList([quickResumeCard, ...cards]);
      })
      .catch(() => {});
  }
}

function isVideoWallpaperPath(p) {
  return /\.(mp4|webm|mkv|mov|m4v|ogv)(\?.*)?$/i.test(String(p || '').trim());
}

function formatWallpaperLabel(raw) {
  const s = String(raw || '').trim();
  if (!s) return 'Nenhuma mídia selecionada';
  try {
    if (s.startsWith('/api/')) {
      const u = new URL(s, 'http://127.0.0.1');
      const qp = u.searchParams.get('name') || u.searchParams.get('file') || '';
      if (qp) return decodeURIComponent(qp).split(/[\\/]/).pop();
      return decodeURIComponent(u.pathname.split('/').pop() || s);
    }
  } catch {}
  return s.split(/[\\/]/).pop() || s;
}

function resolveWallpaperUrl(raw) {
  const s = String(raw || '').trim();
  if (!s) return '';
  if (s.startsWith('/api/') || s.startsWith('http://') || s.startsWith('https://')) return s;
  return `/api/cover?file=${encodeURIComponent(s)}`;
}

function applyCustomWallpaperToBackdrop(cust, bgImg) {
  const vid = $('backdrop-video');
  const wp = cust && cust.bgMode === 'custom' ? (cust.customWallpaper || '') : '';
  if (!wp) {
    if (vid && vid.dataset.customWp === '1') {
      vid.classList.remove('visible');
      try { vid.pause(); } catch {}
      vid.removeAttribute('src');
      vid.dataset.customWp = '0';
      vid.dataset.customWpSrc = '';
      vid.load();
    }
    return false;
  }

  const url = resolveWallpaperUrl(wp);
  if (isVideoWallpaperPath(wp) && vid) {
    bgImg.classList.remove('visible');
    bgImg.style.backgroundImage = '';
    if (vid.dataset.customWpSrc !== url) {
      vid.dataset.customWp = '1';
      vid.dataset.customWpSrc = url;
      vid.src = url;
      vid.muted = true;
      vid.loop = true;
    }
    if (!externalGameRunning) {
      vid.play().then(() => vid.classList.add('visible')).catch(() => vid.classList.add('visible'));
    } else {
      try { vid.pause(); } catch {}
    }
  } else {
    if (vid && vid.dataset.customWp === '1') {
      vid.classList.remove('visible');
      try { vid.pause(); } catch {}
      vid.removeAttribute('src');
      vid.dataset.customWp = '0';
      vid.dataset.customWpSrc = '';
      vid.load();
    }
    bgImg.style.backgroundImage = `url('${url}')`;
    bgImg.classList.add('visible');
  }
  return true;
}

function setMediaAsWallpaper(pathOrUrl, label = '') {
  const target = String(pathOrUrl || '').trim();
  if (!target) return;
  saveCustomizationPatch({ customWallpaper: target, bgMode: 'custom' }).then(() => {
    renderHero();
    const kind = isVideoWallpaperPath(target) ? 'Vídeo (Live Wallpaper)' : 'Imagem';
    showToast(`🖼️ Papel de parede aplicado (${kind})${label ? ': ' + label : ''}!`);
  });
}

function renderHero() {
  const cust = { ...DEFAULT_CUSTOMIZATION, ...((state.config && state.config.customization) || {}) };
  const game = getActiveGame();
  const isWelcome = !game;

  $('welcome-hub').classList.toggle('hidden', !isWelcome);
  $('game-hero-wrap').classList.toggle('hidden', isWelcome);
  $('strip-ps2-tag').classList.toggle('hidden', isWelcome);

  const bgImg = $('backdrop-image');
  if (isWelcome) {
    setHubScrolled(false);
    const activeEl = $('game-strip').children[state.selectedSlot];
    const utilType = activeEl && activeEl.dataset ? activeEl.dataset.utility : null;
    const utilLabels = {
      inspector: 'Inspetor do Sistema PCS5',
      gallery: 'Galeria de Mídia',
      library: 'Biblioteca de Jogos',
    };
    $('strip-active-name').textContent = (utilType && utilLabels[utilType]) || 'Boas-vindas';
    $('backdrop-layer').style.background = 'radial-gradient(ellipse at 65% 24%, #1a2d4e 0%, #091224 52%, #03060d 100%)';
    if (!applyCustomWallpaperToBackdrop(cust, bgImg)) {
      bgImg.classList.remove('visible');
      bgImg.style.backgroundImage = '';
    }
  } else {
    const [c1, c2, c3] = game.gradient || ['#0d2238', '#1f4e5f', '#070d19'];
    $('backdrop-layer').style.background = `radial-gradient(ellipse at 72% 26%, ${c2} 0%, ${c1} 48%, ${c3} 100%)`;

    if (applyCustomWallpaperToBackdrop(cust, bgImg)) {
      // Custom image/GIF/video wallpaper active
    } else if (cust.bgMode === 'dynamic' && game.coverUrl) {
      bgImg.style.backgroundImage = `url('${game.coverUrl}')`;
      bgImg.classList.add('visible');
    } else {
      bgImg.classList.remove('visible');
      bgImg.style.backgroundImage = '';
    }

    $('strip-active-name').textContent = game.title;
    $('hero-title').textContent = game.title;
    $('hero-serial').textContent = game.serial || 'PS2-DISC';
    $('hero-region').textContent = game.region || 'NTSC-U';
    $('hero-format').textContent = game.format || 'ISO';
    $('hero-desc').textContent = game.description || '';
    $('hero-mode-note').textContent = game.showcase ? 'Demonstração • Adicione ISOs em Ajustes' : 'Imagem Local PCS5';

    const earned = game.trophies ? game.trophies.earned : 0;
    const total = game.trophies ? game.trophies.total : 0;
    const pct = total > 0 ? Math.round((earned / total) * 100) : 0;
    $('stat-pct').textContent = total > 0 ? `${pct}%` : '—';
    $('stat-trophies').textContent = total > 0 ? `${earned}/${total}` : '0/0';
    $('stat-playtime').textContent = formatPlayTime(game.playTimeMinutes);
    $('t-plat').textContent = pct === 100 ? '1' : '0';
    $('t-gold').textContent = String(Math.floor(earned * 0.12));
    $('t-silv').textContent = String(Math.floor(earned * 0.28));
    $('t-bron').textContent = String(Math.max(0, earned - Math.floor(earned * 0.4)));
    $('btn-favorite').style.color = game.favorite ? '#facc15' : '#ffffff';

    renderActivityCards(game);
  }

  scheduleGameHubPreview(isWelcome ? null : game);

  const activeTile = $('game-strip').children[state.selectedSlot];
  if (activeTile) {
    activeTile.scrollIntoView({ behavior: 'smooth', inline: 'center', block: 'nearest' });
  }
}

function selectSlot(slot) {
  const children = Array.from($('game-strip').children);
  const maxSlot = Math.max(0, children.length - 1);
  const clamped = Math.max(0, Math.min(maxSlot, slot));
  if (clamped === state.selectedSlot) return;
  state.selectedSlot = clamped;
  window.ps5Audio.playMove();
  children.forEach((el, i) => {
    el.classList.toggle('active', i === clamped);
  });
  renderHero();
}

function activateSelectedStripTile() {
  const activeEl = $('game-strip').children[state.selectedSlot];
  const utilType = activeEl && activeEl.dataset ? activeEl.dataset.utility : null;
  if (utilType === 'inspector') {
    openProjectInspector();
    setTimeout(() => ensureScopeFocus($('modal-project')), 60);
    return;
  }
  if (utilType === 'gallery') {
    openGallery();
    setTimeout(() => ensureScopeFocus($('modal-gallery')), 60);
    return;
  }
  if (utilType === 'library') {
    openLibrary();
    setTimeout(() => ensureScopeFocus($('modal-library')), 60);
    return;
  }
  launchSelectedGame('default');
}

function renderSystemStats(stats) {
  if (!stats) return;
  setElText('wh-disk-free', stats.diskFreeGB !== null && stats.diskFreeGB !== undefined ? `${stats.diskFreeGB} GB livres` : 'Disco local');
  setElText('wh-stat-games', String(stats.localGamesCount ?? 0));
  setElText('wh-stat-saves', String(stats.savestatesCount ?? 0));
  setElText('wh-stat-mcds', String(stats.memcardsCount ?? 0));
  setElText('wh-stat-caps', String(stats.capturesCount ?? 0));
}

function renderProjectStatus(status) {
  // Aggregate trophies for the Welcome Hub Troféus card
  let totalEarned = 0;
  for (const g of state.games) {
    if (g.trophies) totalEarned += g.trophies.earned || 0;
  }
  $('wh-trophy-total').textContent = `Total: ${totalEarned}`;
  $('wh-plat').textContent = String(state.games.filter((g) => g.trophies && g.trophies.total > 0 && g.trophies.earned === g.trophies.total).length);
  $('wh-gold').textContent = String(Math.floor(totalEarned * 0.12));
  $('wh-silv').textContent = String(Math.floor(totalEarned * 0.28));
  $('wh-bron').textContent = String(Math.max(0, totalEarned - Math.floor(totalEarned * 0.4)));

  if (!status) return;

  // BIOS Card on Welcome Hub
  const bios = status.bios || {};
  const badge = $('wh-bios-badge');
  if (bios.validCount > 0) {
    const primary = bios.files[0];
    badge.textContent = `Válida • ${primary.sizeMB} MB`;
    badge.style.background = 'rgba(34, 197, 94, 0.16)';
    badge.style.borderColor = 'rgba(34, 197, 94, 0.45)';
    badge.style.color = '#86efac';
    $('wh-bios-file').textContent = primary.name;
    $('wh-bios-meta').textContent = `${primary.version} • ${primary.region}${primary.date ? ' • ' + primary.date : ''} (${bios.dir})`;
  } else {
    badge.textContent = 'Ausente';
    badge.style.background = 'rgba(248, 113, 113, 0.16)';
    badge.style.borderColor = 'rgba(248, 113, 113, 0.45)';
    badge.style.color = '#fca5a5';
    $('wh-bios-file').textContent = 'Nenhuma BIOS encontrada';
    $('wh-bios-meta').textContent = bios.dir || 'Selecione a pasta da BIOS';
  }

  // Compatibility Card on Welcome Hub
  const pct = status.compatibilityPercent ?? 0;
  $('wh-compat-pct').textContent = `${pct}%`;
  $('wh-compat-fill').style.width = `${pct}%`;
  const listEl = $('wh-compat-list');
  listEl.innerHTML = '';
  const summaryModules = (status.modules || []).filter((m) => ['core', 'app-shell', 'bios', 'games'].includes(m.id));
  for (const mod of summaryModules) {
    const row = document.createElement('div');
    row.className = 'compat-row';
    row.innerHTML = `
      <span class="compat-row-left"><i class="status-dot ${mod.status}"></i> ${mod.name}</span>
      <span style="color:var(--ps5-muted);">${mod.score}/${mod.weight}%</span>
    `;
    listEl.appendChild(row);
  }
  $('wh-compat-note').textContent = status.emulator?.pcs5AppReady
    ? 'App Nativo PCS5.exe • PCS5.Core v1.0'
    : 'PCS5.Core v1.0 pronto para emulação';

  const modeEl = $('proj-app-mode');
  if (modeEl) {
    modeEl.textContent = 'Emulador PlayStation 2 criado do zero em C# (.NET 10) — CPU MIPS R5900 + DMAC + GIF + GS Software Rasterizer + Kernel HLE integrados diretamente no PCS5.exe.';
  }

  // Full Project Inspector Sheet (#modal-project)
  $('proj-header-pct').textContent = `${pct}% Pronto`;
  $('proj-compat-fill').style.width = `${pct}%`;

  const modList = $('proj-modules-list');
  modList.innerHTML = '';
  for (const mod of status.modules || []) {
    const row = document.createElement('div');
    row.className = 'compat-row';
    row.style.alignItems = 'flex-start';
    row.innerHTML = `
      <div class="compat-row-left" style="align-items:flex-start;">
        <i class="status-dot ${mod.status}" style="margin-top:5px;"></i>
        <div>
          <div style="font-weight:600; font-size:13.5px;">${mod.name}</div>
          <div style="font-size:12px; color:var(--ps5-muted); margin-top:2px;">${mod.detail}</div>
        </div>
      </div>
      <strong style="color:var(--ps5-cyan);">${mod.score}/${mod.weight}%</strong>
    `;
    modList.appendChild(row);
  }

  $('proj-bios-path').textContent = bios.dir || '';
  const biosFilesEl = $('proj-bios-files');
  biosFilesEl.innerHTML = '';
  if (bios.files && bios.files.length) {
    for (const f of bios.files) {
      const row = document.createElement('div');
      row.className = 'compat-row';
      row.innerHTML = `
        <span class="compat-row-left"><i class="status-dot ${f.validSize ? 'ok' : 'warn'}"></i> ${f.name}</span>
        <span style="color:var(--ps5-muted);">${f.version} • ${f.region} • ${f.sizeMB} MB</span>
      `;
      biosFilesEl.appendChild(row);
    }
  } else {
    biosFilesEl.innerHTML = `<div style="color:var(--ps5-muted); font-size:12.5px;">Nenhum arquivo .bin/.rom encontrado em ${bios.dir}</div>`;
  }

  const diffEl = $('proj-native-diff');
  diffEl.innerHTML = '';
  if (status.nativeChanges && status.nativeChanges.length) {
    for (const d of status.nativeChanges) {
      const row = document.createElement('div');
      row.className = 'compat-row';
      row.innerHTML = `
        <span class="compat-row-left"><i class="status-dot ok"></i> ${d.file}</span>
        <span style="color:#86efac;">+${d.added} / -${d.removed}</span>
      `;
      diffEl.appendChild(row);
    }
  } else {
    diffEl.innerHTML = `<div style="color:var(--ps5-muted); font-size:12.5px;">Sem alterações pendentes detectadas no git diff.</div>`;
  }
}

function setHubScrolled(scrolled) {
  if (state.hubScrolled === scrolled) return;
  state.hubScrolled = scrolled;
  if (!scrolled && state.homeFocusZone === 'hub') {
    state.homeFocusZone = 'strip';
    clearGamepadFocus();
  }
  $('home-track').classList.toggle('hub-scrolled', scrolled);
  $('hub-cue-text').textContent = scrolled
    ? 'Voltar para a Barra de Jogos (↑)'
    : 'Rolar para Cartões de Atividade do Jogo';
  window.ps5Audio.playMove();
}

function switchTab(tab) {
  state.activeTab = tab;
  setHubScrolled(false);
  clearGamepadFocus();
  state.homeFocusZone = tab === 'media' ? 'media' : 'strip';
  window.ps5Audio.playMove();
  $('tab-games').classList.toggle('active', tab === 'games');
  $('tab-media').classList.toggle('active', tab === 'media');
  $('view-games').classList.toggle('hidden', tab !== 'games');
  $('view-media').classList.toggle('hidden', tab !== 'media');
  if (tab === 'media' && state.connectedPads.length > 0) {
    setTimeout(() => ensureScopeFocus($('view-media')), 40);
  }
}

async function launchSelectedGame(mode = 'default', loadSlot = null) {
  const game = getActiveGame();
  if (!game) {
    openProjectInspector();
    return;
  }
  window.ps5Audio.playConfirm();
  stopGameHubPreview();

  if (game.showcase && !game.playable) {
    showToast(`"${game.title}" está em Modo Demonstração. Adicione sua pasta de ISOs em Configurações.`);
    return;
  }

  try {
    const res = await api('/api/launch', {
      method: 'POST',
      body: JSON.stringify({
        gamePath: game.path,
        mode: game.isBuiltinDemo ? 'demo' : (game.platform === 'ps3' ? 'ps3' : mode),
        platform: game.platform || 'ps2',
        title: game.title,
        serial: game.serial,
        coverUrl: game.coverUrl,
        ...(loadSlot !== null ? { loadSlot } : {}),
      }),
    });
    if (res && res.externalRenderer) {
      externalGameRunning = true;
      externalGameFocused = true;
      window.ps5Audio.stopAmbient();
      refreshActiveGameCard();
      const extra = loadSlot !== null ? ` (Slot ${loadSlot + 1})` : '';
      showToast(`Iniciando ${game.title}${extra}... (ESC, F9 ou Select+Start abre o Centro de Controle PS5)`, 5000);
    } else {
      startEmuViewport(game.title);
      const extra = loadSlot !== null ? ` (Slot ${loadSlot + 1})` : '';
      showToast(`Emulando ${game.title}${extra} — Tab/F9 abre o Centro de Controle PS5`, 4200);
    }
  } catch (err) {
    showToast(err.message, 4600);
    openSettings('gamelist');
  }
}

async function launchBIOS() {
  window.ps5Audio.playConfirm();
  try {
    const res = await api('/api/launch', { method: 'POST', body: JSON.stringify({ mode: 'bios' }) });
    if (res && res.externalRenderer) {
      externalGameRunning = true;
      externalGameFocused = true;
      window.ps5Audio.stopAmbient();
      refreshActiveGameCard();
      showToast('Iniciando BIOS PS2... (ESC, F9 ou Select+Start abre o Centro de Controle PS5)', 4500);
    } else {
      startEmuViewport('BIOS PlayStation 2');
      showToast('Iniciando BIOS do PlayStation 2 no PCS5.Core...');
    }
  } catch (err) {
    showToast(err.message, 4600);
    openSettings('bios');
  }
}

async function toggleFavorite() {
  const game = getActiveGame();
  if (!game) return;
  const res = await api('/api/favorite', { method: 'POST', body: JSON.stringify({ key: game.path || game.id }) });
  game.favorite = res.favorite;
  window.ps5Audio.playConfirm();
  showToast(game.favorite ? `${game.title} fixado nos Favoritos` : `${game.title} removido dos Favoritos`);
  renderCarousel();
  renderHero();
}

async function refreshActiveGameCard() {
  try {
    const res = await api('/api/game/active');
    const card = $('cc-ingame-card');
    if (!card) return;
    if (!res.running || !res.game) {
      card.classList.add('hidden');
      return;
    }
    card.classList.remove('hidden');
    const isPs3 = res.platform === 'ps3';
    $('cc-ingame-title').textContent = res.game.title || (isPs3 ? 'Jogo PS3' : 'Jogo PS2');
    $('cc-ingame-serial').textContent = res.game.serial || (isPs3 ? 'PS3' : 'PS2');
    const badge = $('cc-pine-badge');
    badge.textContent = res.pineConnected ? (isPs3 ? 'PS3 Ativo' : 'PS2 Ativo') : 'Aguardando...';
    badge.style.color = res.pineConnected ? '#86efac' : '#fde047';

    // Smart Console Control Center: hide PS2-only speed/rewind controls while playing PS3
    $('cc-btn-rewind')?.classList.toggle('hidden', isPs3);
    $('cc-btn-slowmo')?.classList.toggle('hidden', isPs3);
    $('cc-btn-turbo')?.classList.toggle('hidden', isPs3);

    if (res.game.serial && res.game.serial !== 'PS2-DISC') {
      api(`/api/game/savestates?serial=${encodeURIComponent(res.game.serial)}`)
        .then((st) => {
          const bySlot = new Map((st.slots || []).map((s) => [s.slot, s]));
          document.querySelectorAll('[data-save-slot], [data-load-slot]').forEach((btn) => {
            const slotNum = Number(btn.dataset.saveSlot ?? btn.dataset.loadSlot);
            const info = bySlot.get(slotNum);
            btn.classList.toggle('slot-occupied', Boolean(info));
            if (info && info.thumbUrl) {
              btn.classList.add('has-thumb');
              btn.style.backgroundImage = `url('${info.thumbUrl}&t=${Date.now()}')`;
            } else {
              btn.classList.remove('has-thumb');
              btn.style.backgroundImage = '';
            }
          });
        })
        .catch(() => {});
    }
  } catch {}
}

function setControlCenter(open) {
  state.controlCenterOpen = open;
  $('control-center').classList.toggle('open', open);
  $('overlay-backdrop').classList.toggle('open', open || state.settingsOpen || state.libraryOpen || state.projectOpen);
  if (open) {
    externalGameFocused = false;
    window.ps5Audio.playControlCenter();
    refreshActiveGameCard();
  } else {
    window.ps5Audio.playBack();
    if (window.__pcs5SetLiveGameBg) window.__pcs5SetLiveGameBg(null);
    if (externalGameRunning && !emuActive && window.chrome && window.chrome.webview) {
      externalGameFocused = true;
      window.chrome.webview.postMessage('resume-game');
    }
  }
}

let lastCcToggleAt = 0;
function toggleControlCenterSafe(forceState = null) {
  const now = performance.now();
  if (now - lastCcToggleAt < 350) return;
  lastCcToggleAt = now;
  const nextOpen = forceState === null ? !state.controlCenterOpen : Boolean(forceState);
  clearGamepadFocus();
  setControlCenter(nextOpen);
  if (nextOpen) {
    setTimeout(() => {
      const resumeBtn = $('cc-btn-resume');
      if (externalGameRunning && resumeBtn && isElementVisibleForGamepad(resumeBtn)) {
        setGamepadFocus(resumeBtn);
      } else {
        ensureScopeFocus($('control-center'));
      }
    }, 60);
  }
}

function openSettings(section = 'interface') {
  closeAllModals(true);
  state.settingsOpen = true;
  $('modal-settings').classList.add('open');
  $('overlay-backdrop').classList.add('open');
  selectSettingsSection(section);
  if (window.ps5Settings && window.ps5Settings.onOpenSettings) {
    window.ps5Settings.onOpenSettings(section);
  }
  window.ps5Audio.playConfirm();
}

function openProjectInspector() {
  state.projectOpen = true;
  state.controlCenterOpen = false;
  state.settingsOpen = false;
  state.libraryOpen = false;
  state.wizardOpen = false;
  $('control-center').classList.remove('open');
  $('modal-settings').classList.remove('open');
  $('modal-library').classList.remove('open');
  if ($('modal-wizard')) $('modal-wizard').classList.remove('open');
  $('modal-project').classList.add('open');
  $('overlay-backdrop').classList.add('open');
  api('/api/project-status').then((st) => {
    state.projectStatus = st;
    renderProjectStatus(st);
  }).catch(() => {});
  window.ps5Audio.playConfirm();
}

function closeAllModals(silent = false) {
  const anyOpen = state.controlCenterOpen || state.settingsOpen || state.libraryOpen || state.projectOpen || state.wizardOpen || state.galleryOpen || state.switcherOpen || state.gameOptionsOpen || state.hwMonOpen || state.profileOpen || state.trophiesOpen || state.storeOpen || state.netplayOpen || state.guideOpen || state.userSwitcherOpen || state.systemUpdateOpen;
  state.controlCenterOpen = false;
  state.settingsOpen = false;
  state.libraryOpen = false;
  state.projectOpen = false;
  state.wizardOpen = false;
  state.galleryOpen = false;
  state.switcherOpen = false;
  state.gameOptionsOpen = false;
  state.hwMonOpen = false;
  state.profileOpen = false;
  state.trophiesOpen = false;
  state.storeOpen = false;
  state.netplayOpen = false;
  state.guideOpen = false;
  state.userSwitcherOpen = false;
  state.systemUpdateOpen = false;
  if (typeof stopUpdateCountdown === 'function') stopUpdateCountdown();
  if (typeof stopProfileEffectCanvas === 'function') stopProfileEffectCanvas();
  if (!silent && window.__pcs5SetLiveGameBg) window.__pcs5SetLiveGameBg(null);
  $('control-center').classList.remove('open');
  $('modal-settings').classList.remove('open');
  $('modal-library').classList.remove('open');
  $('modal-project').classList.remove('open');
  if ($('modal-wizard')) $('modal-wizard').classList.remove('open');
  if ($('modal-gallery')) $('modal-gallery').classList.remove('open');
  if ($('modal-switcher')) $('modal-switcher').classList.remove('open');
  if ($('modal-game-options')) $('modal-game-options').classList.remove('open');
  if ($('modal-hw-monitor')) $('modal-hw-monitor').classList.remove('open');
  if ($('modal-profile')) $('modal-profile').classList.remove('open');
  if ($('modal-trophies')) $('modal-trophies').classList.remove('open');
  if ($('modal-store')) $('modal-store').classList.remove('open');
  if ($('modal-netplay')) $('modal-netplay').classList.remove('open');
  if ($('modal-guide')) $('modal-guide').classList.remove('open');
  if ($('modal-system-update')) $('modal-system-update').classList.remove('open');
  if ($('user-switcher-overlay')) $('user-switcher-overlay').classList.add('hidden');
  if ($('gallery-lightbox')) $('gallery-lightbox').classList.add('hidden');
  $('overlay-backdrop').classList.remove('open');
  if (anyOpen && !silent) window.ps5Audio.playBack();
}

function selectSettingsSection(sec) {
  state.activeSettingsSection = sec;
  document.querySelectorAll('#settings-nav button').forEach((b) => b.classList.toggle('active', b.dataset.sec === sec));
  document.querySelectorAll('#settings-panels .settings-panel').forEach((p) => p.classList.toggle('hidden', p.dataset.panel !== sec));
  if (window.ps5Settings && window.ps5Settings.onSelectSection) {
    window.ps5Settings.onSelectSection(sec);
  }
}

function openLibrary() {
  state.libraryOpen = true;
  state.controlCenterOpen = false;
  state.settingsOpen = false;
  state.projectOpen = false;
  state.wizardOpen = false;
  $('control-center').classList.remove('open');
  $('modal-settings').classList.remove('open');
  $('modal-project').classList.remove('open');
  if ($('modal-wizard')) $('modal-wizard').classList.remove('open');
  $('modal-library').classList.add('open');
  $('overlay-backdrop').classList.add('open');
  renderLibraryGrid();
  $('library-search').focus();
  window.ps5Audio.playConfirm();
}

function renderLibraryGrid(filter = ($('library-search') ? $('library-search').value : '')) {
  const grid = $('library-grid');
  const q = String(filter || '').trim().toLowerCase();
  const platformFilter = $('lib-filter-platform') ? $('lib-filter-platform').value : 'ALL';
  const typeFilter = $('lib-filter-type') ? $('lib-filter-type').value : 'ALL';
  const regionFilter = $('lib-filter-region') ? $('lib-filter-region').value : 'ALL';

  const list = state.games.filter((g) => {
    const plat = (g.platform || 'ps2').toUpperCase();
    const matchPlat = platformFilter === 'ALL' || plat === platformFilter;
    const matchText = !q || g.title.toLowerCase().includes(q) || (g.serial || '').toLowerCase().includes(q);
    const matchType = typeFilter === 'ALL' || (g.format || '').toUpperCase() === typeFilter;
    const matchRegion = regionFilter === 'ALL' || (g.region || '').toUpperCase() === regionFilter;
    return matchPlat && matchText && matchType && matchRegion;
  });

  grid.className = state.libraryListView ? 'library-list-view' : 'library-grid';
  grid.innerHTML = '';

  if (list.length === 0) {
    grid.innerHTML = `<div style="color:var(--ps5-muted); padding:20px;">Nenhum jogo encontrado com os filtros selecionados.</div>`;
    return;
  }

  list.forEach((game) => {
    const el = document.createElement('div');
    const isPs3 = game.platform === 'ps3';
    if (state.libraryListView) {
      el.className = 'library-list-row';
      el.innerHTML = `
        <div class="library-list-thumb" style="${tileBackgroundStyle(game)}"></div>
        <div>
          <strong style="font-size:14.5px; display:block;">${game.favorite ? '★ ' : ''}${isPs3 ? '[PS3] ' : ''}${escapeHtml(game.title)}</strong>
          <small style="color:var(--ps5-muted); font-size:12px;">${isPs3 ? 'PlayStation 3' : (game.genre || 'PlayStation 2')}</small>
        </div>
        <span style="font-size:12.5px; color:var(--ps5-cyan);">${escapeHtml(game.serial)}</span>
        <span style="font-size:12.5px;">${escapeHtml(game.region || 'PS3')}</span>
        <span style="font-size:12.5px;">${isPs3 ? 'PS3' : escapeHtml(game.format || 'ISO')}</span>
        <span style="font-size:12px; color:var(--ps5-muted); text-align:right;">${formatPlayTime(game.playTimeMinutes || game.playMinutes || 0)}</span>
      `;
    } else {
      el.className = 'lib-card';
      el.innerHTML = `
        <div class="lib-cover" style="${tileBackgroundStyle(game)}">
          ${isPs3 ? '<span class="tile-platform-badge ps3">PS3</span>' : ''}
          ${game.favorite ? '<span class="tile-fav-dot">★</span>' : ''}
        </div>
        <div class="lib-meta">
          <h4>${escapeHtml(game.title)}</h4>
          <span>${escapeHtml(game.serial)} • ${escapeHtml(game.region || 'PS3')} • ${isPs3 ? 'PS3' : escapeHtml(game.format || 'ISO')}</span>
        </div>
      `;
    }
    el.addEventListener('click', () => {
      const idx = state.games.findIndex((x) => x.id === game.id);
      if (idx >= 0) state.selectedSlot = idx + 1;
      closeAllModals();
      renderCarousel();
      renderHero();
      launchSelectedGame('default');
    });
    grid.appendChild(el);
  });
}

let bootRafId = 0;
let bootDismissed = false;

function startBootIntro() {
  const splash = $('boot-splash');
  if (!splash || splash.classList.contains('hidden')) return;

  try { window.ps5Audio.playConsolePowerOn(); } catch {}

  // Clean 2-stage crossfade (both stages are position:absolute; inset:0 -> zero jump!)
  setTimeout(() => {
    if (bootDismissed) return;
    splash.classList.remove('boot-phase-intro');
    splash.classList.add('boot-phase-ready');
  }, 1650);

  // PS5-inspired Sapphire Blue & Warm Gold Dust Canvas (60 FPS)
  const canvas = $('boot-canvas');
  if (!canvas || !canvas.getContext) return;
  const ctx = canvas.getContext('2d');
  let w = 0;
  let h = 0;
  const resize = () => {
    const dpr = Math.min(window.devicePixelRatio || 1, 1.5);
    w = window.innerWidth;
    h = window.innerHeight;
    canvas.width = Math.floor(w * dpr);
    canvas.height = Math.floor(h * dpr);
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  };
  resize();
  window.addEventListener('resize', resize, { passive: true });

  const motes = Array.from({ length: 120 }, (_, i) => {
    const isBokeh = i < 18;
    const isGold = i % 3 === 0;
    return {
      x: Math.random() * w,
      y: Math.random() * h,
      vx: (Math.random() - 0.45) * (isBokeh ? 0.22 : 0.42),
      vy: -(isBokeh ? 0.14 + Math.random() * 0.22 : 0.24 + Math.random() * 0.58),
      r: isBokeh ? 7 + Math.random() * 14 : 0.8 + Math.random() * 2.0,
      alpha: isBokeh ? 0.045 + Math.random() * 0.075 : 0.22 + Math.random() * 0.6,
      phase: Math.random() * Math.PI * 2,
      bokeh: isBokeh,
      rgb: isGold ? '245, 200, 102' : '115, 200, 255',
    };
  });

  const t0 = performance.now();
  const renderBootFrame = (now) => {
    if (bootDismissed || splash.classList.contains('hidden')) {
      window.removeEventListener('resize', resize);
      bootRafId = 0;
      return;
    }
    const t = (now - t0) * 0.001;
    ctx.clearRect(0, 0, w, h);

    // Subtle flowing silk light ribbons
    ctx.save();
    for (let layer = 0; layer < 2; layer++) {
      ctx.beginPath();
      const baseY = h * (0.56 - layer * 0.05);
      for (let x = 0; x <= w; x += 28) {
        const y = baseY
          + Math.sin(x * 0.003 + t * (0.6 + layer * 0.2) + layer * 1.2) * (38 - layer * 8)
          + Math.cos(x * 0.0018 - t * 0.4) * 20;
        if (x === 0) ctx.moveTo(x, y);
        else ctx.lineTo(x, y);
      }
      ctx.strokeStyle = layer === 0 ? 'rgba(88, 196, 255, 0.16)' : 'rgba(245, 198, 108, 0.13)';
      ctx.lineWidth = layer === 0 ? 2.4 : 1.6;
      ctx.stroke();
    }
    ctx.restore();

    for (const m of motes) {
      m.x += m.vx + Math.sin(t * 0.65 + m.phase) * (m.bokeh ? 0.14 : 0.24);
      m.y += m.vy;
      if (m.y < -24) { m.y = h + 24; m.x = Math.random() * w; }
      if (m.x < -24) m.x = w + 24;
      if (m.x > w + 24) m.x = -24;

      const twinkle = m.bokeh ? 0.8 + 0.2 * Math.sin(t * 1.1 + m.phase) : 0.48 + 0.52 * Math.sin(t * 2.2 + m.phase);
      const a = m.alpha * twinkle;
      if (m.bokeh) {
        const g = ctx.createRadialGradient(m.x, m.y, 0, m.x, m.y, m.r);
        g.addColorStop(0, `rgba(${m.rgb}, ${(a * 1.2).toFixed(3)})`);
        g.addColorStop(1, `rgba(${m.rgb}, 0)`);
        ctx.fillStyle = g;
        ctx.beginPath();
        ctx.arc(m.x, m.y, m.r, 0, Math.PI * 2);
        ctx.fill();
      } else {
        ctx.beginPath();
        ctx.arc(m.x, m.y, m.r, 0, Math.PI * 2);
        ctx.fillStyle = `rgba(${m.rgb}, ${a.toFixed(3)})`;
        ctx.shadowBlur = m.r * 4;
        ctx.shadowColor = `rgba(${m.rgb}, ${(a * 0.85).toFixed(3)})`;
        ctx.fill();
      }
    }
    ctx.shadowBlur = 0;
    bootRafId = requestAnimationFrame(renderBootFrame);
  };
  bootRafId = requestAnimationFrame(renderBootFrame);
}

function dismissBoot() {
  const splash = $('boot-splash');
  if (!splash || bootDismissed || splash.classList.contains('hidden')) return;
  bootDismissed = true;
  if (bootRafId) {
    cancelAnimationFrame(bootRafId);
    bootRafId = 0;
  }
  window.ps5Audio.playBoot();
  splash.classList.add('boot-exiting');
  setTimeout(() => {
    if (typeof maybeShowBootUserSelect === 'function') maybeShowBootUserSelect();
  }, 420);
  setTimeout(() => {
    splash.classList.add('hidden');
    splash.classList.remove('boot-exiting');
    if (typeof maybeShowBootUserSelect === 'function') maybeShowBootUserSelect();
  }, 880);
}

startBootIntro();
$('boot-splash').addEventListener('click', dismissBoot);
$('tab-games').addEventListener('click', () => switchTab('games'));
$('tab-media').addEventListener('click', () => switchTab('media'));
$('btn-play').addEventListener('click', () => launchSelectedGame('default'));
$('btn-favorite').addEventListener('click', toggleFavorite);
$('btn-options').addEventListener('click', () => setControlCenter(!state.controlCenterOpen));
$('btn-toggle-hub').addEventListener('click', () => setHubScrolled(!state.hubScrolled));
$('btn-settings').addEventListener('click', () => openSettings('interface'));
$('btn-personalize').addEventListener('click', () => openSettings('personalize'));
$('btn-project').addEventListener('click', openProjectInspector);
$('btn-open-inspector').addEventListener('click', openProjectInspector);
$('welcome-project-card').addEventListener('click', openProjectInspector);
$('welcome-bios-card').addEventListener('click', openProjectInspector);
$('welcome-controller-card').addEventListener('click', () => openSettings('controllers'));
$('welcome-trophy-card').addEventListener('click', () => openTrophiesModal());
$('btn-search').addEventListener('click', openLibrary);
$('avatar-btn').addEventListener('click', () => openProfileModal());
onEl('btn-gallery', 'click', () => openGallery());
onEl('welcome-storage-card', 'click', () => openGallery());
onEl('wh-import-bios-btn', 'click', (e) => {
  e.stopPropagation();
  importBiosFile();
});
onEl('btn-game-options', 'click', () => {
  const g = getActiveGame();
  if (g) openGameOptions(g);
});

onEl('media-boot-bios', 'click', launchBIOS);
onEl('media-open-library', 'click', openLibrary);
onEl('media-add-folder', 'click', pickIsoFolder);
onEl('media-select-exe', 'click', () => openSettings('graphics'));

$('overlay-backdrop').addEventListener('click', closeAllModals);
$('close-settings').addEventListener('click', closeAllModals);
$('close-library').addEventListener('click', closeAllModals);
$('close-project').addEventListener('click', closeAllModals);
$('proj-refresh').addEventListener('click', async () => {
  const st = await api('/api/project-status');
  state.projectStatus = st;
  renderProjectStatus(st);
  showToast('Diagnóstico do projeto atualizado');
});
onEl('proj-run-demo', 'click', async () => {
  closeAllModals(true);
  await api('/api/launch', { method: 'POST', body: JSON.stringify({ mode: 'demo' }) });
  startEmuViewport('PCS5 Tech Demo (MIPS R5900)');
  showToast('Tech Demo MIPS R5900 iniciada no PCS5.Core!');
});
onEl('proj-pick-isos', 'click', pickIsoFolder);
onEl('proj-pick-bios', 'click', pickBiosFolder);
onEl('proj-boot-bios', 'click', launchBIOS);
onEl('close-hw-monitor', 'click', closeAllModals);
onEl('dock-switcher', 'click', () => openSwitcher());
onEl('dock-gallery', 'click', () => openGallery());
onEl('dock-home', 'click', () => { closeAllModals(); switchTab('games'); });
onEl('dock-library', 'click', openLibrary);
onEl('dock-bios', 'click', launchBIOS);
onEl('dock-personalize', 'click', () => openSettings('personalize'));
onEl('dock-settings', 'click', () => openSettings('graphics'));
onEl('dock-close-cc', 'click', () => setControlCenter(false));
$('cc-btn-resume').addEventListener('click', () => {
  setControlCenter(false);
});
onEl('cc-btn-pause', 'click', async () => {
  const st = await api('/api/emu/status').catch(() => ({ paused: false }));
  if (st.paused) {
    setControlCenter(false);
    setElText('cc-btn-pause', '⏸ Pausar');
    showToast('Emulação retomada');
  } else {
    await api('/api/emu/pause', { method: 'POST' });
    setElText('cc-btn-pause', '▶ Continuar');
    showToast('Emulação pausada');
  }
});
onEl('cc-btn-reset', 'click', async () => {
  setControlCenter(false);
  setTimeout(() => {
    api('/api/emu/reset', { method: 'POST' }).catch(() => {});
  }, 120);
  showToast('Console reiniciado');
});
onEl('cc-btn-turbo', 'click', async () => {
  try {
    const r = await api('/api/emu/turbo', { method: 'POST', body: '{}' });
    window.ps5Audio.playConfirm();
    const btn = $('cc-btn-turbo');
    if (btn) btn.textContent = r.turbo ? '⚡ Turbo: ON (F6)' : '⚡ Turbo (F6)';
    showToast(r.turbo ? 'Modo Turbo (Fast-Forward) ATIVADO' : 'Velocidade normal (60 FPS) restaurada');
  } catch (err) {
    showToast(err.message);
  }
});
onEl('cc-btn-fullscreen', 'click', () => {
  window.ps5Audio.playConfirm();
  if (window.chrome && window.chrome.webview) {
    window.chrome.webview.postMessage('toggle-fullscreen');
  } else {
    showToast('Use F11 no aplicativo PCS5.exe para alternar Janela / Tela Cheia');
  }
});
onEl('cc-btn-shot', 'click', () => captureEmulatorScreenshot());
onEl('cc-btn-hwmon', 'click', () => openHwMonitor());
$('cc-btn-stop-game').addEventListener('click', async () => {
  window.ps5Audio.playBack();
  await api('/api/emu/stop', { method: 'POST' });
  stopEmuViewport();
  setControlCenter(false);
  await loadAll();
  showToast('Jogo encerrado — de volta ao Console PS5');
});
document.querySelectorAll('[data-save-slot]').forEach((btn) => {
  btn.addEventListener('click', async () => {
    const slot = Number(btn.dataset.saveSlot);
    try {
      await api('/api/game/savestate', { method: 'POST', body: JSON.stringify({ slot }) });
      window.ps5Audio.playConfirm();
      showToast(`Estado salvo no Slot ${slot + 1}`);
      refreshActiveGameCard();
    } catch (err) {
      showToast(err.message);
    }
  });
});
document.querySelectorAll('[data-load-slot]').forEach((btn) => {
  btn.addEventListener('click', async () => {
    const slot = Number(btn.dataset.loadSlot);
    try {
      await api('/api/game/loadstate', { method: 'POST', body: JSON.stringify({ slot }) });
      window.ps5Audio.playConfirm();
      showToast(`Slot ${slot + 1} carregado!`);
      setControlCenter(false);
      if (window.chrome && window.chrome.webview) {
        window.chrome.webview.postMessage('resume-game');
      }
    } catch (err) {
      showToast(err.message);
    }
  });
});

window.__pcs5SetLiveGameBg = (dataUrl) => {
  const bg = $('cc-live-game-bg');
  const shell = $('os-shell');
  if (!bg) return;
  if (dataUrl) {
    bg.style.backgroundImage = `url('${dataUrl}')`;
    bg.classList.add('active');
    if (shell) shell.style.visibility = 'hidden';
  } else {
    bg.classList.remove('active');
    bg.style.backgroundImage = '';
    if (shell) shell.style.visibility = '';
  }
};

if (window.chrome && window.chrome.webview) {
  window.chrome.webview.addEventListener('message', (event) => {
    if (event.data === 'open-ingame-cc') {
      lastCcToggleAt = performance.now();
      externalGameRunning = true;
      externalGameFocused = false;
      closeAllModals(true);
      setControlCenter(true);
      setTimeout(() => {
        const resumeBtn = $('cc-btn-resume');
        if (resumeBtn && isElementVisibleForGamepad(resumeBtn)) setGamepadFocus(resumeBtn);
        else ensureScopeFocus($('control-center'));
      }, 60);
    } else if (event.data === 'close-ingame-cc') {
      lastCcToggleAt = performance.now();
      clearGamepadFocus();
      window.__pcs5SetLiveGameBg(null);
      state.controlCenterOpen = false;
      $('control-center')?.classList.remove('open');
      $('overlay-backdrop')?.classList.remove('open');
      externalGameFocused = true;
    } else if (event.data === 'toggle-cc') {
      externalGameFocused = false;
      toggleControlCenterSafe();
    } else if (event.data === 'game-exited') {
      externalGameRunning = false;
      externalGameFocused = false;
      window.__pcs5SetLiveGameBg(null);
      setControlCenter(false);
      loadAll().catch(() => {});
      showToast('Jogo encerrado — de volta ao Console PS5');
      if (typeof onReturnedFromGameCheckPendingUpdate === 'function') {
        setTimeout(() => onReturnedFromGameCheckPendingUpdate(), 1200);
      }
    }
  });
}
$('dock-power').addEventListener('click', () => {
  window.ps5Audio.playBack();
  if (window.chrome && window.chrome.webview) {
    window.chrome.webview.postMessage('exit-app');
  } else {
    setControlCenter(false);
    showToast('Feche a janela ou abra PCS5-App\\PCS5.exe para desligar direto');
  }
});
$('dock-music').addEventListener('click', () => {
  const on = window.ps5Audio.toggleAmbient();
  syncConfigUI();
  showToast(on ? 'Música ambiente PS5 ativada' : 'Música ambiente PS5 silenciada');
});
$('cc-toggle-ambient').addEventListener('click', () => {
  const on = window.ps5Audio.toggleAmbient();
  syncConfigUI();
  showToast(on ? 'Música ambiente PS5 ativada' : 'Música ambiente PS5 silenciada');
});
$('cc-toggle-sfx').addEventListener('click', async () => {
  await saveConfigPatch({ uiAudio: !state.config.uiAudio });
  showToast(state.config.uiAudio ? 'Efeitos sonoros PS5 ativados' : 'Efeitos sonoros silenciados');
});

document.querySelectorAll('#cc-upscale-group button').forEach((btn) => {
  btn.addEventListener('click', async () => {
    const scale = Number(btn.dataset.scale);
    await api('/api/emu/live-visual', { method: 'POST', body: JSON.stringify({ upscale: scale }) }).catch(() => {});
    await saveConfigPatch({ upscale: scale });
    window.ps5Audio.playConfirm();
    renderHero();
    showToast(`Resolução interna aplicada ao vivo: ${upscaleLabel(scale)}`);
  });
});

document.querySelectorAll('#settings-nav button').forEach((btn) => {
  btn.addEventListener('click', () => {
    window.ps5Audio.playMove();
    selectSettingsSection(btn.dataset.sec);
  });
});

async function pickIsoFolder() {
  showToast('Abrindo seletor de pasta...');
  const res = await api('/api/browse', { method: 'POST', body: JSON.stringify({ mode: 'folder' }) });
  if (res.path) {
    const dirs = Array.from(new Set([...(state.config.isoDirs || []), res.path]));
    await saveConfigPatch({ isoDirs: dirs });
    await loadAll();
    showToast(`Pasta adicionada: ${res.path}`);
  }
}

async function pickBiosFolder() {
  showToast('Abrindo seletor de pasta da BIOS...');
  const res = await api('/api/browse', { method: 'POST', body: JSON.stringify({ mode: 'folder' }) });
  if (res.path) {
    await saveConfigPatch({ biosDir: res.path });
    await loadAll();
    showToast(`Pasta da BIOS atualizada: ${res.path}`);
  }
}

onEl('pick-bios-dir', 'click', pickBiosFolder);
onEl('add-iso-dir', 'click', pickIsoFolder);
onEl('clear-iso-dirs', 'click', async () => {
  await saveConfigPatch({ isoDirs: [] });
  await loadAll();
  showToast('Pastas removidas');
});

onEl('cfg-renderer', 'change', (e) => saveConfigPatch({ renderer: e.target.value }).then(renderHero));
onEl('cfg-upscale', 'change', (e) => saveConfigPatch({ upscale: Number(e.target.value) }).then(renderHero));
onEl('cfg-widescreen', 'change', (e) => saveConfigPatch({ widescreen: e.target.checked }));
onEl('cfg-rewind-enabled', 'change', (e) => {
  saveConfigPatch({ rewindEnabled: e.target.checked });
  showToast(e.target.checked ? '⏪ Rewind automático ativado (salva a cada 6s nos slots 7–9)' : 'Rewind automático desativado — salvamento 100% manual');
});
onEl('cfg-anisotropy', 'change', (e) => saveConfigPatch({ anisotropy: Number(e.target.value) }));
onEl('cfg-vsync', 'change', (e) => saveConfigPatch({ vsync: e.target.checked }));
onEl('cfg-nointerlace', 'change', (e) => saveConfigPatch({ noInterlacing: e.target.checked }));
onEl('cfg-showfps', 'change', (e) => saveConfigPatch({ showFps: e.target.checked }));
onEl('cfg-showres', 'change', (e) => saveConfigPatch({ showResolution: e.target.checked }));
onEl('cfg-fullscreen', 'change', (e) => {
  const fs = e.target.checked;
  saveConfigPatch({ fullscreen: fs });
  if (window.chrome && window.chrome.webview) {
    window.chrome.webview.postMessage(fs ? 'set-fullscreen-true' : 'set-fullscreen-false');
  }
});
onEl('cfg-username', 'change', (e) => saveConfigPatch({ username: e.target.value || 'AN0N' }));
onEl('cfg-language', 'change', (e) => {
  const lang = e.target.value || 'pt-BR';
  window.pcs5I18n?.apply(lang);
  saveConfigPatch({ language: lang });
  const label = window.pcs5I18n?.LANGS?.[lang] || lang;
  showToast(`🌐 ${label}`);
});
onEl('cfg-discord-client-id', 'change', (e) => {
  const id = (e.target.value || '').trim();
  saveConfigPatch({ discordClientId: id });
  showToast(id ? '💬 Discord App ID salvo! Conectando ao Discord...' : 'Discord App ID limpo.');
});
onEl('cfg-obs-mode', 'change', (e) => {
  const enabled = Boolean(e.target.checked);
  saveConfigPatch({ obsGameCaptureMode: enabled });
  showToast(enabled ? '🎥 Modo OBS Captura de Jogo Vulkan ativado (reabra o jogo)' : 'Modo Integrado padrão ativado (use OBS Captura de Janela WGC)');
});
onEl('cfg-minimize-tray', 'change', (e) => {
  const enabled = Boolean(e.target.checked);
  saveConfigPatch({ minimizeToTrayOnClose: enabled });
  showToast(enabled ? '📥 Fechar (X) agora minimiza o PCS5 para a bandeja do Windows' : 'Fechar (X) encerra o PCS5 normalmente');
});
onEl('cfg-auto-update-check', 'change', (e) => saveConfigPatch({ autoUpdateCheck: Boolean(e.target.checked) }));
onEl('cfg-auto-update-download', 'change', (e) => saveConfigPatch({ autoUpdateDownload: Boolean(e.target.checked) }));
onEl('cfg-auto-update-install', 'change', (e) => saveConfigPatch({ autoUpdateInstall: Boolean(e.target.checked) }));
onEl('cfg-emu-vol', 'input', (e) => saveConfigPatch({ emuVolume: Number(e.target.value) }));
onEl('cfg-fastboot', 'change', (e) => saveConfigPatch({ fastBoot: e.target.checked }));
onEl('cfg-cheats', 'change', (e) => saveConfigPatch({ cheats: e.target.checked }));
onEl('cfg-uiaudio', 'change', (e) => saveConfigPatch({ uiAudio: e.target.checked }));
onEl('cfg-showcase', 'change', (e) => saveConfigPatch({ showShowcaseWhenEmpty: e.target.checked }).then(loadAll));
onEl('library-search', 'input', (e) => renderLibraryGrid(e.target.value));
onEl('lib-filter-type', 'change', () => renderLibraryGrid());
onEl('lib-filter-region', 'change', () => renderLibraryGrid());
onEl('lib-toggle-view', 'click', () => {
  state.libraryListView = !state.libraryListView;
  renderLibraryGrid();
});

document.querySelectorAll('#cc-profile-group button').forEach((btn) => {
  btn.addEventListener('click', () => applyPerformanceProfile(btn.dataset.profile));
});

async function applyPerformanceProfile(profile) {
  const res = await api('/api/performance-profile', {
    method: 'POST',
    body: JSON.stringify({ profile }),
  });
  state.config = res.config;
  window.ps5Audio.playConfirm();
  syncConfigUI();
  renderHero();
  const labels = {
    fidelity: 'Fidelidade 4K (6x Vulkan - Em desenvolvimento)',
    balanced: 'Equilibrado (3x 1080p)',
    performance: 'Desempenho (2x 720p)',
    classic: 'Clássico 4:3 (1x Nativo)',
  };
  showToast(`Modo de desempenho: ${labels[profile] || profile}`);
}

async function importBiosFile() {
  showToast('Selecione o arquivo de BIOS PS2 (.bin / .rom)...');
  const res = await api('/api/bios/import', { method: 'POST', body: '{}' });
  if (res.cancelled) return;
  if (res.ok) {
    window.ps5Audio.playNotification();
    await loadAll();
    showToast(`BIOS importada para o PCS5: ${res.file}`);
  }
}

async function openGallery() {
  closeAllModals(true);
  state.galleryOpen = true;
  $('modal-gallery')?.classList.add('open');
  $('overlay-backdrop')?.classList.add('open');
  window.ps5Audio.playConfirm();
  const res = await api('/api/captures').catch(() => ({ items: [] }));
  state.captures = res.items || [];
  renderGallery();
}

function renderGallery() {
  const grid = $('gallery-grid');
  if (!grid) return;
  const items = state.captures.filter((it) => state.galleryFilter === 'all' || it.kind === state.galleryFilter);
  setElText('gallery-count-badge', `${items.length} ${items.length === 1 ? 'item' : 'itens'}`);
  grid.innerHTML = '';

  if (items.length === 0) {
    grid.innerHTML = `
      <div style="grid-column:1 / -1; padding:32px; text-align:center; color:var(--ps5-muted); background:rgba(255,255,255,0.03); border-radius:16px; border:1px solid rgba(255,255,255,0.08);">
        Nenhuma captura encontrada ainda. Durante qualquer jogo PS2, pressione <strong style="color:#fff;">F8</strong> para salvar screenshots em alta resolução na Galeria do PCS5.
      </div>`;
    return;
  }

  for (const item of items) {
    const card = document.createElement('div');
    card.className = 'gallery-card';
    const when = new Date(item.modifiedAt).toLocaleString('pt-BR', { dateStyle: 'short', timeStyle: 'short' });
    const thumbHtml = item.kind === 'video'
      ? `<div class="gallery-thumb" style="position:relative; overflow:hidden;"><video src="${item.url}#t=0.5" muted preload="metadata" style="width:100%; height:100%; object-fit:cover; position:absolute; inset:0; opacity:0.82;"></video><span class="bios-badge" style="position:relative; z-index:2;">🎬 CLIPE ${item.ext}</span></div>`
      : `<div class="gallery-thumb" style="background-image:url('${item.url}')"></div>`;
    card.innerHTML = `
      ${thumbHtml}
      <div class="gallery-meta" style="display:flex; justify-content:space-between; align-items:center; gap:8px;">
        <div style="min-width:0;">
          <h4 style="overflow:hidden; text-overflow:ellipsis; white-space:nowrap;">${item.name}</h4>
          <span>${item.ext} • ${when}</span>
        </div>
        <button class="btn-pill gal-wp-btn" title="Definir como Papel de Parede" style="padding:4px 10px; font-size:11.5px; white-space:nowrap;">🖼️ Fundo</button>
      </div>
    `;
    card.querySelector('.gal-wp-btn')?.addEventListener('click', (ev) => {
      ev.stopPropagation();
      setMediaAsWallpaper(item.path || item.url, item.name);
    });
    card.addEventListener('click', () => openLightbox(item));
    grid.appendChild(card);
  }
}

function openLightbox(item) {
  state.lightboxItem = item;
  setElText('lightbox-title', item.name);
  const media = $('lightbox-media');
  if (media) {
    media.innerHTML = item.kind === 'video'
      ? `<video src="${item.url}" controls autoplay></video>`
      : `<img src="${item.url}" alt="${item.name}" />`;
  }
  $('gallery-lightbox')?.classList.remove('hidden');
}

async function openSwitcher() {
  closeAllModals(true);
  state.switcherOpen = true;
  $('modal-switcher')?.classList.add('open');
  $('overlay-backdrop')?.classList.add('open');
  window.ps5Audio.playConfirm();

  const [activeRes, statsRes] = await Promise.all([
    api('/api/game/active').catch(() => ({ running: false })),
    api('/api/system-stats').catch(() => ({ recentGames: [] })),
  ]);
  const list = $('switcher-list');
  if (!list) return;
  list.innerHTML = '';

  if (activeRes.running && activeRes.game) {
    const row = document.createElement('div');
    row.className = 'switcher-row running';
    const mins = Math.floor((activeRes.game.elapsedSeconds || 0) / 60);
    row.innerHTML = `
      <div class="switcher-thumb" style="${activeRes.game.coverUrl ? `background-image:url('${activeRes.game.coverUrl}')` : 'background:linear-gradient(135deg,#0070d1,#58c4ff)'}"></div>
      <div style="flex:1;">
        <span class="bios-badge" style="margin-bottom:4px; display:inline-block;">Em Execução Agora</span>
        <div style="font-size:16px; font-weight:600;">${activeRes.game.title}</div>
        <small style="color:var(--ps5-muted);">${activeRes.game.serial} • ${mins} min nesta sessão</small>
      </div>
      <button class="btn-play" style="height:38px; min-width:130px; padding:0 18px; font-size:13.5px;" id="sw-resume">▶ Retomar</button>
      <button class="btn-pill" style="border-color:rgba(248,113,113,0.45); color:#fca5a5;" id="sw-stop">✕ Fechar</button>
    `;
    list.appendChild(row);
    row.querySelector('#sw-resume')?.addEventListener('click', () => {
      closeAllModals(true);
    });
    row.querySelector('#sw-stop')?.addEventListener('click', async () => {
      await api('/api/emu/stop', { method: 'POST' });
      stopEmuViewport();
      openSwitcher();
    });
  }

  const recents = (statsRes.recentGames || []).filter((r) => !activeRes.game || r.path !== activeRes.game.path);
  if (recents.length === 0 && !activeRes.running) {
    list.innerHTML = `<div style="padding:28px; text-align:center; color:var(--ps5-muted);">Nenhum jogo iniciado recentemente nesta sessão. Inicie qualquer jogo PS2 para vê-lo no Alternador.</div>`;
    return;
  }

  for (const r of recents) {
    const row = document.createElement('div');
    row.className = 'switcher-row';
    const when = r.lastPlayedAt ? new Date(r.lastPlayedAt).toLocaleString('pt-BR', { dateStyle: 'short', timeStyle: 'short' }) : '';
    row.innerHTML = `
      <div class="switcher-thumb" style="${r.coverUrl ? `background-image:url('${r.coverUrl}')` : 'background:linear-gradient(135deg,#1e293b,#334155)'}"></div>
      <div style="flex:1;">
        <div style="font-size:15px; font-weight:500;">${r.title}</div>
        <small style="color:var(--ps5-muted);">${r.serial || 'PS2-DISC'} ${when ? '• Última vez: ' + when : ''}</small>
      </div>
      <button class="btn-pill">▶ Iniciar Agora</button>
    `;
    row.querySelector('button')?.addEventListener('click', async () => {
      closeAllModals(true);
      await api('/api/launch', {
        method: 'POST',
        body: JSON.stringify({ gamePath: r.path, mode: r.path === 'builtin://pcs5-tech-demo' ? 'demo' : 'default', title: r.title, serial: r.serial, coverUrl: r.coverUrl }),
      });
      startEmuViewport(r.title);
      showToast(`Alternando para ${r.title}...`);
    });
    list.appendChild(row);
  }
}

function openGameOptions(game) {
  if (!game) return;
  closeAllModals(true);
  state.gameOptionsOpen = true;
  state.gameOptionsTarget = game;
  const ov = game.override || {};
  setElText('gopt-header-title', `Opções • ${game.title}`);
  setElText('gopt-serial', game.serial || 'PS2-DISC');
  setElVal('gopt-title', ov.title || game.title || '');
  setElText('gopt-cover-label', ov.customCover ? ov.customCover.split('\\').pop() : 'Usando capa padrão / automática');
  setElText('gopt-theme-audio-label', ov.themeAudio ? ov.themeAudio.split('\\').pop() : 'Nenhuma música tema selecionada (toca ao parar no jogo)');
  setElText('gopt-preview-video-label', ov.previewVideo ? ov.previewVideo.split('\\').pop() : 'Nenhum vídeo de fundo selecionado (loop no Game Hub)');
  setElText('gopt-textures-status', 'Verificando pasta textures/...');
  setElVal('gopt-profile', ov.profile || '');
  setElVal('gopt-upscale', ov.upscale ? String(ov.upscale) : '');
  setElVal('gopt-renderer', ov.renderer || '');
  setElVal('gopt-widescreen', typeof ov.widescreen === 'boolean' ? String(ov.widescreen) : '');
  setElVal('gopt-nointerlace', typeof ov.noInterlacing === 'boolean' ? String(ov.noInterlacing) : '');
  setElVal('gopt-cheats-enable', typeof ov.cheats === 'boolean' ? String(ov.cheats) : '');
  setElText('gopt-chd-status', game.path && game.path.toLowerCase().endsWith('.iso')
    ? 'Pronto para compactar este .ISO em .CHD (economiza 40%–60% de espaço).'
    : 'Este título já está compactado ou não é um arquivo .ISO.');
  setElVal('gopt-pnach', '');
  const cheatsBox = $('gopt-cheats-list');
  if (cheatsBox) cheatsBox.innerHTML = '';
  if (game.serial && game.serial !== 'PS2-DISC') {
    api(`/api/cheats?serial=${encodeURIComponent(game.serial)}`)
      .then((res) => {
        setElVal('gopt-pnach', res.content || '');
        setElText('gopt-pnach-status', res.exists ? `Patch ativo em pcsx2/cheats/${game.serial}.pnach` : `Nenhum .pnach salvo para ${game.serial} ainda.`);
      })
      .catch(() => {});
    api(`/api/enhancements/cheats?serial=${encodeURIComponent(game.serial)}&title=${encodeURIComponent(game.title || '')}`)
      .then((res) => renderGameCheatToggles(game.serial, res?.cheats || []))
      .catch(() => {});
    api(`/api/game/enhancements?serial=${encodeURIComponent(game.serial)}`)
      .then((enh) => {
        setElText(
          'gopt-textures-status',
          enh.texturesInstalled
            ? `✅ ${enh.texturesCount} texturas HD instaladas (${enh.texturesSizeMB} MB) em textures/${enh.serial}/replacements`
            : `Nenhuma textura HD instalada em textures/${enh.serial}/replacements ainda.`
        );
      })
      .catch(() => {});
  }
  $('modal-game-options')?.classList.add('open');
  $('overlay-backdrop')?.classList.add('open');
  window.ps5Audio.playConfirm();
}

onEl('gopt-save-pnach', 'click', async () => {
  const game = state.gameOptionsTarget;
  if (!game || !game.serial) return;
  const content = $('gopt-pnach')?.value || '';
  try {
    const res = await api('/api/cheats', {
      method: 'POST',
      body: JSON.stringify({ serial: game.serial, content }),
    });
    window.ps5Audio.playConfirm();
    showToast(res.deleted ? `Patch .pnach removido para ${game.serial}` : `Patch .pnach salvo para ${game.serial}`);
    setElText('gopt-pnach-status', res.deleted ? `Patch removido.` : `Patch salvo em pcsx2/cheats/${game.serial}.pnach`);
  } catch (err) {
    showToast(err.message);
  }
});

onEl('close-gallery', 'click', closeAllModals);
onEl('close-switcher', 'click', closeAllModals);
onEl('close-game-options', 'click', closeAllModals);
onEl('proj-import-bios', 'click', importBiosFile);
onEl('gallery-refresh', 'click', openGallery);
onEl('gallery-open-snaps', 'click', () => api('/api/open-folder', { method: 'POST', body: JSON.stringify({ folderKey: 'Snapshots' }) }));
document.querySelectorAll('[data-gallery-filter]').forEach((btn) => {
  btn.addEventListener('click', () => {
    state.galleryFilter = btn.dataset.galleryFilter;
    document.querySelectorAll('[data-gallery-filter]').forEach((b) => b.classList.toggle('active', b === btn));
    renderGallery();
  });
});
onEl('lightbox-close', 'click', () => {
  const media = $('lightbox-media');
  if (media) {
    media.querySelectorAll('video').forEach((v) => { try { v.pause(); } catch {} });
    media.innerHTML = '';
  }
  $('gallery-lightbox')?.classList.add('hidden');
});
onEl('lightbox-delete', 'click', async () => {
  if (!state.lightboxItem) return;
  const res = await api('/api/captures/delete', {
    method: 'POST',
    body: JSON.stringify({ filePath: state.lightboxItem.path }),
  });
  state.captures = res.items || [];
  $('gallery-lightbox')?.classList.add('hidden');
  renderGallery();
  showToast('Captura removida');
});

onEl('gopt-pick-cover', 'click', async () => {
  const g = state.gameOptionsTarget;
  if (!g) return;
  const res = await api('/api/browse', { method: 'POST', body: JSON.stringify({ mode: 'image' }) });
  if (res.path) {
    const key = g.path || g.id;
    await api('/api/game/override', { method: 'POST', body: JSON.stringify({ key, override: { customCover: res.path } }) });
    setElText('gopt-cover-label', res.path.split('\\').pop());
    await loadAll();
    showToast('Capa personalizada aplicada!');
  }
});
onEl('gopt-clear-cover', 'click', async () => {
  const g = state.gameOptionsTarget;
  if (!g) return;
  const key = g.path || g.id;
  await api('/api/game/override', { method: 'POST', body: JSON.stringify({ key, override: { customCover: '' } }) });
  setElText('gopt-cover-label', 'Usando capa padrão / automática');
  await loadAll();
  showToast('Capa restaurada para padrão');
});
onEl('gopt-save', 'click', async () => {
  const g = state.gameOptionsTarget;
  if (!g) return;
  const key = g.path || g.id;
  const wsVal = $('gopt-widescreen')?.value;
  const niVal = $('gopt-nointerlace')?.value;
  const chVal = $('gopt-cheats-enable')?.value;
  const override = {
    title: ($('gopt-title')?.value || '').trim(),
    profile: $('gopt-profile')?.value || '',
    upscale: $('gopt-upscale')?.value ? Number($('gopt-upscale').value) : '',
    renderer: $('gopt-renderer')?.value || '',
    widescreen: wsVal === 'true' ? true : wsVal === 'false' ? false : null,
    noInterlacing: niVal === 'true' ? true : niVal === 'false' ? false : null,
    cheats: chVal === 'true' ? true : chVal === 'false' ? false : null,
  };
  await api('/api/game/override', { method: 'POST', body: JSON.stringify({ key, override }) });
  await loadAll();
  closeAllModals(true);
  window.ps5Audio.playNotification();
  showToast(`Opções salvas para ${override.title || g.title}`);
});
onEl('gopt-reset', 'click', async () => {
  const g = state.gameOptionsTarget;
  if (!g) return;
  await api('/api/game/override', { method: 'POST', body: JSON.stringify({ key: g.path || g.id, clear: true }) });
  await loadAll();
  closeAllModals(true);
  showToast('Opções do jogo restauradas ao padrão global');
});
onEl('gopt-launch-fast', 'click', () => { closeAllModals(true); launchSelectedGame('fastboot'); });
onEl('gopt-launch-full', 'click', () => { closeAllModals(true); launchSelectedGame('fullboot'); });

// Integrated Clean-Room PS2 Emulator Viewport & Telemetry Loop
let emuActive = false;
let emuTimer = null;
let emuStatsTimer = null;
let emuFrameInFlight = false;
let lastFrameSeq = 0;
let lastSentInputKey = '';
let lastSentInputAt = 0;
let lastSentP2Key = '';
let lastSentP2At = 0;
const emuKeys = new Set();

function axisToByte(v) {
  const n = Number(v) || 0;
  if (Math.abs(n) < 0.08) return 128;
  return Math.max(0, Math.min(255, Math.round((n + 1) * 127.5)));
}

function readGamepadToDualShock(p) {
  let mask = 0;
  const b = (idx) => Boolean(p.buttons[idx] && p.buttons[idx].pressed);
  if (b(8)) mask |= 1 << 0;  // Select
  if (b(10)) mask |= 1 << 1; // L3
  if (b(11)) mask |= 1 << 2; // R3
  if (b(9)) mask |= 1 << 3;  // Start
  if (b(12)) mask |= 1 << 4; // D-Pad Up
  if (b(15)) mask |= 1 << 5; // D-Pad Right
  if (b(13)) mask |= 1 << 6; // D-Pad Down
  if (b(14)) mask |= 1 << 7; // D-Pad Left
  if (b(6)) mask |= 1 << 8;  // L2
  if (b(7)) mask |= 1 << 9;  // R2
  if (b(4)) mask |= 1 << 10; // L1
  if (b(5)) mask |= 1 << 11; // R1
  if (b(3)) mask |= 1 << 12; // Triangle
  if (b(1)) mask |= 1 << 13; // Circle
  if (b(0)) mask |= 1 << 14; // Cross
  if (b(2)) mask |= 1 << 15; // Square
  return {
    buttons: mask,
    lx: axisToByte(p.axes[0]),
    ly: axisToByte(p.axes[1]),
    rx: axisToByte(p.axes[2]),
    ry: axisToByte(p.axes[3]),
  };
}

function buildDualShockStateFromInputs() {
  let mask = 0;
  let lx = 128;
  let ly = 128;
  let rx = 128;
  let ry = 128;

  if (emuKeys.has('ShiftRight') || emuKeys.has('Backspace')) mask |= 1 << 0; // Select
  if (emuKeys.has('Enter')) mask |= 1 << 3;      // Start
  if (emuKeys.has('ArrowUp')) mask |= 1 << 4;    // Up
  if (emuKeys.has('ArrowRight')) mask |= 1 << 5; // Right
  if (emuKeys.has('ArrowDown')) mask |= 1 << 6;  // Down
  if (emuKeys.has('ArrowLeft')) mask |= 1 << 7;  // Left
  if (emuKeys.has('Digit1')) mask |= 1 << 8;     // L2
  if (emuKeys.has('Digit3')) mask |= 1 << 9;     // R2
  if (emuKeys.has('KeyQ')) mask |= 1 << 10;      // L1
  if (emuKeys.has('KeyE')) mask |= 1 << 11;      // R1
  if (emuKeys.has('KeyS') || emuKeys.has('KeyI')) mask |= 1 << 12; // Triangle
  if (emuKeys.has('KeyX') || emuKeys.has('KeyL')) mask |= 1 << 13; // Circle
  if (emuKeys.has('KeyZ') || emuKeys.has('KeyK')) mask |= 1 << 14; // Cross
  if (emuKeys.has('KeyA') || emuKeys.has('KeyJ')) mask |= 1 << 15; // Square

  const pads = navigator.getGamepads ? Array.from(navigator.getGamepads()).filter((p) => p && p.connected) : [];
  if (pads.length > 0) {
    const p1 = readGamepadToDualShock(pads[0]);
    mask |= p1.buttons;
    lx = p1.lx;
    ly = p1.ly;
    rx = p1.rx;
    ry = p1.ry;
  }
  return { port: 0, buttons: mask, lx, ly, rx, ry, pad2: pads.length > 1 ? readGamepadToDualShock(pads[1]) : null };
}

function sendEmuInput(force = false) {
  if (!emuActive || state.controlCenterOpen || state.hwMonOpen || state.settingsOpen) return;
  const full = buildDualShockStateFromInputs();
  const key = `${full.buttons}:${full.lx}:${full.ly}:${full.rx}:${full.ry}`;
  const now = performance.now();
  if (force || key !== lastSentInputKey || now - lastSentInputAt >= 250) {
    lastSentInputKey = key;
    lastSentInputAt = now;
    fetch('/api/emu/input', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ port: 0, buttons: full.buttons, lx: full.lx, ly: full.ly, rx: full.rx, ry: full.ry }),
    }).catch(() => {});
  }
  if (full.pad2) {
    const p2 = full.pad2;
    const key2 = `${p2.buttons}:${p2.lx}:${p2.ly}:${p2.rx}:${p2.ry}`;
    if (force || key2 !== lastSentP2Key || now - lastSentP2At >= 250) {
      lastSentP2Key = key2;
      lastSentP2At = now;
      fetch('/api/emu/input', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ port: 1, buttons: p2.buttons, lx: p2.lx, ly: p2.ly, rx: p2.rx, ry: p2.ry }),
      }).catch(() => {});
    }
  }
}

async function pollEmuFrame() {
  if (!emuActive || emuFrameInFlight) return;
  emuFrameInFlight = true;
  try {
    const resp = await fetch(`/api/emu/frame?seq=${lastFrameSeq}`);
    if (resp.status === 200) {
      const seqHdr = Number(resp.headers.get('X-Frame-Seq') || 0);
      if (seqHdr > 0) lastFrameSeq = seqHdr;
      const buf = await resp.arrayBuffer();
      if (buf.byteLength > 8) {
        const view = new DataView(buf);
        const w = view.getInt32(0, true);
        const h = view.getInt32(4, true);
        const canvas = $('ps2-screen');
        if (canvas && w > 0 && h > 0 && buf.byteLength >= 8 + w * h * 4) {
          if (canvas.width !== w || canvas.height !== h) {
            canvas.width = w;
            canvas.height = h;
          }
          const ctx = canvas.getContext('2d');
          const rgba = new Uint8ClampedArray(buf, 8, w * h * 4);
          ctx.putImageData(new ImageData(rgba, w, h), 0, 0);
        }
      }
    }
  } catch {}
  finally {
    emuFrameInFlight = false;
  }
  if (emuActive) {
    emuTimer = requestAnimationFrame(pollEmuFrame);
  }
}

async function pollEmuTelemetry() {
  if (!emuActive) return;
  try {
    const t = await api('/api/emu/status');
    setElText('osd-title', t.serial || t.title || 'PCS5');
    setElText('osd-fps', `${t.fps ?? 0} FPS`);
    const isLrps2 = t.mode === 'iso' || t.mode === 'lrps2' || (t.totalInstructions === 0 && t.frameCount > 0);
    setElText('osd-mips', isLrps2 ? (t.activeRenderer || 'LRPS2 Core') : `${Number(t.mips ?? 0).toFixed(2)} MIPS`);
    setElText('osd-res', `${t.width || 640}x${t.height || 448} (${t.upscale || 1}x)`);
    setElText('osd-pc', isLrps2 ? `Frame ${t.frameCount ?? 0}` : `PC ${(t.pc >>> 0).toString(16).toUpperCase().padStart(8, '0')}`);
    setElText('osd-draws', t.turbo ? '⚡ TURBO' : (isLrps2 ? (t.paused ? 'Pausado' : (t.audioFramesPlayed > 0 ? 'Áudio ON' : 'Ao vivo')) : `Draws: ${t.drawCalls ?? 0}`));

    // Forward DualShock 2 rumble to physical gamepad actuator when active.
    if ((t.rumbleStrong > 0 || t.rumbleWeak > 0) && navigator.getGamepads) {
      const pads = Array.from(navigator.getGamepads()).filter((p) => p && p.connected);
      const act = pads[0]?.vibrationActuator;
      if (act && typeof act.playEffect === 'function') {
        act.playEffect('dual-rumble', {
          duration: 140,
          strongMagnitude: Math.min(1, (t.rumbleStrong || 0) / 65535),
          weakMagnitude: Math.min(1, (t.rumbleWeak || 0) / 65535),
        }).catch(() => {});
      }
    }

    if (state.hwMonOpen) {
      renderHwMonitorData(t);
    }
  } catch {}
}

function applyVisualShader(shader) {
  const canvas = $('ps2-screen');
  const vp = $('emu-viewport');
  if (!canvas || !vp) return;
  canvas.classList.remove('shader-hd', 'shader-hdr', 'shader-crt');
  vp.classList.remove('shader-crt-overlay');
  if (shader === 'hd') canvas.classList.add('shader-hd');
  else if (shader === 'hdr') canvas.classList.add('shader-hdr');
  else if (shader === 'crt') {
    canvas.classList.add('shader-crt');
    vp.classList.add('shader-crt-overlay');
  }
  canvas.classList.toggle('aspect-wide', state.config?.widescreen !== false);
  document.querySelectorAll('#cc-shader-group button').forEach((b) => {
    b.classList.toggle('active', b.dataset.shader === shader);
  });
  try { localStorage.setItem('pcs5_visual_shader', shader); } catch {}
}

document.querySelectorAll('#cc-shader-group button').forEach((btn) => {
  btn.addEventListener('click', async () => {
    const shader = btn.dataset.shader || 'none';
    window.ps5Audio.playConfirm();
    applyVisualShader(shader);
    await api('/api/emu/live-visual', { method: 'POST', body: JSON.stringify({ shader }) }).catch(() => {});
    showToast(`Filtro visual aplicado: ${btn.textContent}`);
  });
});

function startEmuViewport(title) {
  emuActive = true;
  lastSentInputKey = '';
  lastFrameSeq = 0;
  window.ps5Audio.stopAmbient();
  closeAllModals(true);
  $('emu-viewport')?.classList.remove('hidden');
  applyVisualShader((() => { try { return localStorage.getItem('pcs5_visual_shader') || 'hd'; } catch { return 'hd'; } })());
  setElText('osd-title', title || 'PCS5');
  cancelAnimationFrame(emuTimer);
  clearInterval(emuStatsTimer);
  pollEmuFrame();
  sendEmuInput(true);
  emuStatsTimer = setInterval(() => {
    pollEmuTelemetry();
    sendEmuInput(false);
  }, 100);
}

function stopEmuViewport() {
  emuActive = false;
  lastSentInputKey = '';
  lastFrameSeq = 0;
  cancelAnimationFrame(emuTimer);
  clearInterval(emuStatsTimer);
  emuKeys.clear();
  $('emu-viewport')?.classList.add('hidden');
}

async function captureEmulatorScreenshot() {
  try {
    const res = await api('/api/emu/screenshot', { method: 'POST', body: '{}' });
    window.ps5Audio.playNotification();
    showToast(`Captura salva na Galeria: ${res.fileName}`);
    loadAll().catch(() => {});
  } catch (err) {
    showToast(err.message);
  }
}

function renderHwMonitorData(t) {
  const m = $('hwmon-metrics');
  if (t.platform === 'ps3' || t.mode === 'rpcs3-native') {
    if (m) {
      m.innerHTML = `
        <div class="compat-row"><span>Status</span><span class="bios-badge valid">${t.paused ? 'Pausado' : (t.running ? 'Executando (PS3)' : 'Parado')}</span></div>
        <div class="compat-row"><span>Renderizador Ativo</span><strong>${escapeHtml(t.activeRenderer || 'PlayStation 3 • Vulkan')}</strong></div>
        <div class="compat-row"><span>Jogo / Title ID</span><strong>${escapeHtml(t.title || 'PS3')} (${escapeHtml(t.serial || 'PS3')})</strong></div>
        <div class="compat-row"><span>Resolução / Escala</span><span>${t.width || 1920}×${t.height || 1080} (${t.upscale || 1.5}x • AMD FSR)</span></div>
        <div class="compat-row"><span>Memória RAM (Processo PS3)</span><strong>${(t.ramMb || 0).toLocaleString('pt-BR')} MB</strong></div>
        <div class="compat-row"><span>CPU Cell • Threads / Tempo</span><span>${t.threads || 0} threads • ${t.cpuSeconds || 0}s CPU • ${t.elapsedSeconds || 0}s jogo</span></div>
      `;
    }
    const regsEl = $('hwmon-regs');
    if (regsEl) {
      regsEl.textContent =
        `CONSOLE  = PlayStation 3 (Cell Broadband Engine + RSX)\n` +
        `TITLE_ID = ${t.serial || 'PS3'}\n` +
        `PID      = ${t.pid || 0}\n` +
        `RAM      = ${t.ramMb || 0} MB\n` +
        `THREADS  = ${t.threads || 0} (PPU + 6x SPU + RSX)\n` +
        `SPU_BLK  = ${t.spuBlockSize || 'Safe'}\n` +
        `SHADERS  = ${t.shaderMode || 'Async with Shader Interpreter'}\n` +
        (t.perfSummary ? `\n${t.perfSummary}` : '');
    }
    const logEl = $('hwmon-log');
    if (logEl && Array.isArray(t.kernelLog)) {
      logEl.textContent = t.kernelLog.length ? t.kernelLog.join('\n') : 'Aguardando telemetria Cell/RSX...';
    }
    return;
  }

  if (m) {
    m.innerHTML = `
      <div class="compat-row"><span>Status</span><span class="bios-badge">${t.paused ? 'Pausado' : (t.running ? 'Executando' : 'Parado')}</span></div>
      <div class="compat-row"><span>Renderizador Ativo</span><strong>${t.activeRenderer || 'Software'}</strong></div>
      <div class="compat-row"><span>Resolução / Upscale</span><span>${t.width || 640}x${t.height || 448} (${t.upscale || 1}x)</span></div>
      <div class="compat-row"><span>Desempenho</span><span>${t.fps} FPS • ${t.mode === 'iso' || t.mode === 'lrps2' ? `Frame ${t.frameCount || 0}` : `${Number(t.mips || 0).toFixed(2)} MIPS`}</span></div>
      <div class="compat-row"><span>Áudio PCM / Rumble</span><span>${(t.audioFramesPlayed || 0).toLocaleString('pt-BR')} frames • ${t.rumbleStrong || 0}/${t.rumbleWeak || 0}</span></div>
      <div class="compat-row"><span>EE PC / Draws / Syscalls</span><span>0x${(t.pc >>> 0).toString(16).toUpperCase().padStart(8, '0')} • ${t.drawCalls || 0} / ${t.syscallCount || 0}</span></div>
    `;
  }
  const regsEl = $('hwmon-regs');
  if (regsEl && Array.isArray(t.gprPreview)) {
    const names = ['$zero', '$at', '$v0', '$v1', '$a0', '$a1', '$a2', '$a3', '$t0', '$t1', '$t2', '$t3', '$t4', '$t5', '$t6', '$t7'];
    regsEl.textContent = t.gprPreview
      .map((val, idx) => `${names[idx].padEnd(5)} = 0x${(val >>> 0).toString(16).toUpperCase().padStart(8, '0')}`)
      .join('\n');
  }
  const logEl = $('hwmon-log');
  if (logEl && Array.isArray(t.kernelLog)) {
    logEl.textContent = t.kernelLog.length ? t.kernelLog.join('\n') : 'Aguardando saída do Kernel HLE...';
  }
}

let hwMonRefreshTimer = null;
async function openHwMonitor() {
  closeAllModals(true);
  state.hwMonOpen = true;
  $('modal-hw-monitor')?.classList.add('open');
  $('overlay-backdrop')?.classList.add('open');
  const pull = async () => {
    if (!state.hwMonOpen) { clearInterval(hwMonRefreshTimer); hwMonRefreshTimer = null; return; }
    const t = await api('/api/emu/status').catch(() => null);
    if (t) renderHwMonitorData(t);
  };
  await pull();
  clearInterval(hwMonRefreshTimer);
  hwMonRefreshTimer = setInterval(pull, 1000);
}

window.addEventListener('keyup', (e) => {
  if (emuKeys.delete(e.code)) sendEmuInput(true);
});

window.addEventListener('blur', () => {
  if (emuKeys.size > 0) {
    emuKeys.clear();
    sendEmuInput(true);
  }
});

window.ps5OS = {
  state,
  api,
  loadAll,
  saveConfigPatch,
  saveCustomizationPatch,
  showToast,
  renderHero,
  openSettings,
  selectSettingsSection,
  closeAllModals,
  launchSelectedGame,
  launchBIOS,
  startEmuViewport,
  stopEmuViewport,
  openHwMonitor,
  openProjectInspector,
  openLibrary,
  openGallery,
  openSwitcher,
  openGameOptions,
  importBiosFile,
  renderLibraryGrid,
  pickIsoFolder,
  pickBiosFolder,
};

// Personalization Studio Listeners
document.querySelectorAll('#preset-grid .preset-card').forEach((card) => {
  card.addEventListener('click', async () => {
    const key = card.dataset.preset;
    const p = THEME_PRESETS[key];
    if (!p) return;
    window.ps5Audio.playConfirm();
    await saveCustomizationPatch({
      preset: key,
      accentColor: p.accentColor,
      focusRingColor: p.focusRingColor,
      avatarGradient: p.avatarGradient,
    });
    showToast(`Tema aplicado: ${card.innerText.trim()}`);
  });
});

$('cfg-accent').addEventListener('input', (e) => saveCustomizationPatch({ accentColor: e.target.value }));
$('cfg-focus-ring').addEventListener('input', (e) => saveCustomizationPatch({ focusRingColor: e.target.value }));
$('cfg-bg-mode').addEventListener('change', (e) => saveCustomizationPatch({ bgMode: e.target.value }).then(renderHero));

$('pick-wallpaper').addEventListener('click', async () => {
  showToast('Abrindo seletor de mídia do Windows (Foto, GIF ou Vídeo)...');
  const res = await api('/api/browse', { method: 'POST', body: JSON.stringify({ mode: 'wallpaper' }) });
  if (res.path) {
    setMediaAsWallpaper(res.path);
  }
});
onEl('lightbox-set-wallpaper', 'click', () => {
  const it = state.lightboxItem;
  if (!it) return;
  setMediaAsWallpaper(it.path || it.url, it.name);
});

$('clear-wallpaper').addEventListener('click', async () => {
  await saveCustomizationPatch({ customWallpaper: '', bgMode: 'dynamic' });
  renderHero();
  showToast('Papel de parede restaurado para Arte Dinâmica');
});

$('pick-avatar').addEventListener('click', async () => {
  showToast('Abrindo seletor de foto do Windows...');
  const res = await api('/api/browse', { method: 'POST', body: JSON.stringify({ mode: 'image' }) });
  if (res.path) {
    await saveCustomizationPatch({ avatarImage: res.path });
    showToast('Foto de perfil atualizada!');
  }
});

$('clear-avatar').addEventListener('click', async () => {
  await saveCustomizationPatch({ avatarImage: '' });
  showToast('Avatar restaurado para inicial do perfil');
});

$('cfg-tile-scale').addEventListener('input', (e) => saveCustomizationPatch({ tileScale: Number(e.target.value) }));
$('cfg-glass-blur').addEventListener('input', (e) => saveCustomizationPatch({ glassBlur: Number(e.target.value) }));
$('cfg-vignette').addEventListener('input', (e) => saveCustomizationPatch({ vignetteOpacity: Number(e.target.value) }));
$('cfg-ambient-vol').addEventListener('input', (e) => saveCustomizationPatch({ ambientVolume: Number(e.target.value) }));
$('cfg-sfx-vol').addEventListener('input', (e) => saveCustomizationPatch({ sfxVolume: Number(e.target.value) }));
$('cfg-waves').addEventListener('change', (e) => saveCustomizationPatch({ showWaves: e.target.checked }));
$('cfg-dust').addEventListener('change', (e) => saveCustomizationPatch({ showDust: e.target.checked }));
$('cfg-trophy-widget').addEventListener('change', (e) => saveCustomizationPatch({ showTrophyWidget: e.target.checked }));
$('cfg-footer-hints').addEventListener('change', (e) => saveCustomizationPatch({ showFooterHints: e.target.checked }));
$('cfg-boot-splash').addEventListener('change', (e) => saveCustomizationPatch({ showBootSplash: e.target.checked }));

$('export-theme').addEventListener('click', () => {
  const payload = {
    username: state.config?.username || 'AN0N',
    customization: state.config?.customization || DEFAULT_CUSTOMIZATION,
  };
  const blob = new Blob([JSON.stringify(payload, null, 2)], { type: 'application/json' });
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = 'pcs5-theme.json';
  a.click();
  URL.revokeObjectURL(url);
  showToast('Tema exportado como pcs5-theme.json');
});

$('import-theme').addEventListener('click', () => $('import-theme-file').click());
$('import-theme-file').addEventListener('change', (e) => {
  const file = e.target.files && e.target.files[0];
  if (!file) return;
  const reader = new FileReader();
  reader.onload = async () => {
    try {
      const parsed = JSON.parse(String(reader.result));
      const cust = parsed.customization || parsed;
      await saveConfigPatch({
        ...(parsed.username ? { username: parsed.username } : {}),
        customization: cust,
      });
      renderHero();
      showToast('Tema importado com sucesso!');
    } catch {
      showToast('Arquivo JSON de tema inválido');
    }
  };
  reader.readAsText(file);
  e.target.value = '';
});

$('reset-theme').addEventListener('click', async () => {
  await saveCustomizationPatch({ ...DEFAULT_CUSTOMIZATION });
  renderHero();
  showToast('Aparência restaurada para o PS5 Clássico');
});

// Mouse wheel toggles PS5 Game Hub scroll
window.addEventListener('wheel', (e) => {
  if (state.settingsOpen || state.libraryOpen || state.projectOpen || state.controlCenterOpen || state.profileOpen || state.galleryOpen || state.switcherOpen || state.gameOptionsOpen || state.hwMonOpen || state.activeTab !== 'games' || state.selectedSlot === 0) return;
  if (e.deltaY > 25) setHubScrolled(true);
  else if (e.deltaY < -25) setHubScrolled(false);
}, { passive: true });

// Keyboard Navigation
window.addEventListener('keydown', (e) => {
  if (!$('boot-splash').classList.contains('hidden')) {
    dismissBoot();
    return;
  }
  const lb = $('gallery-lightbox');
  if (e.key === 'Escape' && lb && !lb.classList.contains('hidden')) {
    const media = $('lightbox-media');
    if (media) {
      media.querySelectorAll('video').forEach((v) => { try { v.pause(); } catch {} });
      media.innerHTML = '';
    }
    lb.classList.add('hidden');
    window.ps5Audio.playBack();
    return;
  }
  if (document.activeElement && ['INPUT', 'SELECT', 'TEXTAREA'].includes(document.activeElement.tagName)) {
    if (e.key === 'Escape') closeAllModals();
    return;
  }

  const anyModal = state.settingsOpen || state.libraryOpen || state.projectOpen || state.wizardOpen || state.galleryOpen || state.switcherOpen || state.gameOptionsOpen || state.hwMonOpen || state.userSwitcherOpen || state.profileOpen || state.trophiesOpen || state.storeOpen || state.netplayOpen || state.guideOpen || state.systemUpdateOpen;

  if (emuActive && !anyModal && !state.controlCenterOpen) {
    if (e.key === 'Tab') {
      e.preventDefault();
      setControlCenter(true);
      return;
    }
    if (e.key === 'F6') {
      e.preventDefault();
      $('cc-btn-turbo')?.click();
      return;
    }
    if (e.key === 'F8') {
      e.preventDefault();
      captureEmulatorScreenshot();
      return;
    }
    if (e.code === 'Space') {
      e.preventDefault();
      $('cc-btn-pause')?.click();
      return;
    }
    if (e.key === 'Escape') {
      setControlCenter(true);
      return;
    }
    emuKeys.add(e.code);
    sendEmuInput();
    if (['ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight'].includes(e.key)) e.preventDefault();
    return;
  }

  if (e.key === 'Tab') {
    e.preventDefault();
    setControlCenter(!state.controlCenterOpen);
  } else if (e.key === 'Escape') {
    if (state.hubScrolled && !anyModal && !state.controlCenterOpen) {
      setHubScrolled(false);
    } else {
      closeAllModals();
    }
  } else if (e.key === 'F2') {
    e.preventDefault();
    openSettings('interface');
  } else if (e.key === 'F3') {
    e.preventDefault();
    openSettings('personalize');
  } else if (e.key === 'F4') {
    e.preventDefault();
    openProjectInspector();
  } else if (e.key === 'F5') {
    e.preventDefault();
    openGallery();
  } else if (e.key === '/') {
    e.preventDefault();
    openLibrary();
  } else if ((e.key === 'f' || e.key === 'F') && !anyModal && !state.controlCenterOpen && state.activeTab === 'games') {
    toggleFavorite();
  } else if ((e.key === 'q' || e.key === 'Q') && !anyModal) {
    switchTab('games');
  } else if ((e.key === 'e' || e.key === 'E') && !anyModal) {
    switchTab('media');
  } else if (e.key === 'ArrowRight' && !anyModal && state.activeTab === 'games') {
    selectSlot(state.selectedSlot + 1);
  } else if (e.key === 'ArrowLeft' && !anyModal && state.activeTab === 'games') {
    selectSlot(state.selectedSlot - 1);
  } else if (e.key === 'ArrowDown' && !anyModal && state.activeTab === 'games' && state.selectedSlot >= 1) {
    setHubScrolled(true);
  } else if (e.key === 'ArrowUp' && !anyModal && state.activeTab === 'games') {
    setHubScrolled(false);
  } else if (e.key === 'Enter' && !anyModal && !state.controlCenterOpen && state.activeTab === 'games') {
    activateSelectedStripTile();
  }
});

// Multi-Controller Auto-Detection & Simultaneous Polling (PS5, Xbox, Switch, 8BitDo, DirectInput)
function detectControllerFamily(padId = '') {
  const id = padId.toLowerCase();
  if (
    id.includes('054c') || id.includes('dualsense') || id.includes('dualshock') ||
    id.includes('playstation') || id.includes('wireless controller') ||
    id.includes('ps5') || id.includes('ps4') || id.includes('ps3')
  ) {
    return 'playstation';
  }
  if (
    id.includes('045e') || id.includes('xbox') || id.includes('xinput') ||
    id.includes('x-box') || id.includes('microsoft') || id.includes('0e6f') ||
    id.includes('24c6') || id.includes('1532')
  ) {
    return 'xbox';
  }
  if (
    id.includes('057e') || id.includes('nintendo') || id.includes('switch') ||
    id.includes('pro controller') || id.includes('joy-con') || id.includes('20d6')
  ) {
    return 'nintendo';
  }
  return 'generic';
}

function getEffectiveControllerLayout() {
  const pref = (state.config && state.config.controllerLayout) || 'auto';
  if (pref !== 'auto') return pref;
  return state.detectedLayout || 'keyboard';
}

function isConfirmSwapped() {
  if (state.config && state.config.swapConfirmCancel) return true;
  const pref = (state.config && state.config.controllerLayout) || 'auto';
  // On Nintendo Switch physical controllers, A is East (index 1) and B is South (index 0)
  return pref === 'auto' && state.detectedLayout === 'nintendo';
}

function renderControllerSlots(pads) {
  const container = $('controller-slots');
  if (!container) return;
  container.innerHTML = '';

  for (let slot = 0; slot < 4; slot++) {
    const pad = pads.find((p) => p && p.index === slot);
    const card = document.createElement('div');
    card.className = `controller-slot-card ${pad ? 'connected' : ''}`;
    if (pad) {
      const fam = detectControllerFamily(pad.id);
      const famLabel = (CONTROLLER_GLYPHS[fam] || CONTROLLER_GLYPHS.generic).name;
      card.innerHTML = `
        <strong>Porta ${slot + 1} • ${famLabel}</strong>
        <span>${pad.id}</span>
        <span style="color:var(--ps5-cyan);">${pad.mapping === 'standard' ? 'Mapeamento Padrão' : 'DirectInput / Genérico'} • ${pad.buttons.length} botões</span>
      `;
    } else {
      card.innerHTML = `
        <strong>Porta ${slot + 1} • Livre</strong>
        <span>Conecte via USB ou Bluetooth e pressione qualquer botão</span>
      `;
    }
    container.appendChild(card);
  }
}

function updateControllerPrompts() {
  const layoutKey = getEffectiveControllerLayout();
  const g = CONTROLLER_GLYPHS[layoutKey] || CONTROLLER_GLYPHS.keyboard;
  const swapped = Boolean(state.config && state.config.swapConfirmCancel);
  const confirmGlyph = swapped ? g.cancel : g.confirm;
  const cancelGlyph = swapped ? g.confirm : g.cancel;
  const confirmCls = swapped ? g.cancelCls : g.confirmCls;
  const cancelCls = swapped ? g.confirmCls : g.cancelCls;

  const bootEl = $('boot-prompt-text');
  if (bootEl) {
    bootEl.innerHTML = layoutKey === 'keyboard'
      ? `Pressione <span class="ps-glyph">Enter</span> ou conecte qualquer controle para iniciar`
      : `Pressione <span class="ps-glyph ${confirmCls}">${confirmGlyph}</span> (${g.name}) ou <span class="ps-glyph">Enter</span> para iniciar`;
  }

  const footerEl = $('footer-hints');
  if (footerEl) {
    footerEl.innerHTML = `
      <span class="hint"><span class="ps-glyph">${g.nav}</span> Jogos</span>
      <span class="hint"><span class="ps-glyph">↓</span> Hub</span>
      <span class="hint"><span class="ps-glyph ${confirmCls}">${confirmGlyph}</span> Jogar</span>
      <span class="hint"><span class="ps-glyph ${cancelCls}">${cancelGlyph}</span> Voltar</span>
      <span class="hint"><span class="ps-glyph ${g.favCls}">${g.favorite}</span> Favoritar</span>
      <span class="hint"><span class="ps-glyph ${g.libCls}">${g.library}</span> Biblioteca</span>
      <span class="hint"><span class="ps-glyph">${g.guide}</span> Centro de Controle</span>
      <span class="hint"><span class="ps-glyph">${g.prevTab} ${g.nextTab}</span> Abas</span>
    `;
  }

  const backHint = cancelGlyph === 'Esc' ? 'Voltar (Esc)' : `Voltar (${cancelGlyph} / Esc)`;
  const closeCfg = $('close-settings');
  if (closeCfg) closeCfg.textContent = backHint;
  const closeLib = $('close-library');
  if (closeLib) closeLib.textContent = backHint;
  const closeProj = $('close-project');
  if (closeProj) closeProj.textContent = backHint;

  const playBtn = $('btn-play');
  if (playBtn) {
    playBtn.innerHTML = layoutKey === 'keyboard'
      ? 'Jogar'
      : `<span class="ps-glyph ${confirmCls}" style="background:rgba(8,12,24,0.14); color:#080c16; border-color:rgba(8,12,24,0.3);">${confirmGlyph}</span> Jogar`;
  }

  const count = state.connectedPads.length;
  if (count > 0) {
    const primary = state.connectedPads[0];
    const fam = detectControllerFamily(primary.id);
    const famLabel = (CONTROLLER_GLYPHS[fam] || CONTROLLER_GLYPHS.generic).name;
    const pref = (state.config && state.config.controllerLayout) || 'auto';
    const layoutNote = pref === 'auto' ? `Auto: ${famLabel}` : `Layout: ${g.name}`;
    $('gamepad-status').innerHTML = `<span style="color:var(--ps5-cyan);">●</span> ${count} Controle${count > 1 ? 's' : ''} (${layoutNote})`;
    const cleanPadName = String(primary.id || famLabel).replace(/\s*\([^)]*\)/g, '').trim() || famLabel;
    $('cc-gamepad-detail').textContent = `🎮 ${count} ativo${count > 1 ? 's' : ''}: ${cleanPadName}`;
    $('wh-pad-port').textContent = String(primary.index + 1);
    $('wh-pad-name').textContent = `Controle ${famLabel}`;
    $('wh-pad-sub').textContent = cleanPadName;
    $('wh-controller-ring').style.borderColor = '#22c55e';
  } else {
    $('gamepad-status').textContent = `Controle: ${g.name}`;
    $('cc-gamepad-detail').textContent = 'DualSense / Xbox / Switch / USB pronto';
    $('wh-pad-port').textContent = '1';
    $('wh-pad-name').textContent = `Entrada ativa: ${g.name}`;
    $('wh-pad-sub').textContent = 'Conecte DualSense, Xbox ou Switch';
    $('wh-controller-ring').style.borderColor = layoutKey === 'keyboard' ? '#38bdf8' : '#22c55e';
  }
}

function refreshConnectedPads() {
  const raw = navigator.getGamepads ? Array.from(navigator.getGamepads()) : [];
  const connected = raw.filter((p) => p && p.connected);
  state.connectedPads = connected;
  if (connected.length > 0) {
    if (!state.detectedLayout) {
      state.detectedLayout = detectControllerFamily(connected[0].id);
    }
  } else {
    state.detectedLayout = null;
  }
  renderControllerSlots(connected);
  updateControllerPrompts();
}

window.addEventListener('gamepadconnected', (e) => {
  const fam = detectControllerFamily(e.gamepad.id);
  state.detectedLayout = fam;
  refreshConnectedPads();
  const famLabel = (CONTROLLER_GLYPHS[fam] || CONTROLLER_GLYPHS.generic).name;
  showToast(`Controle ${famLabel} conectado (Porta ${e.gamepad.index + 1})`);
});

window.addEventListener('gamepaddisconnected', (e) => {
  delete state.prevButtonsByPad[e.gamepad.index];
  refreshConnectedPads();
});

$('cfg-controller-layout').addEventListener('change', async (e) => {
  await saveConfigPatch({ controllerLayout: e.target.value });
  showToast(`Ícones definidos para: ${e.target.options[e.target.selectedIndex].text}`);
});

$('cfg-swap-confirm').addEventListener('change', async (e) => {
  await saveConfigPatch({ swapConfirmCancel: e.target.checked });
  showToast(e.target.checked ? 'Confirmar/Voltar invertido' : 'Confirmar/Voltar padrão');
});

document.querySelectorAll('#cc-layout-group button').forEach((btn) => {
  btn.addEventListener('click', async () => {
    window.ps5Audio.playConfirm();
    await saveConfigPatch({ controllerLayout: btn.dataset.layout });
    showToast(`Botões alterados para ${btn.textContent}`);
  });
});

function readDirectInputDirections(pad) {
  const pressed = (idx) => Boolean(pad.buttons[idx] && pad.buttons[idx].pressed);
  const axisX = pad.axes[0] || 0;
  const axisY = pad.axes[1] || 0;
  let right = pressed(15) || axisX > 0.55;
  let left = pressed(14) || axisX < -0.55;
  let down = pressed(13) || axisY > 0.6;
  let up = pressed(12) || axisY < -0.6;

  // Fallback for non-standard DirectInput D-Pad / POV hat axes
  if (pad.mapping !== 'standard') {
    const hatX = pad.axes[6];
    const hatY = pad.axes[7];
    if (typeof hatX === 'number') {
      if (hatX > 0.5) right = true;
      if (hatX < -0.5) left = true;
    }
    if (typeof hatY === 'number') {
      if (hatY > 0.5) down = true;
      if (hatY < -0.5) up = true;
    }
    const pov = pad.axes[9];
    if (typeof pov === 'number' && pov >= -1.05 && pov <= 1.05) {
      if (Math.abs(pov - -1.0) < 0.15) up = true;
      else if (Math.abs(pov - -0.428) < 0.15) right = true;
      else if (Math.abs(pov - 0.142) < 0.15) down = true;
      else if (Math.abs(pov - 0.714) < 0.15) left = true;
    }
  }
  return { right, left, down, up };
}

// ==========================================================================
// PS5 Console-Wide 2D Spatial Gamepad Navigator
// Allows controlling every menu, setting, modal, save slot, and hub action
// purely via DualSense / Xbox / USB controller — just like a real console.
// ==========================================================================
const GP_FOCUSABLE_SELECTOR = [
  'button:not([disabled]):not(.hidden)',
  'select:not([disabled]):not(.hidden)',
  'input:not([disabled]):not([type="hidden"]):not(.hidden)',
  '.activity-card',
  '.ps5-widget.clickable',
  '.media-card',
  '.lib-card',
  '.gallery-card',
  '.preset-card',
  '.switcher-item',
  '.cc-tile',
  '.usw-profile-item',
  '[tabindex]:not([tabindex="-1"])',
].join(', ');

let gpCurrentEl = null;

function isElementVisibleForGamepad(el) {
  if (!el || !el.isConnected) return false;
  if (el.closest('.hidden')) return false;
  const style = window.getComputedStyle(el);
  if (style.display === 'none' || style.visibility === 'hidden' || style.pointerEvents === 'none') return false;
  const r = el.getBoundingClientRect();
  return r.width > 4 && r.height > 4;
}

function getActiveGamepadScope() {
  if (state.userSwitcherOpen) return $('user-switcher-overlay');
  if (state.controlCenterOpen) return $('control-center');
  if (state.profileOpen) return $('modal-profile');
  if (state.trophiesOpen) return $('modal-trophies');
  if (state.storeOpen) return $('modal-store');
  if (state.netplayOpen) return $('modal-netplay');
  if (state.guideOpen) return $('modal-guide');
  if (state.gameOptionsOpen) return $('modal-game-options');
  if (state.settingsOpen) return $('modal-settings');
  if (state.libraryOpen) return $('modal-library');
  if (state.galleryOpen) return $('modal-gallery');
  if (state.switcherOpen) return $('modal-switcher');
  if (state.hwMonOpen) return $('modal-hw-monitor');
  if (state.projectOpen) return $('modal-project');
  if (state.wizardOpen) return $('modal-wizard');
  return null; // Home hub
}

function clearGamepadFocus() {
  if (gpCurrentEl) {
    gpCurrentEl.classList.remove('gp-focus');
    gpCurrentEl = null;
  }
}

function setGamepadFocus(el) {
  if (gpCurrentEl && gpCurrentEl !== el) {
    gpCurrentEl.classList.remove('gp-focus');
  }
  gpCurrentEl = el || null;
  if (gpCurrentEl) {
    gpCurrentEl.classList.add('gp-focus');
    try {
      gpCurrentEl.scrollIntoView({ block: 'nearest', inline: 'nearest', behavior: 'smooth' });
    } catch {}
  }
}

function getScopeFocusables(scope) {
  if (!scope) return [];
  return Array.from(scope.querySelectorAll(GP_FOCUSABLE_SELECTOR)).filter(isElementVisibleForGamepad);
}

function ensureScopeFocus(scope) {
  const items = getScopeFocusables(scope);
  if (items.length === 0) {
    clearGamepadFocus();
    return null;
  }
  if (gpCurrentEl && scope.contains(gpCurrentEl) && isElementVisibleForGamepad(gpCurrentEl)) {
    return gpCurrentEl;
  }
  setGamepadFocus(items[0]);
  return items[0];
}

function moveGamepadFocusSpatial(scope, dir, allowWrap = true) {
  const items = getScopeFocusables(scope);
  if (items.length === 0) return false;

  const current = ensureScopeFocus(scope);
  if (!current) return false;

  const cr = current.getBoundingClientRect();
  const cx = cr.left + cr.width / 2;
  const cy = cr.top + cr.height / 2;

  let best = null;
  let bestScore = Infinity;

  for (const el of items) {
    if (el === current) continue;
    const r = el.getBoundingClientRect();
    const x = r.left + r.width / 2;
    const y = r.top + r.height / 2;
    const dx = x - cx;
    const dy = y - cy;

    let primary = 0;
    let secondary = 0;
    if (dir === 'right') {
      if (dx <= 6) continue;
      primary = dx;
      secondary = Math.abs(dy);
    } else if (dir === 'left') {
      if (dx >= -6) continue;
      primary = -dx;
      secondary = Math.abs(dy);
    } else if (dir === 'down') {
      if (dy <= 6) continue;
      primary = dy;
      secondary = Math.abs(dx);
    } else if (dir === 'up') {
      if (dy >= -6) continue;
      primary = -dy;
      secondary = Math.abs(dx);
    }

    const score = primary + secondary * 2.6;
    if (score < bestScore) {
      bestScore = score;
      best = el;
    }
  }

  // Fallback linear order if no strict directional neighbor (e.g. wrapping columns/rows)
  if (!best && allowWrap) {
    const idx = items.indexOf(current);
    if (dir === 'down' || dir === 'right') {
      best = items[(idx + 1) % items.length];
    } else {
      best = items[(idx - 1 + items.length) % items.length];
    }
  }

  if (best && best !== current) {
    setGamepadFocus(best);
    window.ps5Audio.playMove();
    return true;
  }
  return false;
}

function adjustFocusedControl(el, delta) {
  if (!el) return false;
  if (el.tagName === 'SELECT' && el.options.length > 0) {
    const nextIdx = (el.selectedIndex + delta + el.options.length) % el.options.length;
    el.selectedIndex = nextIdx;
    el.dispatchEvent(new Event('change', { bubbles: true }));
    window.ps5Audio.playMove();
    return true;
  }
  if (el.tagName === 'INPUT' && el.type === 'range') {
    const step = Number(el.step) || 1;
    const min = Number(el.min) || 0;
    const max = Number(el.max) || 100;
    const cur = Number(el.value) || 0;
    const next = Math.max(min, Math.min(max, cur + delta * step));
    if (next !== cur) {
      el.value = String(next);
      el.dispatchEvent(new Event('input', { bubbles: true }));
      el.dispatchEvent(new Event('change', { bubbles: true }));
      window.ps5Audio.playMove();
    }
    return true;
  }
  return false;
}

function activateFocusedControl(el) {
  if (!el) return;
  if (el.tagName === 'SELECT') {
    adjustFocusedControl(el, 1);
    return;
  }
  if (el.tagName === 'INPUT' && el.type === 'checkbox') {
    el.checked = !el.checked;
    el.dispatchEvent(new Event('change', { bubbles: true }));
    window.ps5Audio.playConfirm();
    return;
  }
  if (el.tagName === 'INPUT' && (el.type === 'text' || el.type === 'search' || el.type === 'number')) {
    el.focus();
    window.ps5Audio.playConfirm();
    return;
  }
  el.click();
}

function cycleSettingsCategory(delta) {
  const navBtns = Array.from(document.querySelectorAll('#settings-nav button')).filter(isElementVisibleForGamepad);
  if (navBtns.length === 0) return;
  const activeIdx = Math.max(0, navBtns.findIndex((b) => b.classList.contains('active')));
  const next = navBtns[(activeIdx + delta + navBtns.length) % navBtns.length];
  if (next) {
    next.click();
    window.ps5Audio.playMove();
    setTimeout(() => ensureScopeFocus($('modal-settings')), 40);
  }
}

window.addEventListener('mousemove', () => {
  if (gpCurrentEl) clearGamepadFocus();
}, { passive: true });

function pollGamepad() {
  if (document.hidden) {
    setTimeout(() => requestAnimationFrame(pollGamepad), 250);
    return;
  }
  try {
    pollGamepadTick();
  } catch (err) {
    console.error('[PCS5] pollGamepad error:', err);
  }
  requestAnimationFrame(pollGamepad);
}

function pollGamepadTick() {
  const raw = navigator.getGamepads ? Array.from(navigator.getGamepads()) : [];
  const pads = raw.filter((p) => p && p.connected);
  if (pads.length !== state.connectedPads.length) {
    refreshConnectedPads();
  }

  const now = performance.now();
  const swapped = isConfirmSwapped();
  const confirmIdx = swapped ? 1 : 0;
  const cancelIdx = swapped ? 0 : 1;

  for (const pad of pads) {
    const prev = state.prevButtonsByPad[pad.index] || [];
    const pressed = (idx) => Boolean(pad.buttons[idx] && pad.buttons[idx].pressed);
    const justPressed = (idx) => pressed(idx) && !prev[idx];
    const anyButtonJustPressed = pad.buttons.some((b, idx) => b && b.pressed && !prev[idx]);

    if (anyButtonJustPressed) {
      const fam = detectControllerFamily(pad.id);
      if (state.detectedLayout !== fam) {
        state.detectedLayout = fam;
        updateControllerPrompts();
      }
      const liveEl = $('controller-live-input');
      if (liveEl && state.settingsOpen) {
        const activeIdx = pad.buttons.findIndex((b, idx) => b && b.pressed && !prev[idx]);
        const famName = (CONTROLLER_GLYPHS[fam] || CONTROLLER_GLYPHS.generic).name;
        liveEl.textContent = `Entrada ao vivo — Porta ${pad.index + 1} (${famName}): Botão ${activeIdx}`;
      }
    }

    if (!$('boot-splash').classList.contains('hidden')) {
      if (anyButtonJustPressed) dismissBoot();
    } else if (externalGameFocused) {
      // Embedded Vulkan game has direct SDL2 controller focus — do NOT click hidden UI behind it!
      state.prevButtonsByPad[pad.index] = pad.buttons.map((b) => Boolean(b && b.pressed));
      continue;
    } else if (emuActive && !state.controlCenterOpen && !state.settingsOpen && !state.hwMonOpen) {
      if (justPressed(16)) {
        toggleControlCenterSafe(true);
      } else {
        sendEmuInput(false);
      }
    } else {
      const { right, left, down, up } = readDirectInputDirections(pad);
      const activeScope = getActiveGamepadScope();

      if (activeScope) {
        // Inside any Modal or Control Center: full 2D spatial console navigation!
        const focused = ensureScopeFocus(activeScope);

        // Right Stick Y smoothly scrolls modal content
        const ry = pad.axes[3] || 0;
        if (Math.abs(ry) > 0.25) {
          const scrollTarget = activeScope.querySelector('.settings-content, .modal-body, .cc-body') || activeScope;
          scrollTarget.scrollTop += ry * 14;
        }

        if ((left || right || up || down) && now - state.lastPadMove > 165) {
          let handledInline = false;
          if ((left || right) && focused && (focused.tagName === 'SELECT' || (focused.tagName === 'INPUT' && focused.type === 'range'))) {
            handledInline = adjustFocusedControl(focused, right ? 1 : -1);
          }
          if (!handledInline) {
            const dir = up ? 'up' : down ? 'down' : left ? 'left' : 'right';
            moveGamepadFocusSpatial(activeScope, dir);
          }
          state.lastPadMove = now;
        }

        if (justPressed(confirmIdx) && focused) {
          activateFocusedControl(focused);
        }
        if (justPressed(cancelIdx)) {
          clearGamepadFocus();
          if (state.controlCenterOpen) setControlCenter(false);
          else closeAllModals();
        }
        if (state.settingsOpen) {
          if (justPressed(4)) cycleSettingsCategory(-1);
          if (justPressed(5)) cycleSettingsCategory(1);
        }
        if (justPressed(16)) {
          toggleControlCenterSafe();
        }
      } else {
        // Home Hub navigation: Top Bar <-> Game Strip (incl. Utility Tiles) <-> Game Hub / Welcome Hub <-> Media Tab
        if (state.activeTab === 'media' && state.homeFocusZone !== 'topbar') {
          state.homeFocusZone = 'media';
        } else if (state.activeTab === 'games' && state.homeFocusZone === 'media') {
          state.homeFocusZone = 'strip';
        } else if (state.activeTab === 'games' && state.hubScrolled && state.homeFocusZone === 'strip' && getActiveGame()) {
          state.homeFocusZone = 'hub';
        }

        const topBarEl = document.querySelector('.top-bar');
        const gameHubScope = getActiveGame() ? $('game-hero-wrap') : $('welcome-hub');

        if (state.homeFocusZone === 'topbar') {
          const focused = ensureScopeFocus(topBarEl);
          if ((left || right || up || down) && now - state.lastPadMove > 165) {
            if (left || right) {
              moveGamepadFocusSpatial(topBarEl, right ? 'right' : 'left', true);
            } else if (down) {
              clearGamepadFocus();
              state.homeFocusZone = state.activeTab === 'media' ? 'media' : 'strip';
              if (state.homeFocusZone === 'media') ensureScopeFocus($('view-media'));
              window.ps5Audio.playMove();
            }
            state.lastPadMove = now;
          }
          if (justPressed(confirmIdx) && focused) {
            activateFocusedControl(focused);
          }
          if (justPressed(cancelIdx)) {
            clearGamepadFocus();
            state.homeFocusZone = state.activeTab === 'media' ? 'media' : 'strip';
            if (state.homeFocusZone === 'media') ensureScopeFocus($('view-media'));
            window.ps5Audio.playBack();
          }
        } else if (state.homeFocusZone === 'hub' && state.activeTab === 'games') {
          const focused = ensureScopeFocus(gameHubScope);
          if ((left || right || up || down) && now - state.lastPadMove > 165) {
            const dir = up ? 'up' : down ? 'down' : left ? 'left' : 'right';
            const moved = moveGamepadFocusSpatial(gameHubScope, dir, false);
            if (!moved && up) {
              // Top row of Hub -> return to Game Strip
              clearGamepadFocus();
              setHubScrolled(false);
              state.homeFocusZone = 'strip';
            }
            state.lastPadMove = now;
          }
          if (justPressed(confirmIdx) && focused) {
            activateFocusedControl(focused);
          }
          if (justPressed(cancelIdx)) {
            clearGamepadFocus();
            setHubScrolled(false);
            state.homeFocusZone = 'strip';
            window.ps5Audio.playBack();
          }
        } else if (state.homeFocusZone === 'media' && state.activeTab === 'media') {
          const mediaScope = $('view-media');
          const focused = ensureScopeFocus(mediaScope);
          if ((left || right || up || down) && now - state.lastPadMove > 165) {
            const dir = up ? 'up' : down ? 'down' : left ? 'left' : 'right';
            const moved = moveGamepadFocusSpatial(mediaScope, dir, false);
            if (!moved && up) {
              state.homeFocusZone = 'topbar';
              setGamepadFocus($('tab-media'));
              window.ps5Audio.playMove();
            }
            state.lastPadMove = now;
          }
          if (justPressed(confirmIdx) && focused) {
            activateFocusedControl(focused);
          }
          if (justPressed(cancelIdx)) {
            switchTab('games');
          }
        } else {
          // Default: 'strip' zone (Game Strip + Utility Tiles: PCS5, Galeria, Biblioteca)
          clearGamepadFocus();
          if ((right || left) && now - state.lastPadMove > 175) {
            selectSlot(state.selectedSlot + (right ? 1 : -1));
            state.lastPadMove = now;
          }
          if (down && now - state.lastPadMove > 175) {
            if (getActiveGame()) {
              setHubScrolled(true);
              state.homeFocusZone = 'hub';
              setTimeout(() => setGamepadFocus($('btn-play')), 40);
            } else if (state.selectedSlot === 0) {
              state.homeFocusZone = 'hub';
              ensureScopeFocus($('welcome-hub'));
              window.ps5Audio.playMove();
            }
            state.lastPadMove = now;
          }
          if (up && now - state.lastPadMove > 175) {
            state.homeFocusZone = 'topbar';
            setGamepadFocus($('tab-games'));
            window.ps5Audio.playMove();
            state.lastPadMove = now;
          }
          if (justPressed(confirmIdx)) {
            activateSelectedStripTile();
          }
          if (justPressed(cancelIdx)) {
            if (state.hubScrolled) setHubScrolled(false);
            else closeAllModals();
          }
        }

        // Global Home shortcuts (available from any Home zone)
        if (justPressed(2) && state.activeTab === 'games') toggleFavorite();
        if (justPressed(3)) {
          openLibrary();
          setTimeout(() => ensureScopeFocus($('modal-library')), 60);
        }
        if (justPressed(4)) switchTab('games');
        if (justPressed(5)) switchTab('media');
        if (justPressed(8) || justPressed(16)) {
          toggleControlCenterSafe();
        }
        if (justPressed(9)) {
          openSettings('interface');
          setTimeout(() => ensureScopeFocus($('modal-settings')), 60);
        }
      }
    }

    state.prevButtonsByPad[pad.index] = pad.buttons.map((b) => Boolean(b && b.pressed));
  }
}
requestAnimationFrame(pollGamepad);

loadAll()
  .then(() => api('/api/emu/status').catch(() => null))
  .then((st) => {
    if (st && st.running && st.mode !== 'pcsx2-native' && st.mode !== 'rpcs3-native' && !emuActive) {
      startEmuViewport(st.title || st.serial || 'PCS5');
    }
  })
  .catch((err) => showToast(`Falha ao carregar: ${err.message}`, 5000));

// ==========================================================================
// 1. Live PS5 Trophy Pop-ups (RetroAchievements)
// ==========================================================================
const trophyQueue = [];
let trophyShowing = false;

function showNextTrophyPopup() {
  if (trophyShowing || trophyQueue.length === 0) return;
  const t = trophyQueue.shift();
  const el = $('ps5-trophy-popup');
  if (!el || !t) return;
  trophyShowing = true;

  const tier = (t.tier || 'gold').toLowerCase();
  const tierPt = tier === 'platinum' ? 'PLATINA' : tier === 'gold' ? 'OURO' : tier === 'silver' ? 'PRATA' : 'BRONZE';
  el.classList.remove('tier-bronze', 'tier-silver', 'tier-gold', 'tier-platinum');
  el.classList.add(`tier-${tier}`);

  const iconEl = $('trophy-pop-icon');
  if (iconEl) {
    if (t.badgeUrl) {
      iconEl.style.backgroundImage = `url('${t.badgeUrl}')`;
      iconEl.textContent = '';
    } else {
      iconEl.style.backgroundImage = '';
      iconEl.textContent = tier === 'platinum' ? '👑' : '🏆';
    }
  }
  setElText('trophy-pop-eyebrow', `TROFÉU DESBLOQUEADO • ${tierPt}`);
  setElText('trophy-pop-title', t.title || 'Conquista RetroAchievements');
  setElText('trophy-pop-sub', `${t.gameTitle || 'PlayStation 2'} • +${t.points || 10} pts`);

  window.ps5Audio.playTrophyUnlock(tier);
  el.classList.add('show');
  setTimeout(() => {
    el.classList.remove('show');
    setTimeout(() => {
      trophyShowing = false;
      showNextTrophyPopup();
    }, 450);
  }, 4600);
}

setInterval(async () => {
  if (!state.config || !state.config.raUsername || state.config.trophyPopupsEnabled === false) return;
  try {
    const res = await api('/api/trophies/poll');
    if (res && Array.isArray(res.items) && res.items.length > 0) {
      trophyQueue.push(...res.items);
      showNextTrophyPopup();
    }
  } catch {}
}, 4000);

onEl('btn-test-trophy', 'click', async () => {
  const g = getActiveGame();
  await api('/api/trophies/test', {
    method: 'POST',
    body: JSON.stringify({ gameTitle: (g && g.title) || 'PCS5 PlayStation 2', tier: 'gold' }),
  });
  const res = await api('/api/trophies/poll').catch(() => null);
  if (res && res.items && res.items.length > 0) {
    trophyQueue.push(...res.items);
    showNextTrophyPopup();
  }
});

onEl('cfg-trophy-popups', 'change', async (e) => {
  await saveConfigPatch({ trophyPopupsEnabled: e.target.checked });
  showToast(e.target.checked ? 'Pop-ups de Troféu PS5 ativados' : 'Pop-ups de Troféu PS5 desativados');
});

// ==========================================================================
// 2. Discord Rich Presence Toggle & Status
// ==========================================================================
onEl('cfg-discord-rpc', 'change', async (e) => {
  await saveConfigPatch({ discordRpcEnabled: e.target.checked });
  refreshDiscordStatus();
  showToast(e.target.checked ? 'Discord Rich Presence ativado' : 'Discord Rich Presence desativado');
});

async function refreshDiscordStatus() {
  try {
    const st = await api('/api/discord/status');
    const lbl = $('discord-rpc-status');
    if (!lbl) return;
    if (!st.enabled) {
      lbl.textContent = 'Desativado pelo usuário.';
    } else if (st.connected) {
      lbl.textContent = `✅ Conectado ao Discord • ${st.details} — ${st.state}`;
    } else {
      lbl.textContent = 'Aguardando Discord aberto no PC (conecta automaticamente ao iniciar jogo).';
    }
  } catch {}
}
setInterval(() => {
  if (state.settingsOpen || state.profileOpen) refreshDiscordStatus();
}, 10000);
refreshDiscordStatus();

// ==========================================================================
// 3. 30-Second Clip Recorder (Botão Create / F8)
// ==========================================================================
onEl('cfg-clip-recorder', 'change', async (e) => {
  await saveConfigPatch({ clipRecorderEnabled: e.target.checked });
  showToast(e.target.checked ? 'Gravação automática de clipes 30s ativada' : 'Gravação automática de clipes desativada');
});

window.__pcs5OnClipSaved = (res) => {
  if (res && res.ok) {
    window.ps5Audio.playNotification();
    showToast(`🎬 Clipe salvo (${res.durationSec}s • ${res.sizeMB} MB) na Galeria de Mídia!`, 4200);
  } else if (res && res.error) {
    showToast(res.error, 4000);
  }
};

onEl('cc-btn-save-clip', 'click', async () => {
  const btn = $('cc-btn-save-clip');
  if (btn) btn.disabled = true;
  showToast('🎬 Salvando clipe dos últimos 30 segundos em MP4...');
  try {
    const res = await api('/api/clips/save', { method: 'POST' });
    window.__pcs5OnClipSaved(res);
  } catch (err) {
    showToast(`Falha ao gravar clipe: ${err.message}`);
  } finally {
    if (btn) btn.disabled = false;
  }
});

// ==========================================================================
// 4. Per-Game 60 FPS Patches, HD Texture Packs, Theme Audio & Preview Video
// ==========================================================================
onEl('gopt-download-60fps', 'click', async () => {
  const g = state.gameOptionsTarget;
  if (!g || !g.serial) return;
  showToast(`⚡ Baixando e ativando patch 60 FPS para ${g.title}...`);
  try {
    const res = await api('/api/game/patch-60fps', {
      method: 'POST',
      body: JSON.stringify({ serial: g.serial, title: g.title }),
    });
    if (res.ok) {
      setElVal('gopt-pnach', res.content || '');
      setElText('gopt-pnach-status', `✅ Patch 60 FPS ativo (${res.source}) • Cheats & Widescreen habilitados`);
      window.ps5Audio.playConfirm();
      showToast(`⚡ Patch 60 FPS + Widescreen ativado para ${g.title}!`, 4000);
    }
  } catch (err) {
    showToast(`Erro ao baixar patch 60 FPS: ${err.message}`);
  }
});

onEl('gopt-install-textures', 'click', async () => {
  const g = state.gameOptionsTarget;
  if (!g || !g.serial) return;
  try {
    const res = await api('/api/game/textures/install', {
      method: 'POST',
      body: JSON.stringify({ serial: g.serial }),
    });
    if (res.cancelled) return;
    if (res.ok) {
      setElText('gopt-textures-status', `✅ ${res.extractedCount} texturas HD instaladas em textures/${res.serial}/replacements`);
      window.ps5Audio.playConfirm();
      showToast(`📦 ${res.extractedCount} texturas HD instaladas e ativadas!`, 4200);
    } else if (res.error) {
      showToast(res.error);
    }
  } catch (err) {
    showToast(`Erro ao instalar texturas HD: ${err.message}`);
  }
});

onEl('gopt-open-textures', 'click', async () => {
  const g = state.gameOptionsTarget;
  if (!g || !g.serial) return;
  await api('/api/game/textures/open', { method: 'POST', body: JSON.stringify({ serial: g.serial }) });
  showToast(`Pasta textures/${g.serial}/replacements aberta (carregamento HD ativado).`);
});

onEl('gopt-pick-theme-audio', 'click', async () => {
  const g = state.gameOptionsTarget;
  if (!g) return;
  const res = await api('/api/browse', { method: 'POST', body: JSON.stringify({ mode: 'audio' }) });
  if (res.path) {
    await api('/api/game/override', { method: 'POST', body: JSON.stringify({ key: g.path || g.id, override: { themeAudio: res.path } }) });
    setElText('gopt-theme-audio-label', res.path.split('\\').pop());
    await loadAll();
    showToast('🎵 Música tema do Game Hub aplicada!');
  }
});

onEl('gopt-clear-theme-audio', 'click', async () => {
  const g = state.gameOptionsTarget;
  if (!g) return;
  await api('/api/game/override', { method: 'POST', body: JSON.stringify({ key: g.path || g.id, override: { themeAudio: '' } }) });
  setElText('gopt-theme-audio-label', 'Nenhuma música tema selecionada (toca ao parar no jogo)');
  await loadAll();
  showToast('Música tema removida');
});

onEl('gopt-pick-preview-video', 'click', async () => {
  const g = state.gameOptionsTarget;
  if (!g) return;
  const res = await api('/api/browse', { method: 'POST', body: JSON.stringify({ mode: 'video' }) });
  if (res.path) {
    await api('/api/game/override', { method: 'POST', body: JSON.stringify({ key: g.path || g.id, override: { previewVideo: res.path } }) });
    setElText('gopt-preview-video-label', res.path.split('\\').pop());
    await loadAll();
    showToast('🎥 Vídeo de fundo do Game Hub aplicado!');
  }
});

onEl('gopt-clear-preview-video', 'click', async () => {
  const g = state.gameOptionsTarget;
  if (!g) return;
  await api('/api/game/override', { method: 'POST', body: JSON.stringify({ key: g.path || g.id, override: { previewVideo: '' } }) });
  setElText('gopt-preview-video-label', 'Nenhum vídeo de fundo selecionado (loop no Game Hub)');
  await loadAll();
  showToast('Vídeo de fundo removido');
});

// ==========================================================================
// 5. Game Hub Per-Game Theme Music + Background Video Preview (PS5 Dwell)
// ==========================================================================
let hubPreviewTimer = null;
let currentPreviewVideoUrl = '';
let currentThemeAudioUrl = '';

function stopGameHubPreview() {
  if (hubPreviewTimer) {
    clearTimeout(hubPreviewTimer);
    hubPreviewTimer = null;
  }
  const vid = $('backdrop-video');
  const hasCustomVideoWp = Boolean(vid && vid.dataset.customWp === '1' && state.config?.customization?.bgMode === 'custom');
  if (vid && !hasCustomVideoWp) {
    vid.classList.remove('visible');
    try { vid.pause(); } catch {}
    if (currentPreviewVideoUrl) {
      vid.removeAttribute('src');
      vid.load();
      currentPreviewVideoUrl = '';
    }
  }
  const aud = $('game-theme-audio');
  if (aud) {
    try { aud.pause(); } catch {}
    if (currentThemeAudioUrl) {
      aud.removeAttribute('src');
      aud.load();
      currentThemeAudioUrl = '';
    }
  }
}

function scheduleGameHubPreview(game) {
  if (hubPreviewTimer) {
    clearTimeout(hubPreviewTimer);
    hubPreviewTimer = null;
  }
  if (!game || (!game.previewVideoUrl && !game.themeAudioUrl)) {
    stopGameHubPreview();
    return;
  }
  hubPreviewTimer = setTimeout(() => {
    if (externalGameRunning || emuActive) return;

    const vid = $('backdrop-video');
    const hasCustomVideoWp = Boolean(state.config?.customization?.bgMode === 'custom' && isVideoWallpaperPath(state.config?.customization?.customWallpaper));
    if (vid && !hasCustomVideoWp) {
      if (game.previewVideoUrl) {
        if (currentPreviewVideoUrl !== game.previewVideoUrl) {
          currentPreviewVideoUrl = game.previewVideoUrl;
          vid.src = game.previewVideoUrl;
        }
        vid.play().then(() => vid.classList.add('visible')).catch(() => {});
      } else {
        vid.classList.remove('visible');
        try { vid.pause(); } catch {}
      }
    }

    const aud = $('game-theme-audio');
    if (aud) {
      if (game.themeAudioUrl && (!state.config || state.config.uiAudio !== false)) {
        const vol = Math.max(0, Math.min(1, ((state.config?.customization?.ambientVolume ?? 100) / 100) * 0.65));
        aud.volume = vol;
        if (currentThemeAudioUrl !== game.themeAudioUrl) {
          currentThemeAudioUrl = game.themeAudioUrl;
          aud.src = game.themeAudioUrl;
        }
        window.ps5Audio.stopAmbient();
        aud.play().catch(() => {});
      } else {
        try { aud.pause(); } catch {}
        currentThemeAudioUrl = '';
      }
    }
  }, 600);
}

// ==========================================================================
// 6. Discord x PS5 3-Column Profile Studio (Live Preview + Particle Effects)
// ==========================================================================
let lastProfileData = null;
let profTagsDraft = [];
let profEffectAnimId = null;
let profEffectParticles = [];
let profCurrentEffect = 'none';

const PROF_PRESETS = {
  ps5: { primaryColor: '#111626', accentColor: '#58c4ff', avatarDecoration: 'ps5-ring', nameStyle: 'neon', profileEffect: 'ps5-dust' },
  sakura: { primaryColor: '#240c1a', accentColor: '#f472b6', avatarDecoration: 'sakura', nameStyle: 'sakura', profileEffect: 'sakura' },
  crimson: { primaryColor: '#220910', accentColor: '#f43f5e', avatarDecoration: 'cyber-flame', nameStyle: 'bold-tech', profileEffect: 'sakura' },
  violet: { primaryColor: '#170d2b', accentColor: '#a855f7', avatarDecoration: 'glitch', nameStyle: 'cyber', profileEffect: 'cyber-rain' },
  gold: { primaryColor: '#1b140a', accentColor: '#facc15', avatarDecoration: 'gold-aura', nameStyle: 'gold', profileEffect: 'ps5-dust', nameplate: 'gold-foil', cardStyle: 'glass' },
  emerald: { primaryColor: '#071d15', accentColor: '#34d399', avatarDecoration: 'emerald-plasma', nameStyle: 'cyber', profileEffect: 'matrix', nameplate: 'cyber-grid', cardStyle: 'neon-border' },
  frost: { primaryColor: '#0a1826', accentColor: '#7dd3fc', avatarDecoration: 'frost-crystal', nameStyle: 'ice', profileEffect: 'snow', nameplate: 'ps5-wave', cardStyle: 'glass' },
  sunset: { primaryColor: '#210e24', accentColor: '#fb923c', avatarDecoration: 'holographic', nameStyle: 'rainbow', profileEffect: 'aurora', nameplate: 'sakura-bloom', cardStyle: 'neon-border' },
};

let profLinksDraft = [];
let profCurrentBannerImage = '';

function stopProfileEffectCanvas() {
  if (profEffectAnimId) {
    cancelAnimationFrame(profEffectAnimId);
    profEffectAnimId = null;
  }
}

function startProfileEffectCanvas(effectName) {
  profCurrentEffect = effectName || 'none';
  stopProfileEffectCanvas();
  const canvas = $('prof-effect-canvas');
  if (!canvas) return;
  const ctx = canvas.getContext('2d');
  if (!ctx) return;

  const resize = () => {
    const r = canvas.getBoundingClientRect();
    canvas.width = Math.max(200, Math.floor(r.width));
    canvas.height = Math.max(200, Math.floor(r.height));
  };
  resize();

  if (profCurrentEffect === 'none') {
    ctx.clearRect(0, 0, canvas.width, canvas.height);
    return;
  }

  const count = profCurrentEffect === 'sakura' ? 22 : profCurrentEffect === 'cyber-rain' || profCurrentEffect === 'matrix' ? 30 : profCurrentEffect === 'aurora' ? 4 : 32;
  profEffectParticles = Array.from({ length: count }, (_, idx) => ({
    x: Math.random() * canvas.width,
    y: Math.random() * canvas.height,
    vx: profCurrentEffect === 'sakura' ? (Math.random() - 0.35) * 0.9 : profCurrentEffect === 'snow' ? (Math.random() - 0.5) * 0.45 : (Math.random() - 0.5) * 0.35,
    vy: (profCurrentEffect === 'cyber-rain' || profCurrentEffect === 'matrix')
      ? 2.2 + Math.random() * 2.5
      : (profCurrentEffect === 'sakura' || profCurrentEffect === 'snow')
        ? 0.65 + Math.random() * 1.15
        : -(0.35 + Math.random() * 0.85),
    size: profCurrentEffect === 'sakura' ? 4 + Math.random() * 5 : profCurrentEffect === 'snow' ? 1.8 + Math.random() * 3 : 1.5 + Math.random() * 2.8,
    rot: Math.random() * Math.PI * 2,
    vrot: (Math.random() - 0.5) * 0.05,
    alpha: 0.35 + Math.random() * 0.55,
    phase: idx * 1.4 + Math.random() * Math.PI,
    glyph: String.fromCharCode(0x30A0 + Math.floor(Math.random() * 64)),
  }));

  let frameT = 0;
  const tick = () => {
    if (!state.profileOpen || profCurrentEffect === 'none') {
      stopProfileEffectCanvas();
      return;
    }
    frameT += 0.018;
    const r = canvas.getBoundingClientRect();
    if (r.width > 100 && (Math.abs(canvas.width - r.width) > 4 || Math.abs(canvas.height - r.height) > 4)) {
      canvas.width = Math.floor(r.width);
      canvas.height = Math.floor(r.height);
    }
    ctx.clearRect(0, 0, canvas.width, canvas.height);

    if (profCurrentEffect === 'aurora') {
      for (let i = 0; i < profEffectParticles.length; i++) {
        const p = profEffectParticles[i];
        const y = (canvas.height * 0.22) + i * 55 + Math.sin(frameT + p.phase) * 26;
        const grad = ctx.createLinearGradient(0, y - 40, canvas.width, y + 40);
        grad.addColorStop(0, 'rgba(56, 189, 248, 0)');
        grad.addColorStop(0.35, i % 2 === 0 ? 'rgba(56, 189, 248, 0.16)' : 'rgba(168, 85, 247, 0.15)');
        grad.addColorStop(0.68, i % 2 === 0 ? 'rgba(52, 211, 153, 0.14)' : 'rgba(244, 114, 182, 0.14)');
        grad.addColorStop(1, 'rgba(56, 189, 248, 0)');
        ctx.fillStyle = grad;
        ctx.beginPath();
        ctx.moveTo(0, y);
        for (let x = 0; x <= canvas.width; x += 40) {
          ctx.lineTo(x, y + Math.sin(x * 0.012 + frameT * 1.4 + p.phase) * 18);
        }
        ctx.lineTo(canvas.width, y + 70);
        ctx.lineTo(0, y + 70);
        ctx.closePath();
        ctx.fill();
      }
      profEffectAnimId = requestAnimationFrame(tick);
      return;
    }

    for (const pt of profEffectParticles) {
      pt.x += pt.vx + (profCurrentEffect === 'embers' ? Math.sin(frameT * 2 + pt.phase) * 0.45 : 0);
      pt.y += pt.vy;
      pt.rot += pt.vrot;
      if (pt.y > canvas.height + 14) { pt.y = -10; pt.x = Math.random() * canvas.width; }
      if (pt.y < -14) { pt.y = canvas.height + 10; pt.x = Math.random() * canvas.width; }
      if (pt.x > canvas.width + 14) pt.x = -10;
      if (pt.x < -14) pt.x = canvas.width + 10;

      ctx.save();
      ctx.globalAlpha = profCurrentEffect === 'stars' ? pt.alpha * (0.55 + 0.45 * Math.sin(frameT * 3 + pt.phase)) : pt.alpha;
      ctx.translate(pt.x, pt.y);
      ctx.rotate(profCurrentEffect === 'matrix' || profCurrentEffect === 'cyber-rain' ? 0 : pt.rot);
      if (profCurrentEffect === 'sakura') {
        ctx.fillStyle = '#f9a8d4';
        ctx.beginPath();
        ctx.ellipse(0, 0, pt.size, pt.size * 0.52, 0, 0, Math.PI * 2);
        ctx.fill();
      } else if (profCurrentEffect === 'cyber-rain') {
        ctx.fillStyle = '#38bdf8';
        ctx.fillRect(0, 0, 1.5, pt.size * 4.5);
      } else if (profCurrentEffect === 'matrix') {
        ctx.fillStyle = '#34d399';
        ctx.font = '11px Consolas, monospace';
        ctx.fillText(pt.glyph, 0, 0);
      } else if (profCurrentEffect === 'embers') {
        ctx.fillStyle = pt.size > 3 ? '#fb923c' : '#facc15';
        ctx.shadowColor = '#f97316';
        ctx.shadowBlur = 8;
        ctx.beginPath();
        ctx.arc(0, 0, pt.size * 0.85, 0, Math.PI * 2);
        ctx.fill();
      } else if (profCurrentEffect === 'snow') {
        ctx.fillStyle = '#f0f9ff';
        ctx.beginPath();
        ctx.arc(0, 0, pt.size * 0.85, 0, Math.PI * 2);
        ctx.fill();
      } else if (profCurrentEffect === 'stars') {
        ctx.fillStyle = '#e0f2fe';
        ctx.beginPath();
        ctx.arc(0, 0, pt.size, 0, Math.PI * 2);
        ctx.fill();
      } else {
        ctx.fillStyle = '#fde68a';
        ctx.beginPath();
        ctx.arc(0, 0, pt.size, 0, Math.PI * 2);
        ctx.fill();
      }
      ctx.restore();
    }
    profEffectAnimId = requestAnimationFrame(tick);
  };
  profEffectAnimId = requestAnimationFrame(tick);
}

function renderProfileBannerLive(bannerPath, primaryColor, accentColor) {
  const bannerEl = $('prof-banner');
  const vidEl = $('prof-banner-video');
  if (!bannerEl) return;
  const raw = String(bannerPath || '').trim();
  if (raw && isVideoWallpaperPath(raw) && vidEl) {
    const url = resolveWallpaperUrl(raw);
    bannerEl.style.backgroundImage = '';
    bannerEl.style.background = '#050812';
    if (vidEl.dataset.src !== url) {
      vidEl.dataset.src = url;
      vidEl.src = url;
    }
    vidEl.classList.remove('hidden');
    vidEl.play().catch(() => {});
  } else {
    if (vidEl) {
      vidEl.classList.add('hidden');
      try { vidEl.pause(); } catch {}
      vidEl.removeAttribute('src');
      vidEl.dataset.src = '';
    }
    if (raw) {
      bannerEl.style.background = '';
      bannerEl.style.backgroundImage = `url('${resolveWallpaperUrl(raw)}')`;
      bannerEl.style.backgroundSize = 'cover';
      bannerEl.style.backgroundPosition = 'center';
    } else {
      bannerEl.style.backgroundImage = '';
      bannerEl.style.background = `linear-gradient(135deg, ${primaryColor || '#003791'} 0%, ${accentColor || '#38bdf8'} 100%)`;
    }
  }
}

function renderProfileLinksUI(links) {
  const safeLinks = Array.isArray(links) ? links : [];
  const editList = $('prof-edit-links-list');
  if (editList) {
    editList.innerHTML = '';
    for (let i = 0; i < safeLinks.length; i++) {
      const lk = safeLinks[i];
      const row = document.createElement('div');
      row.className = 'dprof-edit-link-row';
      row.innerHTML = `<span style="overflow:hidden; text-overflow:ellipsis; white-space:nowrap;">🔗 ${escapeHtml(lk.label || lk.url)}</span><button type="button" class="dprof-link-del" title="Remover">×</button>`;
      row.querySelector('button')?.addEventListener('click', async () => {
        profLinksDraft = profLinksDraft.filter((_, idx) => idx !== i);
        renderProfileLinksUI(profLinksDraft);
        await api('/api/profile', { method: 'POST', body: JSON.stringify({ socialLinks: profLinksDraft }) });
      });
      editList.appendChild(row);
    }
  }

  const cardBox = $('prof-links-box');
  const cardLinks = $('prof-card-links');
  if (cardBox && cardLinks) {
    cardLinks.innerHTML = '';
    cardBox.classList.toggle('hidden', safeLinks.length === 0);
    for (const lk of safeLinks) {
      const a = document.createElement('a');
      a.className = 'dprof-social-pill';
      a.href = lk.url;
      a.target = '_blank';
      a.rel = 'noopener noreferrer';
      a.innerHTML = `<span>🔗 ${escapeHtml(lk.label || lk.url)}</span><span style="opacity:0.6;">↗</span>`;
      cardLinks.appendChild(a);
    }
  }
}

function renderProfileBadgesLive(dataBadges, customBadge) {
  const badgesEl = $('prof-badges');
  if (!badgesEl) return;
  badgesEl.innerHTML = '';
  if (customBadge && customBadge.trim()) {
    const cPill = document.createElement('span');
    cPill.className = 'profile-badge-pill profile-badge-custom';
    cPill.textContent = customBadge.trim();
    badgesEl.appendChild(cPill);
  }
  for (const b of (dataBadges || [])) {
    const pill = document.createElement('span');
    pill.className = 'profile-badge-pill';
    pill.title = b.desc || b.label;
    pill.textContent = `${b.icon} ${b.label}`;
    badgesEl.appendChild(pill);
  }
}

function applyProfileLiveVisuals(p) {
  const shell = $('dprof-shell');
  if (shell) {
    shell.style.setProperty('--prof-primary', p.primaryColor || '#111626');
    shell.style.setProperty('--prof-accent', p.accentColor || '#58c4ff');
  }

  const cardEl = $('dprof-card');
  if (cardEl) {
    cardEl.className = `dprof-card card-style-${p.cardStyle || 'glass'}`;
  }

  const npEl = $('prof-nameplate-strip');
  if (npEl) {
    npEl.className = 'dprof-nameplate-strip';
    if (p.nameplate && p.nameplate !== 'none') {
      npEl.classList.add(`np-${p.nameplate}`);
    }
  }

  renderProfileBannerLive(profCurrentBannerImage, p.primaryColor, p.accentColor);

  const decoEl = $('prof-avatar-deco');
  if (decoEl) {
    decoEl.className = 'dprof-avatar-deco';
    if (p.avatarDecoration && p.avatarDecoration !== 'none') {
      decoEl.classList.add(`deco-${p.avatarDecoration}`);
    }
  }

  const nameEl = $('prof-name');
  if (nameEl) {
    nameEl.textContent = p.displayName || 'AN0N';
    nameEl.className = 'dprof-display-name';
    if (p.nameStyle && p.nameStyle !== 'default') {
      nameEl.classList.add(`name-${p.nameStyle}`);
    }
  }

  setElText('prof-handle', p.handle || 'an0n.ps2');
  const pronounsVal = (p.pronouns || '').trim();
  setElText('prof-pronouns', pronounsVal);
  const sepEl = $('prof-pronouns-sep');
  if (sepEl) sepEl.style.display = pronounsVal ? '' : 'none';

  const clanEl = $('prof-clan-pill');
  if (clanEl) {
    const clan = (p.clanTag || '').trim();
    const icon = (p.clanIcon || '💎').trim();
    clanEl.textContent = `${icon} ${clan || 'PCS5'}`;
    clanEl.style.display = clan ? '' : 'none';
  }
  setElText('prof-bio', p.bio || 'Sem bio definida ainda.');
  const bubbleText = (lastProfileData && lastProfileData.runningNow)
    ? `🎮 ${lastProfileData.activeTitle}`
    : (p.customStatus || 'Online no PCS5');
  setElText('prof-custom-status', bubbleText);
  const bubbleEl = $('prof-thought-bubble');
  if (bubbleEl) bubbleEl.style.display = bubbleText ? '' : 'none';

  const dotEl = $('prof-status-dot');
  if (dotEl) {
    const mode = (lastProfileData && lastProfileData.runningNow) ? 'playing' : (p.statusMode || 'online');
    dotEl.className = `profile-status-dot ${mode}`;
  }

  renderProfileBadgesLive(lastProfileData ? lastProfileData.badges : [], p.customBadge || '');
  startProfileEffectCanvas(p.profileEffect || 'none');
}

function renderFavoriteGameWidget(favId, favNote, favTags) {
  const sel = $('prof-fav-game-select');
  const games = state.games || [];
  if (sel) {
    sel.innerHTML = `<option value="">— Escolher jogo —</option>`;
    for (const g of games) {
      const opt = document.createElement('option');
      opt.value = g.id;
      opt.textContent = g.title;
      if (g.id === favId) opt.selected = true;
      sel.appendChild(opt);
    }
  }

  const chosen = games.find((g) => g.id === favId) || games.find((g) => !g.isBuiltinDemo) || games[0];
  const cov = $('prof-fav-cover');
  if (cov) {
    if (chosen && chosen.coverUrl) {
      cov.style.backgroundImage = `url('${chosen.coverUrl}')`;
    } else {
      cov.style.backgroundImage = '';
    }
  }
  setElText('prof-fav-title', chosen ? chosen.title : 'Nenhum jogo na biblioteca');
  setElVal('prof-fav-note', favNote || 'Obra-prima do PlayStation 2');

  const tagsEl = $('prof-fav-tags');
  if (tagsEl) {
    tagsEl.innerHTML = '';
    for (const tag of (favTags || [])) {
      const chip = document.createElement('span');
      chip.className = 'dprof-tag-chip';
      chip.title = 'Clique para remover tag';
      chip.innerHTML = `<span>${escapeHtml(tag)}</span><span style="opacity:0.65;">×</span>`;
      chip.addEventListener('click', async () => {
        profTagsDraft = profTagsDraft.filter((t) => t !== tag);
        renderFavoriteGameWidget($('prof-fav-game-select')?.value || favId, $('prof-fav-note')?.value || favNote, profTagsDraft);
        await api('/api/profile', { method: 'POST', body: JSON.stringify({ favoriteGameTags: profTagsDraft }) });
      });
      tagsEl.appendChild(chip);
    }
  }
}

function renderProfileFavoritesTab() {
  const grid = $('prof-favs-grid');
  if (!grid) return;
  const favs = (state.games || []).filter((g) => g.favorite);
  grid.innerHTML = '';
  if (favs.length === 0) {
    grid.innerHTML = `<div style="grid-column:1 / -1; color:var(--ps5-muted); font-size:13px;">Nenhum jogo favoritado ainda. Aperte ★ em qualquer jogo na tela inicial!</div>`;
    return;
  }
  for (const g of favs) {
    const card = document.createElement('div');
    card.className = 'dprof-fav-mini';
    card.innerHTML = `
      <div style="height:105px; border-radius:8px; background:${g.coverUrl ? `url('${g.coverUrl}') center/cover` : 'linear-gradient(135deg,#1e293b,#0f172a)'};"></div>
      <strong style="font-size:12.5px; white-space:nowrap; overflow:hidden; text-overflow:ellipsis;">${escapeHtml(g.title)}</strong>
      <button class="btn-pill" style="height:28px; font-size:11.5px;">▶ Jogar</button>
    `;
    card.querySelector('button')?.addEventListener('click', () => {
      const idx = state.games.findIndex((x) => x.id === g.id);
      if (idx >= 0) state.selectedSlot = idx + 1;
      closeAllModals();
      renderCarousel();
      renderHero();
      launchSelectedGame('default');
    });
    grid.appendChild(card);
  }
}

async function openProfileModal() {
  closeAllModals(true);
  state.profileOpen = true;
  $('modal-profile')?.classList.add('open');
  $('overlay-backdrop')?.classList.add('open');
  window.ps5Audio.playConfirm();
  await refreshProfileModal();
  setTimeout(() => ensureScopeFocus($('modal-profile')), 50);
}

async function refreshProfileModal() {
  try {
    const data = await api('/api/profile');
    if (!data || !data.ok) return;
    lastProfileData = data;
    const p = data.profile || {};
    profTagsDraft = Array.isArray(p.favoriteGameTags) ? [...p.favoriteGameTags] : ['Clássico 10/10', 'Rodando em 4K'];
    profLinksDraft = Array.isArray(p.socialLinks) ? p.socialLinks.map((x) => ({ label: x.label || '', url: x.url || '' })) : [];
    profCurrentBannerImage = p.bannerImage || '';

    // Fill left sidebar inputs
    setElVal('prof-edit-name', p.displayName || data.username || 'AN0N');
    setElVal('prof-edit-handle', p.handle || 'an0n.ps2');
    setElVal('prof-edit-clan-icon', p.clanIcon || '💎');
    setElVal('prof-edit-clan', p.clanTag || 'PCS5');
    setElVal('prof-edit-pronouns', p.pronouns || 'PS2 Legend');
    setElVal('prof-edit-status-mode', p.statusMode || 'online');
    setElVal('prof-edit-custom-status', p.customStatus || '');
    setElVal('prof-edit-custom-badge', p.customBadge || '');
    setElVal('prof-edit-bio', p.bio || '');
    setElVal('prof-edit-deco', p.avatarDecoration || 'ps5-ring');
    setElVal('prof-edit-nameplate', p.nameplate || 'none');
    setElVal('prof-edit-name-style', p.nameStyle || 'default');
    setElVal('prof-edit-effect', p.profileEffect || 'ps5-dust');
    setElVal('prof-edit-card-style', p.cardStyle || 'glass');
    setElVal('prof-edit-primary', p.primaryColor || '#111626');
    setElVal('prof-edit-accent', p.accentColor || '#58c4ff');
    setElVal('prof-private-note', p.privateNote || '');

    const avEl = $('prof-avatar');
    if (avEl) {
      const displayName = p.displayName || data.username || 'AN0N';
      avEl.textContent = displayName[0].toUpperCase();
      if (data.avatarImage) {
        avEl.classList.add('has-img');
        avEl.style.background = '';
        avEl.style.backgroundImage = `url('/api/cover?file=${encodeURIComponent(data.avatarImage)}')`;
      } else {
        avEl.classList.remove('has-img');
        avEl.style.backgroundImage = '';
        avEl.style.background = data.avatarGradient || 'linear-gradient(135deg, #0070d1 0%, #38bdf8 100%)';
      }
    }

    setElText('prof-member-since', p.joinedAt || 'dez. 2026');
    renderProfileLinksUI(profLinksDraft);
    applyProfileLiveVisuals(p);

    const st = data.stats || {};
    const hrs = Math.floor((st.totalMinutes || 0) / 60);
    const mins = (st.totalMinutes || 0) % 60;
    setElText('prof-stat-hours', hrs > 0 ? `${hrs}h ${mins}m` : `${mins}m`);
    setElText('prof-stat-games', String(st.gamesCount ?? 0));
    setElText('prof-stat-saves', String(st.savesCount ?? 0));
    setElText('prof-stat-clips', String(st.capturesCount ?? 0));
    setElText('prof-conn-ra', data.raUsername ? `🏆 RA: ${data.raUsername}` : '🏆 RetroAchievements (Não conectado)');

    const recEl = $('prof-recent-list');
    if (recEl) {
      recEl.innerHTML = '';
      const recents = data.recentGames || [];
      if (recents.length === 0) {
        recEl.innerHTML = `<div style="color:var(--ps5-muted); font-size:12.5px;">Nenhum jogo iniciado recentemente nesta instalação.</div>`;
      } else {
        for (const r of recents.slice(0, 6)) {
          const item = document.createElement('div');
          item.className = 'profile-recent-item';
          const when = r.lastPlayedAt ? new Date(r.lastPlayedAt).toLocaleString('pt-BR', { dateStyle: 'short', timeStyle: 'short' }) : '';
          item.innerHTML = `<span><strong>${escapeHtml(r.title)}</strong> <small style="color:var(--ps5-muted);">(${escapeHtml(r.serial || 'PS2')})</small></span><small style="color:var(--prof-accent, #58c4ff);">${escapeHtml(when)}</small>`;
          recEl.appendChild(item);
        }
      }
    }

    renderFavoriteGameWidget(p.favoriteGameId || '', p.favoriteGameNote || '', profTagsDraft);
    renderProfileFavoritesTab();
  } catch {}
}

function collectProfileDraft() {
  const pri = $('prof-edit-primary')?.value || '#111626';
  const acc = $('prof-edit-accent')?.value || '#58c4ff';
  return {
    displayName: $('prof-edit-name')?.value || 'AN0N',
    handle: $('prof-edit-handle')?.value || 'an0n.ps2',
    clanIcon: $('prof-edit-clan-icon')?.value || '💎',
    clanTag: $('prof-edit-clan')?.value || '',
    pronouns: $('prof-edit-pronouns')?.value || '',
    statusMode: $('prof-edit-status-mode')?.value || 'online',
    customStatus: $('prof-edit-custom-status')?.value || '',
    customBadge: $('prof-edit-custom-badge')?.value || '',
    bio: $('prof-edit-bio')?.value || '',
    privateNote: $('prof-private-note')?.value || '',
    avatarDecoration: $('prof-edit-deco')?.value || 'none',
    nameplate: $('prof-edit-nameplate')?.value || 'none',
    nameStyle: $('prof-edit-name-style')?.value || 'default',
    cardStyle: $('prof-edit-card-style')?.value || 'glass',
    profileEffect: $('prof-edit-effect')?.value || 'none',
    primaryColor: pri,
    accentColor: acc,
    bannerGradient: `linear-gradient(135deg, ${pri} 0%, ${acc} 100%)`,
    socialLinks: profLinksDraft,
    favoriteGameId: $('prof-fav-game-select')?.value || '',
    favoriteGameNote: $('prof-fav-note')?.value || '',
    favoriteGameTags: profTagsDraft,
  };
}

// Instant live preview as user edits ANY field in the left sidebar!
[
  'prof-edit-name', 'prof-edit-handle', 'prof-edit-clan-icon', 'prof-edit-clan', 'prof-edit-pronouns',
  'prof-edit-status-mode', 'prof-edit-custom-status', 'prof-edit-custom-badge', 'prof-edit-bio',
  'prof-edit-deco', 'prof-edit-nameplate', 'prof-edit-name-style', 'prof-edit-card-style',
  'prof-edit-effect', 'prof-edit-primary', 'prof-edit-accent',
].forEach((id) => {
  onEl(id, 'input', () => applyProfileLiveVisuals(collectProfileDraft()));
  onEl(id, 'change', () => applyProfileLiveVisuals(collectProfileDraft()));
});

document.querySelectorAll('[data-prof-sidetab]').forEach((btn) => {
  btn.addEventListener('click', () => {
    const target = btn.dataset.profSidetab;
    document.querySelectorAll('[data-prof-sidetab]').forEach((b) => b.classList.toggle('active', b === btn));
    document.querySelectorAll('[data-prof-sidepanel]').forEach((p) => p.classList.toggle('hidden', p.dataset.profSidepanel !== target));
    window.ps5Audio.playMove();
  });
});

document.querySelectorAll('[data-prof-preset]').forEach((btn) => {
  btn.addEventListener('click', () => {
    const pr = PROF_PRESETS[btn.dataset.profPreset];
    if (!pr) return;
    setElVal('prof-edit-primary', pr.primaryColor);
    setElVal('prof-edit-accent', pr.accentColor);
    setElVal('prof-edit-deco', pr.avatarDecoration);
    setElVal('prof-edit-name-style', pr.nameStyle);
    setElVal('prof-edit-effect', pr.profileEffect);
    if (pr.nameplate) setElVal('prof-edit-nameplate', pr.nameplate);
    if (pr.cardStyle) setElVal('prof-edit-card-style', pr.cardStyle);
    applyProfileLiveVisuals(collectProfileDraft());
    window.ps5Audio.playMove();
  });
});

onEl('prof-randomize-btn', 'click', () => {
  const keys = Object.keys(PROF_PRESETS);
  const pick = PROF_PRESETS[keys[Math.floor(Math.random() * keys.length)]];
  const decos = ['ps5-ring', 'sakura', 'gold-aura', 'cyber-flame', 'glitch', 'holographic', 'emerald-plasma', 'crimson-rose', 'frost-crystal'];
  const nps = ['none', 'ps5-wave', 'sakura-bloom', 'gold-foil', 'cyber-grid', 'crimson-ember'];
  const effs = ['sakura', 'ps5-dust', 'cyber-rain', 'stars', 'embers', 'snow', 'aurora', 'matrix'];
  setElVal('prof-edit-primary', pick.primaryColor);
  setElVal('prof-edit-accent', pick.accentColor);
  setElVal('prof-edit-deco', decos[Math.floor(Math.random() * decos.length)]);
  setElVal('prof-edit-nameplate', nps[Math.floor(Math.random() * nps.length)]);
  setElVal('prof-edit-name-style', pick.nameStyle);
  setElVal('prof-edit-effect', effs[Math.floor(Math.random() * effs.length)]);
  applyProfileLiveVisuals(collectProfileDraft());
  window.ps5Audio.playConfirm();
  showToast('🎲 Combinação Nitro aleatória aplicada! Clique em Salvar se curtir.');
});

onEl('prof-add-link-btn', 'click', async () => {
  const lblEl = $('prof-link-label');
  const urlEl = $('prof-link-url');
  const rawUrl = (urlEl?.value || '').trim();
  if (!rawUrl || profLinksDraft.length >= 4) return;
  const fullUrl = /^https?:\/\//i.test(rawUrl) ? rawUrl : `https://${rawUrl}`;
  const label = (lblEl?.value || '').trim() || fullUrl.replace(/^https?:\/\//i, '').split('/')[0];
  profLinksDraft.push({ label, url: fullUrl });
  if (lblEl) lblEl.value = '';
  if (urlEl) urlEl.value = '';
  renderProfileLinksUI(profLinksDraft);
  await api('/api/profile', { method: 'POST', body: JSON.stringify({ socialLinks: profLinksDraft }) });
  window.ps5Audio.playConfirm();
});

onEl('prof-new-tag-input', 'keydown', (e) => {
  if (e.key === 'Enter') {
    e.preventDefault();
    $('prof-add-tag-btn')?.click();
  }
});

onEl('prof-clear-avatar', 'click', async () => {
  await saveCustomizationPatch({ avatarImage: '' });
  await refreshProfileModal();
  showToast('Avatar restaurado para inicial');
});

document.querySelectorAll('[data-prof-tab]').forEach((tabBtn) => {
  tabBtn.addEventListener('click', () => {
    const target = tabBtn.dataset.profTab;
    document.querySelectorAll('[data-prof-tab]').forEach((b) => b.classList.toggle('active', b === tabBtn));
    document.querySelectorAll('[data-prof-panel]').forEach((p) => p.classList.toggle('hidden', p.dataset.profPanel !== target));
    window.ps5Audio.playMove();
  });
});

onEl('close-profile', 'click', () => {
  stopProfileEffectCanvas();
  closeAllModals();
});

onEl('prof-save-btn', 'click', async () => {
  const payload = collectProfileDraft();
  await api('/api/profile', { method: 'POST', body: JSON.stringify(payload) });
  await loadAll();
  await refreshProfileModal();
  window.ps5Audio.playConfirm();
  showToast('Perfil PCS5 salvo!');
});

onEl('prof-private-note', 'change', async () => {
  await api('/api/profile', { method: 'POST', body: JSON.stringify({ privateNote: $('prof-private-note')?.value || '' }) });
});

onEl('prof-fav-game-select', 'change', async (e) => {
  const id = e.target.value;
  renderFavoriteGameWidget(id, $('prof-fav-note')?.value || '', profTagsDraft);
  await api('/api/profile', { method: 'POST', body: JSON.stringify({ favoriteGameId: id }) });
});

onEl('prof-fav-note', 'change', async () => {
  await api('/api/profile', { method: 'POST', body: JSON.stringify({ favoriteGameNote: $('prof-fav-note')?.value || '' }) });
});

onEl('prof-add-tag-btn', 'click', async () => {
  const inp = $('prof-new-tag-input');
  const val = inp ? inp.value.trim() : '';
  if (!val || profTagsDraft.length >= 6) return;
  profTagsDraft.push(val);
  inp.value = '';
  renderFavoriteGameWidget($('prof-fav-game-select')?.value || '', $('prof-fav-note')?.value || '', profTagsDraft);
  await api('/api/profile', { method: 'POST', body: JSON.stringify({ favoriteGameTags: profTagsDraft }) });
});

async function pickProfileAvatarFromModal() {
  const res = await api('/api/browse', { method: 'POST', body: JSON.stringify({ mode: 'image' }) });
  if (res.path) {
    await saveCustomizationPatch({ avatarImage: res.path });
    await refreshProfileModal();
    showToast('Avatar do perfil atualizado!');
  }
}

onEl('prof-pick-avatar', 'click', pickProfileAvatarFromModal);
onEl('prof-avatar-wrap', 'click', pickProfileAvatarFromModal);

onEl('prof-pick-banner', 'click', async () => {
  const res = await api('/api/browse', { method: 'POST', body: JSON.stringify({ mode: 'wallpaper' }) });
  if (res.path) {
    profCurrentBannerImage = res.path;
    await api('/api/profile', { method: 'POST', body: JSON.stringify({ bannerImage: res.path }) });
    await refreshProfileModal();
    showToast('Banner do perfil atualizado!');
  }
});

onEl('prof-clear-banner', 'click', async () => {
  profCurrentBannerImage = '';
  await api('/api/profile', { method: 'POST', body: JSON.stringify({ bannerImage: '' }) });
  await refreshProfileModal();
  showToast('Banner restaurado para gradiente');
});

// ==========================================================================
// 7. Cloud Sync (Google Drive / OneDrive / Custom Folder)
// ==========================================================================
async function refreshCloudSyncUI() {
  try {
    const st = await api('/api/cloud/status');
    setElText('cloud-sync-dir-label', st.cloudSyncDir || 'Nenhuma pasta de nuvem configurada ainda.');
    const pills = $('cloud-detected-pills');
    if (pills) {
      pills.innerHTML = '';
      for (const f of (st.detectedFolders || [])) {
        const b = document.createElement('button');
        b.className = 'btn-pill';
        b.style.height = '28px';
        b.style.fontSize = '11.5px';
        b.textContent = `☁ Usar ${f.label}`;
        b.addEventListener('click', async () => {
          await saveConfigPatch({ cloudSyncDir: f.path });
          setElText('cloud-sync-dir-label', f.path);
          showToast(`Pasta Cloud Sync definida: ${f.label}`);
        });
        pills.appendChild(b);
      }
    }
  } catch {}
}
refreshCloudSyncUI();

onEl('btn-cloud-pick', 'click', async () => {
  const res = await api('/api/browse', { method: 'POST', body: JSON.stringify({ mode: 'folder' }) });
  if (res && res.path) {
    await saveConfigPatch({ cloudSyncDir: res.path });
    setElText('cloud-sync-dir-label', res.path);
    showToast('Pasta Cloud Sync salva!');
  }
});

onEl('cfg-cloud-autosync', 'change', async (e) => {
  await saveConfigPatch({ cloudAutoSync: e.target.checked });
  showToast(e.target.checked ? 'Auto-Sync na nuvem ativado' : 'Auto-Sync desativado');
});

onEl('btn-cloud-sync-now', 'click', async () => {
  showToast('☁ Sincronizando Memory Cards e Save States...');
  const res = await api('/api/cloud/sync', { method: 'POST' }).catch((e) => ({ ok: false, error: e.message }));
  if (res && res.ok) {
    window.ps5Audio.playConfirm();
    showToast(`☁ Sync concluído! ↑${res.uploaded} enviados · ↓${res.downloaded} baixados`, 4200);
  } else {
    showToast(res?.error || 'Falha na sincronização');
  }
});

// ==========================================================================
// 8. Rewind (Voltar no Tempo) & Slow Motion (Camera Lenta)
// ==========================================================================
onEl('cfg-rewind-enabled', 'change', async (e) => {
  await saveConfigPatch({ rewindEnabled: e.target.checked });
  showToast(e.target.checked ? 'Rewind (Voltar no Tempo) ativado' : 'Rewind desativado');
});

onEl('cc-btn-rewind', 'click', async () => {
  const res = await api('/api/emu/rewind', { method: 'POST' }).catch((e) => ({ ok: false, message: e.message }));
  if (res && res.ok) {
    window.ps5Audio.playConfirm();
    setControlCenter(false);
  }
  showToast(res?.message || 'Rewind executado');
});

onEl('cc-btn-slowmo', 'click', async () => {
  const res = await api('/api/emu/slowmo', { method: 'POST', body: '{}' }).catch(() => null);
  if (res && res.ok) {
    window.ps5Audio.playConfirm();
    const btn = $('cc-btn-slowmo');
    if (btn) btn.textContent = res.slowMo ? '🐢 Câmera Lenta: ON (F4)' : '🐢 Câmera Lenta (F4)';
    showToast(res.slowMo ? '🐢 Câmera Lenta ATIVADA' : 'Velocidade normal restaurada');
  }
});

// ==========================================================================
// 9. Per-Game Trophies Progress Drawer (PS5 Style)
// ==========================================================================
let currentTrophyData = null;
let currentTrophyFilter = 'all';

function renderTrophiesList() {
  const listEl = $('trp-list');
  if (!listEl || !currentTrophyData) return;
  const items = (currentTrophyData.items || []).filter((it) => {
    if (currentTrophyFilter === 'earned') return it.earned;
    if (currentTrophyFilter === 'locked') return !it.earned;
    return true;
  });
  listEl.innerHTML = '';
  if (items.length === 0) {
    if ((currentTrophyData.items || []).length === 0 && currentTrophyData.source !== 'ps3-native' && !currentTrophyData.raConnected) {
      listEl.innerHTML = `<div style="padding:28px; text-align:center; color:var(--ps5-muted); display:flex; flex-direction:column; align-items:center; gap:12px;">
        <div>Conecte sua conta <strong>RetroAchievements</strong> para carregar os troféus oficiais (Bronze, Prata, Ouro e <strong>Platina 100%</strong>) dos jogos de PS2.<br/><small>Jogos de PS3 carregam seus troféus oficiais + Platina automaticamente após a primeira partida.</small></div>
        <button type="button" class="btn-play" id="trp-connect-ra-cta" style="height:38px; min-width:0; font-size:13px;">🔗 Conectar RetroAchievements</button>
      </div>`;
      listEl.querySelector('#trp-connect-ra-cta')?.addEventListener('click', () => openSettings('achievements'));
    } else {
      listEl.innerHTML = `<div style="padding:24px; text-align:center; color:var(--ps5-muted);">Nenhum troféu encontrado ainda para este título.</div>`;
    }
    return;
  }
  for (const it of items) {
    const row = document.createElement('div');
    row.className = `trp-item ${it.earned ? '' : 'locked'}`;
    const tierIcon = it.tier === 'platinum' ? '👑' : it.tier === 'gold' ? '🥇' : it.tier === 'silver' ? '🥈' : '🥉';
    const badgeStyle = it.badgeUrl ? `background-image:url('${it.badgeUrl}')` : '';
    row.innerHTML = `
      <div class="trp-badge-icon" style="${badgeStyle}">${it.badgeUrl ? '' : tierIcon}</div>
      <div style="flex:1; min-width:0;">
        <div style="display:flex; align-items:center; gap:8px;">
          <strong style="font-size:14.5px;">${it.title}</strong>
          <span class="bios-badge">${it.points} pts</span>
        </div>
        <div style="font-size:12.5px; color:var(--ps5-muted); margin-top:2px;">${it.description}</div>
      </div>
      <div style="text-align:right; font-size:11.5px; color:${it.earned ? '#4ade80' : 'var(--ps5-dim)'};">
        ${it.earned ? `✅ ${it.earnedAt || 'Desbloqueado'}` : '🔒 Bloqueado'}
      </div>
    `;
    listEl.appendChild(row);
  }
}

async function openTrophiesModal(game) {
  const g = game || getActiveGame() || (state.games && state.games[0]);
  if (!g) return;
  closeAllModals(true);
  state.trophiesOpen = true;
  $('modal-trophies')?.classList.add('open');
  $('overlay-backdrop')?.classList.add('open');
  setElText('trp-header-title', `🏆 Troféus • ${g.title}`);
  window.ps5Audio.playConfirm();

  const data = await api(`/api/game/trophies?serial=${encodeURIComponent(g.serial || 'PS2-DISC')}&title=${encodeURIComponent(g.title)}`).catch(() => null);
  if (data && data.ok) {
    currentTrophyData = data;
    setElText('trp-progress-badge', `${data.percent}%`);
    setElText('trp-count-text', `${data.earnedCount} de ${data.totalCount} troféus desbloqueados`);
    setElText('trp-ra-note', data.source === 'ps3-native'
      ? 'Troféus Oficiais PS3 (Platina Nativa)'
      : (data.raConnected ? 'RetroAchievements Oficial (Platina em 100%)' : 'Conecte sua conta RetroAchievements em Configurações → Conquistas'));
    const fill = $('trp-meter-fill');
    if (fill) fill.style.width = `${data.percent}%`;
    renderTrophiesList();
  }
  setTimeout(() => ensureScopeFocus($('modal-trophies')), 50);
}

onEl('trophy-widget', 'click', () => openTrophiesModal(getActiveGame()));
onEl('close-trophies', 'click', () => closeAllModals());
document.querySelectorAll('[data-trp-filter]').forEach((btn) => {
  btn.addEventListener('click', () => {
    currentTrophyFilter = btn.dataset.trpFilter || 'all';
    document.querySelectorAll('[data-trp-filter]').forEach((b) => b.classList.toggle('active', b === btn));
    renderTrophiesList();
  });
});

// ==========================================================================
// 10. Integrated Store / Catalog (3D Covers, PS5 Themes & Hub Media)
// ==========================================================================
const STORE_THEMES = [
  { id: 'ps5-classic', name: 'PS5 Midnight Blue', accent: '#58c4ff', ring: '#ffffff', desc: 'Visual oficial azul abissal PlayStation 5.' },
  { id: 'sakura-cyber', name: 'Sakura Cyber Pink', accent: '#f472b6', ring: '#fbcfe8', desc: 'Neon rosa sakura com brilho suave.' },
  { id: 'spider-crimson', name: 'Spider-Crimson Red', accent: '#f43f5e', ring: '#fecdd3', desc: 'Vermelho intenso estilo edição limitada.' },
  { id: 'nordic-gold', name: 'God of War Gold', accent: '#facc15', ring: '#fef08a', desc: 'Dourado metálico com contraste escuro.' },
  { id: 'matrix-emerald', name: 'Matrix Emerald', accent: '#34d399', ring: '#a7f3d0', desc: 'Verde esmeralda cyber clean.' },
  { id: 'vapor-violet', name: 'Vaporwave Violet', accent: '#a855f7', ring: '#e9d5ff', desc: 'Roxo elétrico retrô-futurista.' },
  { id: 'ps30-classic', name: 'PlayStation 30 Anos', accent: '#94a3b8', ring: '#e2e8f0', desc: 'Cinza clássico retrô comemorativo PS1/PS2.' },
  { id: 'persona-red', name: 'Persona 5 Phantom', accent: '#ef4444', ring: '#ffffff', desc: 'Contraste dramático vermelho e branco.' },
  { id: 'gt-carbon', name: 'Gran Turismo Carbon', accent: '#38bdf8', ring: '#7dd3fc', desc: 'Fibra de carbono limpa estilo simulador.' },
  { id: 'blood-noir', name: 'Bloodborne Noir', accent: '#c084fc', ring: '#f3e8ff', desc: 'Roxo gótico noturno de alto contraste.' },
];

const STORE_HD_TEXTURES = [
  { title: 'Need for Speed: Underground 2', serial: 'SLUS-21065', desc: 'Texturas 4K de ruas, carros, HUD e reflexos HD.', url: 'https://gbatemp.net/threads/need-for-speed-underground-2-usa-hd-remaster.620394/' },
  { title: 'God of War', serial: 'SCUS-97399', desc: 'Remaster 4K completo de Atenas, Kratos e menus.', url: 'https://gbatemp.net/threads/god-of-war-1-usa-hd-remaster.619680/' },
  { title: 'God of War II', serial: 'SCUS-97481', desc: 'Remaster 4K completo de cenários, Kratos e efeitos.', url: 'https://gbatemp.net/threads/god-of-war-2-hd-remaster-usa.619750/' },
  { title: 'Grand Theft Auto: San Andreas', serial: 'SLUS-20946', desc: 'Texturas HD de Los Santos, veículos e vegetação.', url: 'https://gbatemp.net/threads/grand-theft-auto-san-andreas-usa-hd-remaster.621210/' },
  { title: 'Shadow of the Colossus', serial: 'SCUS-97472', desc: 'Upscale 4K de terrenos, pelos dos colossos e interface.', url: 'https://gbatemp.net/threads/shadow-of-the-colossus-usa-hd-remaster.619920/' },
  { title: 'Gran Turismo 4', serial: 'SCUS-97328', desc: 'Pistas, painéis e logotipos remasterizados em 4K.', url: 'https://gbatemp.net/threads/gran-turismo-4-hd-remaster.622410/' },
  { title: 'Resident Evil 4', serial: 'SLUS-21134', desc: 'Texturas HD de ambientes, armas e personagens.', url: 'https://gbatemp.net/threads/resident-evil-4-usa-hd-remaster.620880/' },
  { title: 'DBZ: Budokai Tenkaichi 3', serial: 'SLUS-21678', desc: 'Auras, arenas e personagens em alta definição 4K.', url: 'https://gbatemp.net/threads/dragon-ball-z-budokai-tenkaichi-3-hd-remaster.621540/' },
  { title: 'Kingdom Hearts II Final Mix', serial: 'SLPM-66675', desc: 'Texturas 4K + UI cristalina para tela widescreen.', url: 'https://gbatemp.net/threads/kingdom-hearts-2-final-mix-hd-remaster.620110/' },
  { title: 'Burnout 3: Takedown', serial: 'SLUS-21050', desc: 'Carros, pistas e HUD em alta resolução 4K.', url: 'https://gbatemp.net/forums/pcsx2-hd-texture-pack-group.549/' },
  { title: 'Final Fantasy X', serial: 'SLUS-20312', desc: 'Remaster de texturas de Spira, fontes e retratos HD.', url: 'https://gbatemp.net/forums/pcsx2-hd-texture-pack-group.549/' },
  { title: 'Silent Hill 2', serial: 'SLUS-20228', desc: 'Texturas HD fiéis à atmosfera original de terror.', url: 'https://gbatemp.net/forums/pcsx2-hd-texture-pack-group.549/' },
];

const STORE_PORTALS = [
  { icon: '⚡', name: 'PCSX2 Official Patches', tag: 'GitHub', desc: 'Milhares de patches .pnach de 60 FPS, Widescreen 16:9 e No-Interlacing.', url: 'https://github.com/PCSX2/pcsx2_patches' },
  { icon: '📦', name: 'GBAtemp HD Texture Packs', tag: '4K Remasters', desc: 'Maior hub mundial de pacotes de texturas HD 4K para jogos de PS2.', url: 'https://gbatemp.net/forums/pcsx2-hd-texture-pack-group.549/' },
  { icon: '🖼', name: 'xlenore PS2 Covers', tag: 'Capas 3D', desc: 'Banco aberto de capas 3D e frontais HD indexado por serial PS2.', url: 'https://github.com/xlenore/ps2-covers' },
  { icon: '🏆', name: 'RetroAchievements PS2', tag: 'Troféus', desc: 'Catálogo oficial de conquistas, placares e rankings de PlayStation 2.', url: 'https://retroachievements.org/system/21-playstation-2/games' },
  { icon: '🎵', name: 'KHInsider PS2 OSTs', tag: 'Músicas Hub', desc: 'Trilhas sonoras oficiais de PS2 em MP3 para o Game Hub do PCS5.', url: 'https://downloads.khinsider.com/playstation-2' },
  { icon: '💾', name: 'GameFAQs PS2 Saves', tag: 'Saves 100%', desc: 'Saves da comunidade PS2 (100% desbloqueado, carros, personagens).', url: 'https://gamefaqs.gamespot.com/ps2' },
  { icon: '🎨', name: 'SteamGridDB Artes', tag: 'Banners & Capas', desc: 'Capas alternativas, heróis widescreen e logos transparentes HD.', url: 'https://www.steamgriddb.com/' },
  { icon: '📊', name: 'PCSX2 Compatibility Wiki', tag: 'Configs por Jogo', desc: 'Dicas oficiais de melhor configuração gráfica para cada jogo PS2.', url: 'https://wiki.pcsx2.net/Main_Page' },
];

const openExternalStoreUrl = (url) => api('/api/store/open-url', { method: 'POST', body: JSON.stringify({ url }) }).catch(() => {});

function renderStoreTexturesGrid(filterText = '') {
  const texGrid = $('store-textures-grid');
  if (!texGrid) return;
  const q = filterText.trim().toLowerCase();
  const list = STORE_HD_TEXTURES.filter((p) => !q || p.title.toLowerCase().includes(q) || p.serial.toLowerCase().includes(q));
  texGrid.innerHTML = '';
  for (const pack of list) {
    const card = document.createElement('div');
    card.className = 'store-card';
    card.innerHTML = `
      <span class="bios-badge" style="align-self:flex-start;">${pack.serial}</span>
      <strong style="font-size:14px;">${pack.title}</strong>
      <small style="color:var(--ps5-muted);">${pack.desc}</small>
      <div style="display:flex; gap:6px; margin-top:auto;">
        <button class="btn-pill" style="flex:1; height:30px; font-size:11.5px;" data-act="web">🌐 Baixar Pack</button>
        <button class="btn-play" style="flex:1; height:30px; min-width:0; font-size:11.5px;" data-act="zip">📦 Instalar .zip</button>
      </div>
    `;
    card.querySelector('[data-act="web"]')?.addEventListener('click', () => openExternalStoreUrl(pack.url));
    card.querySelector('[data-act="zip"]')?.addEventListener('click', async () => {
      const res = await api('/api/game/textures/install', { method: 'POST', body: JSON.stringify({ serial: pack.serial }) });
      if (res.ok) {
        window.ps5Audio.playConfirm();
        showToast(`📦 ${res.extractedCount} texturas HD instaladas para ${pack.title}!`, 4000);
      }
    });
    texGrid.appendChild(card);
  }
}

async function renderStoreHomebrewGrid() {
  const hbGrid = $('store-homebrew-grid');
  if (!hbGrid) return;
  const res = await api('/api/store/homebrew').catch(() => ({ items: [] }));
  hbGrid.innerHTML = '';
  for (const it of (res.items || [])) {
    const card = document.createElement('div');
    card.className = 'store-card';
    card.innerHTML = `
      <div style="display:flex; justify-content:space-between; align-items:center;">
        <span class="bios-badge">${it.category}</span>
        <small style="color:var(--ps5-cyan);">${it.author}</small>
      </div>
      <strong style="font-size:14.5px;">${it.title}</strong>
      <small style="color:var(--ps5-muted);">${it.desc}</small>
      <div style="display:flex; gap:6px; margin-top:auto;">
        <button class="btn-play" style="flex:1; height:30px; min-width:0; font-size:11.5px;" data-hb="inst">⬇ Instalar .ELF</button>
        <button class="btn-pill" style="height:30px; padding:0 10px; font-size:11.5px;" data-hb="web">GitHub</button>
      </div>
    `;
    card.querySelector('[data-hb="web"]')?.addEventListener('click', () => openExternalStoreUrl(it.url));
    card.querySelector('[data-hb="inst"]')?.addEventListener('click', async () => {
      showToast(`Buscando última release .ELF de ${it.title}...`);
      const r = await api('/api/store/install-homebrew', { method: 'POST', body: JSON.stringify({ repo: it.repo }) }).catch((e) => ({ ok: false, error: e.message }));
      if (r && r.ok) {
        await loadAll();
        window.ps5Audio.playConfirm();
        showToast(`🕹 ${r.fileName} instalado em Games/Homebrew/!`, 4200);
      } else {
        showToast(r?.error || 'Abrindo página do projeto no GitHub...', 3500);
        if (r?.openBrowser) openExternalStoreUrl(it.url);
      }
    });
    hbGrid.appendChild(card);
  }
}

function selectStoreTab(tabName) {
  document.querySelectorAll('[data-store-tab]').forEach((b) => b.classList.toggle('active', b.dataset.storeTab === tabName));
  document.querySelectorAll('[data-store-panel]').forEach((p) => p.classList.toggle('hidden', p.dataset.storePanel !== tabName));
  if (tabName === 'patches' && $('store-patches-grid') && $('store-patches-grid').children.length === 0) {
    const g = getActiveGame();
    searchStorePatches((g && g.serial && g.serial !== 'PCS5-DEMO') ? g.serial : '60fps');
  }
  if (tabName === 'homebrew' && $('store-homebrew-grid') && $('store-homebrew-grid').children.length === 0) {
    renderStoreHomebrewGrid();
  }
}

async function searchStorePatches(query) {
  const grid = $('store-patches-grid');
  if (!grid) return;
  grid.innerHTML = `<div style="grid-column:1 / -1; color:var(--ps5-muted);">Buscando patches oficiais em PCSX2/pcsx2_patches...</div>`;
  try {
    const res = await api(`/api/store/search-patches?q=${encodeURIComponent(query || '60fps')}`);
    const items = res.items || [];
    grid.innerHTML = '';
    if (items.length === 0) {
      grid.innerHTML = `<div style="grid-column:1 / -1; color:var(--ps5-muted);">Nenhum patch encontrado para "${query}". Tente buscar pelo serial do jogo (ex: SLUS-21065).</div>`;
      return;
    }
    for (const it of items) {
      const card = document.createElement('div');
      card.className = 'store-card';
      card.innerHTML = `
        <div style="display:flex; justify-content:space-between; align-items:center;">
          <span class="bios-badge">${it.serial}</span>
          <small style="color:var(--ps5-cyan);">GitHub</small>
        </div>
        <strong style="font-size:13px; word-break:break-all;">${it.name}</strong>
        <small style="color:var(--ps5-muted);">${it.source}</small>
        <div style="display:flex; gap:6px; margin-top:auto;">
          <button class="btn-play" style="flex:1; height:30px; min-width:0; font-size:11.5px;">⚡ Instalar</button>
          <button class="btn-pill" style="height:30px; padding:0 10px; font-size:11.5px;">Ver</button>
        </div>
      `;
      const [btnInst, btnView] = card.querySelectorAll('button');
      btnInst?.addEventListener('click', async () => {
        const r = await api('/api/store/install-patch-url', { method: 'POST', body: JSON.stringify({ rawUrl: it.rawUrl, name: it.name }) });
        if (r.ok) {
          window.ps5Audio.playConfirm();
          showToast(`⚡ Patch ${it.name} instalado e Cheats ativados!`);
        } else {
          showToast(r.error || 'Falha ao instalar patch');
        }
      });
      btnView?.addEventListener('click', () => openExternalStoreUrl(it.htmlUrl));
      grid.appendChild(card);
    }
  } catch (err) {
    grid.innerHTML = `<div style="grid-column:1 / -1; color:#fca5a5;">Erro ao consultar GitHub: ${err.message}</div>`;
  }
}

function renderStoreModal() {
  const coversGrid = $('store-covers-grid');
  if (coversGrid) {
    coversGrid.innerHTML = '';
    const realGames = (state.games || []).filter((g) => !g.isBuiltinDemo);
    if (realGames.length === 0) {
      coversGrid.innerHTML = `<div style="grid-column:1 / -1; color:var(--ps5-muted);">Adicione jogos PS2 para baixar capas 3D automaticamente.</div>`;
    } else {
      for (const g of realGames) {
        const card = document.createElement('div');
        card.className = 'store-card';
        card.innerHTML = `
          <div style="height:140px; border-radius:10px; background:${g.coverUrl ? `url('${g.coverUrl}') center/contain no-repeat` : 'linear-gradient(135deg,#1e293b,#0f172a)'};"></div>
          <strong style="font-size:13px; white-space:nowrap; overflow:hidden; text-overflow:ellipsis;">${g.title}</strong>
          <small style="color:var(--ps5-muted);">${g.serial}</small>
          <div style="display:flex; gap:6px;">
            <button class="btn-pill" style="flex:1; height:30px; font-size:11.5px;" data-style="3d">✨ Capa 3D</button>
            <button class="btn-pill" style="flex:1; height:30px; font-size:11.5px;" data-style="default">🖼 Capa HD</button>
          </div>
        `;
        card.querySelectorAll('button').forEach((btn) => {
          btn.addEventListener('click', async () => {
            const st = btn.dataset.style || '3d';
            showToast(`Baixando capa (${st.toUpperCase()}) de ${g.title}...`);
            const res = await api('/api/store/download-cover', { method: 'POST', body: JSON.stringify({ serial: g.serial, style: st }) });
            if (res.ok) {
              await loadAll();
              renderStoreModal();
              window.ps5Audio.playConfirm();
              showToast(`Capa aplicada em ${g.title}!`);
            } else {
              showToast(res.error || 'Capa não encontrada');
            }
          });
        });
        coversGrid.appendChild(card);
      }
    }
  }

  const portalsGrid = $('store-portals-grid');
  if (portalsGrid) {
    portalsGrid.innerHTML = '';
    for (const pt of STORE_PORTALS) {
      const card = document.createElement('div');
      card.className = 'store-card';
      card.innerHTML = `
        <div style="display:flex; justify-content:space-between; align-items:center;">
          <span style="font-size:22px;">${pt.icon}</span>
          <span class="bios-badge">${pt.tag}</span>
        </div>
        <strong style="font-size:14px;">${pt.name}</strong>
        <small style="color:var(--ps5-muted);">${pt.desc}</small>
        <button class="btn-pill" style="height:30px; font-size:11.5px; margin-top:auto;">🌐 Abrir Portal</button>
      `;
      card.querySelector('button')?.addEventListener('click', () => openExternalStoreUrl(pt.url));
      portalsGrid.appendChild(card);
    }
  }

  const quickChips = $('store-patch-quick-chips');
  if (quickChips) {
    quickChips.innerHTML = '';
    const realGames = (state.games || []).filter((g) => !g.isBuiltinDemo && g.serial);
    for (const g of realGames.slice(0, 6)) {
      const ch = document.createElement('button');
      ch.className = 'btn-pill';
      ch.style.height = '28px';
      ch.style.fontSize = '11.5px';
      ch.textContent = `⚡ ${g.title} (${g.serial})`;
      ch.addEventListener('click', () => {
        setElVal('store-patch-search', g.serial);
        searchStorePatches(g.serial);
      });
      quickChips.appendChild(ch);
    }
  }

  renderStoreTexturesGrid($('store-tex-search')?.value || '');

  const themesGrid = $('store-themes-grid');
  if (themesGrid) {
    themesGrid.innerHTML = '';
    for (const th of STORE_THEMES) {
      const card = document.createElement('div');
      card.className = 'store-card';
      card.innerHTML = `
        <div style="height:68px; border-radius:10px; background:linear-gradient(135deg,#070b16,${th.accent}); border:1px solid rgba(255,255,255,0.2);"></div>
        <strong style="font-size:14px;">${th.name}</strong>
        <small style="color:var(--ps5-muted);">${th.desc}</small>
        <button class="btn-pill" style="height:30px; font-size:12px;">Aplicar Tema</button>
      `;
      card.querySelector('button')?.addEventListener('click', async () => {
        await saveCustomizationPatch({ accentColor: th.accent, focusRingColor: th.ring });
        window.ps5Audio.playConfirm();
        showToast(`Tema "${th.name}" aplicado!`);
      });
      themesGrid.appendChild(card);
    }
  }

  const sel = $('store-media-game');
  if (sel) {
    sel.innerHTML = '';
    for (const g of (state.games || []).filter((x) => !x.isBuiltinDemo)) {
      const opt = document.createElement('option');
      opt.value = g.serial;
      opt.textContent = `${g.title} (${g.serial})`;
      sel.appendChild(opt);
    }
  }
}

onEl('store-patch-search-btn', 'click', () => searchStorePatches($('store-patch-search')?.value || '60fps'));
onEl('store-open-pcsx2-patches', 'click', () => openExternalStoreUrl('https://github.com/PCSX2/pcsx2_patches'));
onEl('store-open-gbatemp', 'click', () => openExternalStoreUrl('https://gbatemp.net/forums/pcsx2-hd-texture-pack-group.549/'));
onEl('store-open-retroarch-packs', 'click', () => openExternalStoreUrl('https://wiki.pcsx2.net/Category:Games_with_HD_texture_packs'));
onEl('store-open-khinsider', 'click', () => openExternalStoreUrl('https://downloads.khinsider.com/playstation-2'));
onEl('store-open-steamgriddb', 'click', () => openExternalStoreUrl('https://www.steamgriddb.com/'));

function openStoreModal() {
  closeAllModals(true);
  state.storeOpen = true;
  $('modal-store')?.classList.add('open');
  $('overlay-backdrop')?.classList.add('open');
  renderStoreModal();
  window.ps5Audio.playConfirm();
  setTimeout(() => ensureScopeFocus($('modal-store')), 50);
}

onEl('btn-store', 'click', openStoreModal);
onEl('close-store', 'click', () => closeAllModals());
onEl('store-quick-covers', 'click', () => selectStoreTab('covers'));
onEl('store-quick-patches', 'click', () => selectStoreTab('patches'));
onEl('store-tex-search', 'input', (e) => renderStoreTexturesGrid(e.target.value));
document.querySelectorAll('[data-store-tab]').forEach((btn) => {
  btn.addEventListener('click', () => {
    selectStoreTab(btn.dataset.storeTab);
    window.ps5Audio.playMove();
  });
});

onEl('store-download-all-3d', 'click', async () => {
  const realGames = (state.games || []).filter((g) => !g.isBuiltinDemo && g.serial);
  let okCount = 0;
  showToast(`Baixando capas 3D para ${realGames.length} jogo(s)...`);
  for (const g of realGames) {
    const r = await api('/api/store/download-cover', { method: 'POST', body: JSON.stringify({ serial: g.serial, style: '3d' }) }).catch(() => null);
    if (r && r.ok) okCount++;
  }
  await loadAll();
  renderStoreModal();
  showToast(`✨ ${okCount} capa(s) 3D baixadas!`);
});

onEl('store-media-download', 'click', async () => {
  const serial = $('store-media-game')?.value || '';
  const kind = $('store-media-kind')?.value || 'audio';
  const url = $('store-media-url')?.value?.trim() || '';
  if (!serial || !url) { showToast('Escolha um jogo e cole uma URL direta.'); return; }
  showToast('Baixando mídia para o Game Hub...');
  const res = await api('/api/store/download-media', { method: 'POST', body: JSON.stringify({ serial, kind, url }) }).catch((e) => ({ ok: false, error: e.message }));
  if (res && res.ok) {
    await loadAll();
    window.ps5Audio.playConfirm();
    showToast('Mídia salva no Game Hub com sucesso!');
  } else {
    showToast(res?.error || 'Falha ao baixar mídia');
  }
});

// ==========================================================================
// 11. PS2 Online LAN via Radmin VPN (Native DEV9 Ethernet — Zero Lag 60 FPS)
// ==========================================================================
let _radminIpCached = '';

async function loadDev9Settings() {
  try {
    const d = await api('/api/online/dev9');
    if (!d || !d.ok) return;
    _radminIpCached = d.radminIp || '';

    if ($('dev9-enable')) $('dev9-enable').checked = Boolean(d.ethEnable);
    if ($('dev9-api')) $('dev9-api').value = d.ethApi || (d.npcapInstalled ? 'PCAP Switched' : 'Sockets');

    const devSel = $('dev9-device');
    if (devSel) {
      devSel.innerHTML = '<option value="Auto">Automático</option>';
      for (const a of (d.adapters || [])) {
        const opt = document.createElement('option');
        opt.value = a.description || a.name;
        opt.textContent = a.isRadmin ? `⭐ ${a.name} (${a.ip})` : `${a.name} (${a.ip})`;
        devSel.appendChild(opt);
      }
      const preferred = (d.ethDevice && d.ethDevice !== 'Auto') ? d.ethDevice : (d.radminDevice || 'Auto');
      if (Array.from(devSel.options).some(o => o.value === preferred)) {
        devSel.value = preferred;
      }
    }

    if (d.radminDetected) {
      setElText('radmin-status-title', `✅ Radmin VPN Conectado • IP ${d.radminIp}`);
      setElText('radmin-status-sub', d.npcapInstalled
        ? 'Npcap instalado • Pronto para LAN com PCAP Switched!'
        : 'Npcap não detectado — usando Sockets (instale Npcap para melhor descoberta LAN).');
      $('radmin-copy-ip')?.classList.remove('hidden');
    } else {
      setElText('radmin-status-title', '⚠️ Radmin VPN não detectado');
      setElText('radmin-status-sub', 'Abra o Radmin VPN, entre na rede com seus amigos e clique em Atualizar.');
      $('radmin-copy-ip')?.classList.add('hidden');
    }

    setElText('np-status-badge', d.ethEnable ? `LAN Ativa • ${d.ethApi}` : 'LAN Desligada');
    setElText('dev9-ping-result', d.ethEnable
      ? `Adaptador PS2 ativo (${d.ethApi}) • Placa: ${devSel?.value || 'Auto'}`
      : 'Clique em "Ativar & Salvar LAN" para ligar a placa de rede do PS2.');
  } catch {}
}

async function saveDev9Settings() {
  const payload = {
    ethEnable: Boolean($('dev9-enable')?.checked),
    ethApi: $('dev9-api')?.value || 'Sockets',
    ethDevice: $('dev9-device')?.value || 'Auto',
    modeDns1: 'Auto',
    dns1: '0.0.0.0',
    dns2: '0.0.0.0',
    interceptDhcp: false,
  };
  const res = await api('/api/online/dev9', { method: 'POST', body: JSON.stringify(payload) }).catch(() => ({ ok: false }));
  if (res.ok) {
    setElText('np-status-badge', payload.ethEnable ? `LAN Ativa • ${payload.ethApi}` : 'LAN Desligada');
    setElText('dev9-ping-result', payload.ethEnable
      ? `✅ Modo LAN salvo no PCSX2.ini (${payload.ethApi} • ${payload.ethDevice})! Pode abrir o jogo PS2.`
      : 'Modo LAN desativado.');
    window.ps5Audio.playConfirm();
    showToast('🌐 Modo LAN (Radmin VPN) salvo com sucesso!');
  }
}

function setMultiplayerTab(tab) {
  const isLan = tab === 'lan';
  $('np-pane-lan')?.classList.toggle('hidden', !isLan);
  $('np-pane-local2p')?.classList.toggle('hidden', isLan);
  const t1 = $('np-tab-lan');
  const t2 = $('np-tab-local2p');
  if (t1) {
    t1.style.background = isLan ? 'rgba(0,112,209,0.28)' : '';
    t1.style.borderColor = isLan ? 'rgba(88,196,255,0.55)' : '';
  }
  if (t2) {
    t2.style.background = !isLan ? 'rgba(0,112,209,0.28)' : '';
    t2.style.borderColor = !isLan ? 'rgba(88,196,255,0.55)' : '';
  }
}

function scanConnectedLocalPads() {
  const pads = navigator.getGamepads ? Array.from(navigator.getGamepads()).filter(Boolean) : [];
  if (pads.length === 0) {
    setElText('l2p-pads-detected', '⚠️ Nenhum controle USB/Bluetooth detectado ainda (aperte um botão no controle)');
  } else {
    const names = pads.map((p, i) => `P${i + 1}: ${p.id.slice(0, 26)}`).join(' • ');
    setElText('l2p-pads-detected', `🎮 ${pads.length} controle(s) pronto(s): ${names}`);
  }
}

async function loadLocal2pSettings() {
  scanConnectedLocalPads();
  try {
    const c = await api('/api/online/local-2p');
    if (!c || !c.ok) return;
    if ($('l2p-pad1')) $('l2p-pad1').value = c.pad1 || 'sdl0';
    if ($('l2p-pad2')) $('l2p-pad2').value = c.pad2 || 'sdl1';
    if ($('l2p-multitap1')) $('l2p-multitap1').checked = Boolean(c.multitapPort1);
  } catch {}
}

async function saveLocal2pSettings(overridePayload = null) {
  const payload = overridePayload || {
    pad1: $('l2p-pad1')?.value || 'sdl0',
    pad2: $('l2p-pad2')?.value || 'sdl1',
    multitapPort1: Boolean($('l2p-multitap1')?.checked),
    multitapPort2: false,
  };
  const res = await api('/api/online/local-2p', { method: 'POST', body: JSON.stringify(payload) }).catch(() => ({ ok: false }));
  if (res.ok) {
    if ($('l2p-pad1')) $('l2p-pad1').value = res.pad1 || payload.pad1;
    if ($('l2p-pad2')) $('l2p-pad2').value = res.pad2 || payload.pad2;
    if ($('l2p-multitap1')) $('l2p-multitap1').checked = Boolean(res.multitapPort1);
    setElText('l2p-status-msg', `✅ Controles salvos no PCSX2.ini! (P1: ${payload.pad1.toUpperCase()} • P2: ${payload.pad2.toUpperCase()}${payload.multitapPort1 ? ' • Multitap 4P' : ''})`);
    window.ps5Audio.playConfirm();
    showToast('🎮 Modo 2 Jogadores (Tela Dividida) configurado!');
  }
}

function openNetplayModal() {
  closeAllModals(true);
  state.netplayOpen = true;
  $('modal-netplay')?.classList.add('open');
  $('overlay-backdrop')?.classList.add('open');
  setMultiplayerTab('lan');
  loadDev9Settings();
  loadLocal2pSettings();
  window.ps5Audio.playConfirm();
  setTimeout(() => ensureScopeFocus($('modal-netplay')), 50);
}

onEl('btn-netplay', 'click', openNetplayModal);
onEl('close-netplay', 'click', () => closeAllModals());
onEl('np-tab-lan', 'click', () => setMultiplayerTab('lan'));
onEl('np-tab-local2p', 'click', () => { setMultiplayerTab('local2p'); scanConnectedLocalPads(); });
onEl('dev9-save-btn', 'click', saveDev9Settings);
onEl('l2p-scan-pads', 'click', () => { scanConnectedLocalPads(); showToast('🎮 Controles verificados'); });
onEl('l2p-save-btn', 'click', () => saveLocal2pSettings());
onEl('l2p-preset-2pads', 'click', () => saveLocal2pSettings({ pad1: 'sdl0', pad2: 'sdl1', multitapPort1: false, multitapPort2: false }));
onEl('l2p-preset-padkb', 'click', () => saveLocal2pSettings({ pad1: 'sdl0', pad2: 'keyboard', multitapPort1: false, multitapPort2: false }));
onEl('l2p-preset-4p', 'click', () => saveLocal2pSettings({ pad1: 'sdl0', pad2: 'sdl1', multitapPort1: true, multitapPort2: false }));
onEl('dev9-refresh-btn', 'click', async () => {
  await loadDev9Settings();
  showToast('🔄 Placas de rede atualizadas');
});
onEl('radmin-copy-ip', 'click', async () => {
  if (_radminIpCached && navigator.clipboard) {
    await navigator.clipboard.writeText(_radminIpCached).catch(() => {});
    showToast(`📋 IP Radmin (${_radminIpCached}) copiado!`);
  }
});
onEl('np-firewall-btn', 'click', async () => {
  showToast('🛡️ Solicitando permissão do Firewall do Windows...');
  const res = await api('/api/netplay/firewall', { method: 'POST', body: JSON.stringify({ port: 5255 }) }).catch(() => ({ ok: false }));
  showToast(res.message || (res.ok ? 'Firewall liberado!' : 'Não foi possível liberar.'));
});

// ==========================================================================
// 11b. Quick Guide / Step-by-Step Tutorial Modal (with Live Setup Checklist)
// ==========================================================================
function setGuideTab(tab) {
  const tabs = ['bios', 'controls', 'gfx', 'mp', 'tips'];
  for (const t of tabs) {
    $(`guide-pane-${t}`)?.classList.toggle('hidden', t !== tab);
    const btn = $(`guide-tab-${t}`);
    if (btn) {
      btn.style.background = t === tab ? 'rgba(0,112,209,0.28)' : '';
      btn.style.borderColor = t === tab ? 'rgba(88,196,255,0.55)' : '';
      btn.style.color = t === tab ? '#fff' : '';
    }
  }
}

async function refreshGuideChecklist() {
  try {
    const p = await api('/api/project-status');
    const hasBios = Boolean(p && p.bios && p.bios.validCount > 0);
    setElText('guide-chk-bios', hasBios ? `✅ BIOS PS2 pronta (${p.bios.validCount})` : '⚠️ Falta importar BIOS');
  } catch {
    setElText('guide-chk-bios', state.config?.biosFile ? '✅ BIOS PS2 pronta' : '⚠️ Falta importar BIOS');
  }

  const gameCount = Array.isArray(state.games) ? state.games.length : 0;
  setElText('guide-chk-games', gameCount > 0 ? `✅ ${gameCount} jogo(s) prontos` : '⚠️ Adicione jogos em Games\\');

  const pads = navigator.getGamepads ? Array.from(navigator.getGamepads()).filter(Boolean) : [];
  setElText('guide-chk-pad', pads.length > 0 ? `✅ ${pads.length} controle(s)` : '⌨️ Teclado ativo');

  try {
    const d = await api('/api/online/dev9');
    if (d && d.radminDetected) {
      setElText('guide-chk-lan', d.ethEnable ? `✅ LAN Radmin (${d.radminIp})` : `🟡 Radmin (${d.radminIp})`);
    } else {
      setElText('guide-chk-lan', d && d.ethEnable ? '✅ LAN DEV9 ativa' : '⚪ Radmin offline');
    }
  } catch {
    setElText('guide-chk-lan', '⚪ LAN não verificada');
  }
}

function openGuideModal() {
  closeAllModals(true);
  state.guideOpen = true;
  $('modal-guide')?.classList.add('open');
  $('overlay-backdrop')?.classList.add('open');
  setGuideTab('bios');
  refreshGuideChecklist();
  window.ps5Audio.playConfirm();
  setTimeout(() => ensureScopeFocus($('modal-guide')), 50);
}

onEl('btn-guide', 'click', openGuideModal);
onEl('close-guide', 'click', () => closeAllModals());
onEl('guide-tab-bios', 'click', () => setGuideTab('bios'));
onEl('guide-tab-controls', 'click', () => setGuideTab('controls'));
onEl('guide-tab-gfx', 'click', () => setGuideTab('gfx'));
onEl('guide-tab-mp', 'click', () => setGuideTab('mp'));
onEl('guide-tab-tips', 'click', () => setGuideTab('tips'));
onEl('guide-go-bios', 'click', () => { openSettings('bios'); });
onEl('guide-go-gfx', 'click', () => { openSettings('graphics'); });
onEl('guide-go-mp', 'click', () => { openNetplayModal(); });
onEl('guide-go-settings', 'click', () => { openSettings('interface'); });
onEl('guide-open-wizard', 'click', () => {
  if (typeof window.__pcs5OpenWizard === 'function') window.__pcs5OpenWizard();
  else $('btn-open-wizard-from-settings')?.click();
});

// ==========================================================================
// 12. Netflix / Crunchyroll / PS5 Minimalist Profile Selector & Manager
// ==========================================================================
let uswManageMode = false;
let uswEditTarget = null;
let uswTotalUsers = 1;
let uswConfirmDelete = false;
let bootProfileSelectShown = false;

function maybeShowBootUserSelect() {
  if (bootProfileSelectShown) return;
  if (state.config && state.config.showUserSelectOnBoot !== false) {
    bootProfileSelectShown = true;
    openUserSwitcher();
  }
}

function hideUswDialogs() {
  $('usw-create-bar')?.classList.add('hidden');
  $('usw-edit-dialog')?.classList.add('hidden');
  uswEditTarget = null;
  uswConfirmDelete = false;
}

function openUswEditDialog(u, totalUsers) {
  hideUswDialogs();
  uswEditTarget = u;
  uswTotalUsers = totalUsers;
  uswConfirmDelete = false;
  const dlg = $('usw-edit-dialog');
  if (!dlg) return;

  const av = $('usw-edit-av');
  if (av) {
    if (u.avatarImage) {
      av.textContent = '';
      av.style.background = '';
      av.style.backgroundImage = `url('${resolveWallpaperUrl(u.avatarImage)}')`;
    } else {
      av.style.backgroundImage = '';
      av.style.background = u.avatarGradient || 'linear-gradient(135deg,#0070d1,#38bdf8)';
      av.textContent = (u.displayName || 'A')[0].toUpperCase();
    }
  }
  const mins = u.totalMinutes || 0;
  const hrsStr = mins >= 60 ? `${Math.floor(mins / 60)}h ${mins % 60}m` : `${mins}m`;
  setElText('usw-edit-title', u.displayName || 'Perfil');
  setElText('usw-edit-meta', `${hrsStr} • ${String(u.language || 'pt-BR').toUpperCase()} • ${u.upscale || 3}x • ${u.memcardSlot1 || 'Mcd001.ps2'}`);
  setElVal('usw-edit-name-input', u.displayName || '');

  const delBtn = $('usw-edit-del-btn');
  if (delBtn) {
    delBtn.textContent = '🗑️ Excluir Perfil';
    delBtn.disabled = totalUsers <= 1;
    delBtn.style.opacity = totalUsers <= 1 ? '0.4' : '1';
  }
  dlg.classList.remove('hidden');
}

async function openUserSwitcher() {
  closeAllModals(true);
  hideUswDialogs();
  state.userSwitcherOpen = true;
  const ov = $('user-switcher-overlay');
  if (ov) ov.classList.remove('hidden');

  setElText('usw-title', uswManageMode ? 'Gerenciar Perfis' : 'Quem está jogando?');
  const manageBtn = $('usw-manage-btn');
  if (manageBtn) {
    manageBtn.classList.toggle('done-mode', uswManageMode);
    manageBtn.textContent = uswManageMode ? 'CONCLUÍDO' : 'GERENCIAR PERFIS';
  }

  const data = await api('/api/users').catch(() => null);
  const bootToggle = $('usw-boot-toggle');
  if (bootToggle && data) bootToggle.checked = data.showOnBoot !== false;

  const grid = $('usw-grid');
  if (grid && data && data.ok) {
    grid.innerHTML = '';
    const users = data.users || [];
    uswTotalUsers = users.length;

    for (const u of users) {
      const isActive = u.id === data.activeUserId;
      const item = document.createElement('button');
      item.type = 'button';
      item.className = `usw-profile-item ${isActive ? 'active' : ''} ${uswManageMode ? 'managing' : ''}`;
      item.style.setProperty('--usw-accent', u.accentColor || '#58c4ff');

      const avStyle = u.avatarImage
        ? `background-image:url('${resolveWallpaperUrl(u.avatarImage)}')`
        : `background:${u.avatarGradient || 'linear-gradient(135deg,#0070d1,#38bdf8)'}`;
      const decoCls = u.avatarDecoration && u.avatarDecoration !== 'none' ? `deco-${u.avatarDecoration}` : '';

      item.innerHTML = `
        <div class="usw-circle-wrap">
          <div class="dprof-avatar-deco ${decoCls}"></div>
          <div class="usw-circle" style="${avStyle}">${u.avatarImage ? '' : escapeHtml((u.displayName || 'A')[0].toUpperCase())}</div>
          ${uswManageMode ? '<span class="usw-edit-pencil" aria-hidden="true">✎</span>' : ''}
        </div>
        <span class="usw-profile-name">${escapeHtml(u.displayName)}</span>
        ${isActive && !uswManageMode ? '<span class="usw-active-dot" title="Perfil atual"></span>' : ''}
      `;

      item.addEventListener('click', async () => {
        if (uswManageMode) {
          window.ps5Audio.playMove();
          openUswEditDialog(u, users.length);
          return;
        }
        if (!isActive) {
          await api('/api/users/switch', { method: 'POST', body: JSON.stringify({ userId: u.id }) });
          await loadAll();
          window.ps5Audio.playConfirm();
          showToast(`✨ Bem-vindo de volta, ${u.displayName}!`);
        } else {
          window.ps5Audio.playConfirm();
        }
        closeAllModals();
      });
      grid.appendChild(item);
    }
  }
  setTimeout(() => ensureScopeFocus(ov), 50);
}

onEl('usw-add-profile-btn', 'click', () => {
  hideUswDialogs();
  window.ps5Audio.playMove();
  $('usw-create-bar')?.classList.remove('hidden');
  setTimeout(() => $('usw-new-name')?.focus(), 40);
});

onEl('btn-open-user-switcher', 'click', () => { uswManageMode = false; openUserSwitcher(); });
onEl('usw-close-btn', 'click', () => { uswManageMode = false; hideUswDialogs(); closeAllModals(); });
onEl('usw-manage-btn', 'click', () => {
  uswManageMode = !uswManageMode;
  hideUswDialogs();
  window.ps5Audio.playMove();
  openUserSwitcher();
});
onEl('usw-create-cancel', 'click', () => hideUswDialogs());
onEl('usw-edit-close-btn', 'click', () => hideUswDialogs());

onEl('usw-edit-rename-btn', 'click', async () => {
  if (!uswEditTarget) return;
  const next = ($('usw-edit-name-input')?.value || '').trim();
  if (!next) return;
  const r = await api('/api/users/rename', { method: 'POST', body: JSON.stringify({ userId: uswEditTarget.id, displayName: next }) });
  if (r && r.ok) {
    hideUswDialogs();
    await loadAll();
    await openUserSwitcher();
    window.ps5Audio.playConfirm();
    showToast(`Perfil renomeado para "${next}"!`);
  }
});

onEl('usw-edit-name-input', 'keydown', (e) => {
  if (e.key === 'Enter') {
    e.preventDefault();
    $('usw-edit-rename-btn')?.click();
  }
});

onEl('usw-edit-studio-btn', 'click', async () => {
  if (!uswEditTarget) return;
  const targetId = uswEditTarget.id;
  hideUswDialogs();
  uswManageMode = false;
  await api('/api/users/switch', { method: 'POST', body: JSON.stringify({ userId: targetId }) });
  await loadAll();
  await openProfileModal();
});

onEl('usw-edit-dup-btn', 'click', async () => {
  if (!uswEditTarget) return;
  const r = await api('/api/users/duplicate', { method: 'POST', body: JSON.stringify({ userId: uswEditTarget.id }) });
  if (r && r.ok) {
    hideUswDialogs();
    window.ps5Audio.playConfirm();
    await openUserSwitcher();
    showToast(`📋 Perfil "${r.displayName}" duplicado!`);
  }
});

onEl('usw-edit-del-btn', 'click', async () => {
  if (!uswEditTarget || uswTotalUsers <= 1) return;
  if (!uswConfirmDelete) {
    uswConfirmDelete = true;
    setElText('usw-edit-del-btn', '⚠️ Confirmar Exclusão?');
    return;
  }
  const name = uswEditTarget.displayName;
  const r = await api('/api/users/delete', { method: 'POST', body: JSON.stringify({ userId: uswEditTarget.id }) });
  hideUswDialogs();
  if (r && r.ok) {
    await loadAll();
    await openUserSwitcher();
    showToast(`Perfil "${name}" removido.`);
  } else {
    showToast(r?.error || 'Não foi possível remover o perfil.');
  }
});

onEl('usw-boot-toggle', 'change', async (e) => {
  const checked = Boolean(e.target.checked);
  await saveConfigPatch({ showUserSelectOnBoot: checked });
  setElCheck('cfg-user-select-boot', checked);
  showToast(checked ? 'Seleção de perfil ativada ao iniciar' : 'Inicialização direta no último perfil ativada');
});
onEl('cfg-user-select-boot', 'change', async (e) => {
  await saveConfigPatch({ showUserSelectOnBoot: e.target.checked });
  showToast(e.target.checked ? 'Tela "Quem está jogando?" ativada no boot' : 'Boot direto ativado');
});
onEl('usw-new-name', 'keydown', (e) => {
  if (e.key === 'Enter') {
    e.preventDefault();
    $('usw-create-btn')?.click();
  }
});
let uswCreating = false;
async function submitCreateProfile(openStudioAfter = false) {
  if (uswCreating) return;
  const inp = $('usw-new-name');
  const name = inp ? inp.value.trim() : '';
  const preset = $('usw-new-preset')?.value || 'ps5';
  if (!name) { showToast('Digite o nome do novo perfil'); inp?.focus(); return; }
  uswCreating = true;
  const btn = $('usw-create-btn');
  const btnCust = $('usw-create-studio-btn');
  if (btn) btn.disabled = true;
  if (btnCust) btnCust.disabled = true;
  try {
    const res = await api('/api/users/create', { method: 'POST', body: JSON.stringify({ displayName: name, preset }) });
    if (!res || !res.ok) {
      showToast(res?.error || 'Não foi possível criar o perfil.');
      return;
    }
    inp.value = '';
    hideUswDialogs();
    uswManageMode = false;
    await loadAll();
    window.ps5Audio.playConfirm();
    if (openStudioAfter) {
      await openProfileModal();
      showToast(`✨ Perfil "${name}" criado! Personalize como quiser.`);
    } else {
      await openUserSwitcher();
      showToast(`✨ Perfil "${name}" criado!`);
    }
  } catch (err) {
    showToast(`Erro ao criar perfil: ${err.message}`);
  } finally {
    uswCreating = false;
    if (btn) btn.disabled = false;
    if (btnCust) btnCust.disabled = false;
  }
}

onEl('usw-create-btn', 'click', () => submitCreateProfile(false));
onEl('usw-create-studio-btn', 'click', () => submitCreateProfile(true));

// If boot intro splash is disabled, show Profile Select cleanly right after startup config loads
setTimeout(() => {
  const splash = $('boot-splash');
  if (!splash || splash.classList.contains('hidden')) {
    maybeShowBootUserSelect();
  }
}, 1400);


// ==========================================================================
// 7 New Pro Features: Auto-Updater, ISO->CHD, Memory Card Browser,
// Cheats Toggle Library, Activity Cards, DualSense RGB LED
// ==========================================================================

// 1. Visual Cheats Library Switcher (.pnach toggles)
function renderGameCheatToggles(serial, cheats) {
  const box = $('gopt-cheats-list');
  if (!box) return;
  if (!cheats || cheats.length === 0) {
    box.innerHTML = '';
    return;
  }
  box.innerHTML = cheats.map((c) => `
    <div style="display:flex; align-items:center; justify-content:space-between; gap:10px; padding:10px 12px; border-radius:10px; background:rgba(255,255,255,0.045); border:1px solid rgba(255,255,255,0.09);">
      <div>
        <div style="font-size:13px; font-weight:600; color:#fff;">🎮 ${escapeHtml(c.name)}</div>
        <div style="font-size:11.5px; color:var(--ps5-muted);">${escapeHtml(c.description || `${c.lineCount} patch(es) EE`)}</div>
      </div>
      <label class="ps5-switch"><input type="checkbox" data-cheat-idx="${c.index}" ${c.enabled ? 'checked' : ''} /><span></span></label>
    </div>`).join('');

  box.querySelectorAll('[data-cheat-idx]').forEach((inp) => {
    inp.addEventListener('change', async () => {
      try {
        const res = await api('/api/enhancements/cheats/toggle', {
          method: 'POST',
          body: JSON.stringify({ serial, index: Number(inp.dataset.cheatIdx), enabled: inp.checked }),
        });
        window.ps5Audio.playConfirm();
        showToast(inp.checked ? '🎮 Cheat ativado!' : 'Cheat desativado');
        if (res && res.cheats) {
          const pnachRes = await api(`/api/cheats?serial=${encodeURIComponent(serial)}`).catch(() => null);
          if (pnachRes) setElVal('gopt-pnach', pnachRes.content || '');
        }
      } catch (err) {
        showToast(err.message);
      }
    });
  });
}

// 2. Built-in ISO -> CHD Compressor
onEl('gopt-convert-chd', 'click', async () => {
  const g = state.gameOptionsTarget;
  if (!g || !g.path || !g.path.toLowerCase().endsWith('.iso')) {
    showToast('Apenas arquivos .ISO podem ser compactados para .CHD.');
    return;
  }
  const delOrig = Boolean($('gopt-chd-del-orig')?.checked);
  const btn = $('gopt-convert-chd');
  if (btn) btn.disabled = true;
  setElText('gopt-chd-status', 'Iniciando compactação .ISO → .CHD...');
  showToast('🗜 Compactando ISO para CHD em segundo plano...', 4000);

  const pollTimer = setInterval(async () => {
    try {
      const st = await api('/api/tools/chd/status');
      if (st && st.message) setElText('gopt-chd-status', `${st.message} (${st.progress || 0}%)`);
    } catch {}
  }, 900);

  try {
    const res = await api('/api/tools/chd/convert', {
      method: 'POST',
      body: JSON.stringify({ isoPath: g.path, deleteOriginal: delOrig }),
    });
    if (res && res.ok) {
      setElText('gopt-chd-status', `✅ Convertido! ${res.originalMB} MB → ${res.chdMB} MB (economizou ${res.savedMB} MB / ${res.savedPercent}%)`);
      window.ps5Audio.playNotification();
      showToast(`🗜 .CHD pronto! Economizou ${res.savedMB} MB (${res.savedPercent}%)`, 5000);
      await loadAll();
    } else {
      setElText('gopt-chd-status', `Falha: ${res?.error || 'erro desconhecido'}`);
      showToast(res?.error || 'Falha ao converter para .CHD', 4500);
    }
  } catch (err) {
    setElText('gopt-chd-status', `Erro: ${err.message}`);
    showToast(err.message);
  } finally {
    clearInterval(pollTimer);
    if (btn) btn.disabled = false;
  }
});

// 3. Real PS5 Activity Card Creator (In-Game Control Center)
onEl('cc-btn-create-activity', 'click', async () => {
  const title = window.prompt('Nome do Cartão de Atividade (ex.: Corrida Final, Chefe da Fase):', 'Momento Favorito');
  if (title === null) return;
  try {
    const res = await api('/api/activities/create', {
      method: 'POST',
      body: JSON.stringify({ title: title.trim() || 'Momento Salvo', slot: 0 }),
    });
    if (res && res.ok) {
      window.ps5Audio.playNotification();
      showToast(`🔖 Cartão de Atividade "${res.card?.title || title}" salvo no Game Hub!`, 4000);
    } else {
      showToast(res?.error || 'Inicie um jogo primeiro para criar um Cartão de Atividade.');
    }
  } catch (err) {
    showToast(err.message);
  }
});

// 4. PS5 Console-Grade Automatic System Software Updater
let latestUpdateStatus = null;
let updatePollTimer = null;
let updateCountdownTimer = null;
let updateCountdownSec = 0;
let updateDismissedVersion = '';
let pendingAutoInstallPrompt = false;

function stopUpdateCountdown() {
  if (updateCountdownTimer) {
    clearInterval(updateCountdownTimer);
    updateCountdownTimer = null;
  }
  updateCountdownSec = 0;
  $('upd-countdown-box')?.classList.add('hidden');
}

function startUpdateCountdown(seconds = 10) {
  stopUpdateCountdown();
  if (externalGameRunning) {
    pendingAutoInstallPrompt = true;
    return;
  }
  const st = latestUpdateStatus;
  if (!st || !st.ready) return;
  updateCountdownSec = seconds;
  const box = $('upd-countdown-box');
  const txt = $('upd-countdown-text');
  box?.classList.remove('hidden');
  if (txt) txt.textContent = `⚡ Reiniciando o console para instalar PCS5 v${st.latestVersion} automaticamente em ${updateCountdownSec}s...`;
  updateCountdownTimer = setInterval(() => {
    if (externalGameRunning) {
      stopUpdateCountdown();
      pendingAutoInstallPrompt = true;
      return;
    }
    updateCountdownSec--;
    if (updateCountdownSec <= 0) {
      stopUpdateCountdown();
      triggerApplyUpdateNow();
      return;
    }
    if (txt) txt.textContent = `⚡ Reiniciando o console para instalar PCS5 v${st.latestVersion} automaticamente em ${updateCountdownSec}s...`;
  }, 1000);
}

function formatEtaShort(sec) {
  if (!sec || sec <= 0) return '';
  if (sec < 60) return ` • ~${sec}s`;
  const m = Math.floor(sec / 60);
  const s = sec % 60;
  return ` • ~${m}m ${s}s`;
}

function syncUpdateUi(st) {
  if (!st) return;
  latestUpdateStatus = st;
  const cur = st.currentVersion || '1.4.0';
  const lat = st.latestVersion || cur;
  const pill = $('sys-update-pill');
  const pillTxt = $('sys-update-pill-text');
  const installBtn = $('btn-install-system-update');
  const inlineWrap = $('sys-update-inline-wrap');
  const inlineFill = $('sys-update-inline-fill');
  const inlineMeta = $('sys-update-inline-meta');

  // Update Settings row
  if (st.state === 'downloading' || st.state === 'verifying') {
    setElText('sys-update-status', st.message || `Baixando PCS5 v${lat}... ${st.progress || 0}%`);
    installBtn?.classList.add('hidden');
    inlineWrap?.classList.remove('hidden');
    if (inlineFill) inlineFill.style.width = `${st.progress || 0}%`;
    if (inlineMeta) {
      inlineMeta.textContent = st.state === 'verifying'
        ? 'Verificando integridade SHA-256...'
        : `${st.progress || 0}% • ${st.downloadedMB || 0} / ${st.totalMB || 0} MB • ${st.speedMBps || 0} MB/s${formatEtaShort(st.etaSeconds)}`;
    }
  } else if (st.ready) {
    setElText('sys-update-status', `✨ PCS5 v${lat} baixado e pronto para instalar automaticamente!`);
    if (installBtn) {
      installBtn.textContent = `⚡ Reiniciar e Instalar v${lat}`;
      installBtn.classList.remove('hidden');
    }
    inlineWrap?.classList.add('hidden');
  } else if (st.updateAvailable) {
    setElText('sys-update-status', `✨ Nova versão disponível: PCS5 v${lat} (atual: v${cur})`);
    if (installBtn) {
      installBtn.textContent = `⬇ Baixar e Instalar v${lat}`;
      installBtn.classList.remove('hidden');
    }
    inlineWrap?.classList.add('hidden');
  } else if (st.state === 'error') {
    setElText('sys-update-status', st.message || `Erro: ${st.error || 'falha na rede'}`);
    inlineWrap?.classList.add('hidden');
  } else {
    setElText('sys-update-status', `✅ Software do Sistema atualizado (PCS5 v${cur}).`);
    installBtn?.classList.add('hidden');
    inlineWrap?.classList.add('hidden');
  }

  // Update Floating Top-Right PS5 Pill
  if (pill && pillTxt) {
    if (st.state === 'downloading' || st.state === 'verifying') {
      pill.classList.remove('hidden', 'ready');
      pillTxt.textContent = st.state === 'verifying'
        ? `Verificando PCS5 v${lat}...`
        : `Baixando PCS5 v${lat} • ${st.progress || 0}%`;
    } else if (st.ready) {
      pill.classList.remove('hidden');
      pill.classList.add('ready');
      pillTxt.textContent = `✨ PCS5 v${lat} pronto • Clique para atualizar`;
    } else if (st.updateAvailable && updateDismissedVersion !== lat) {
      pill.classList.remove('hidden', 'ready');
      pillTxt.textContent = `Nova atualização: PCS5 v${lat}`;
    } else {
      pill.classList.add('hidden');
    }
  }

  // Update Modal content
  setElText('upd-ver-badge', st.updateAvailable ? `v${cur} → v${lat}` : `v${cur}`);
  setElText('upd-title', st.ready
    ? `PCS5 v${lat} Pronto para Instalar`
    : st.state === 'downloading'
      ? `Baixando Software do Sistema PCS5 v${lat}...`
      : st.updateAvailable
        ? (st.releaseTitle || `Nova Atualização PCS5 v${lat}`)
        : `PCS5 v${cur} Atualizado`);
  setElText('upd-sub', st.message || '');
  setElText('upd-notes', st.releaseNotes || 'Melhorias de desempenho Vulkan 1.3 e estabilidade do Console OS.');

  const progWrap = $('upd-progress-wrap');
  const progFill = $('upd-progress-fill');
  const progTxt = $('upd-progress-text');
  const progPct = $('upd-progress-pct');
  const primBtn = $('upd-btn-primary');
  const cancelBtn = $('upd-btn-cancel');

  if (st.state === 'downloading' || st.state === 'verifying' || st.state === 'installing') {
    progWrap?.classList.remove('hidden');
    if (progFill) progFill.style.width = `${st.state === 'installing' ? 100 : (st.progress || 0)}%`;
    if (progPct) progPct.textContent = `${st.state === 'installing' ? 100 : (st.progress || 0)}%`;
    if (progTxt) {
      progTxt.textContent = st.state === 'installing'
        ? 'Reiniciando o console para aplicar a atualização...'
        : st.state === 'verifying'
          ? 'Verificando integridade do pacote...'
          : `${st.downloadedMB || 0} / ${st.totalMB || 0} MB • ${st.speedMBps || 0} MB/s${formatEtaShort(st.etaSeconds)}`;
    }
    if (primBtn) {
      primBtn.disabled = true;
      primBtn.textContent = st.state === 'installing' ? 'Reiniciando console...' : 'Baixando atualização...';
    }
    if (cancelBtn) cancelBtn.classList.toggle('hidden', st.state === 'installing');
  } else if (st.ready) {
    progWrap?.classList.remove('hidden');
    if (progFill) progFill.style.width = '100%';
    if (progPct) progPct.textContent = '100%';
    if (progTxt) progTxt.textContent = `Download verificado (${st.totalMB || st.downloadedMB || 0} MB) — pronto para reiniciar`;
    if (primBtn) {
      primBtn.disabled = false;
      primBtn.textContent = `⚡ Reiniciar e Instalar v${lat}`;
    }
    cancelBtn?.classList.add('hidden');
  } else if (st.updateAvailable) {
    progWrap?.classList.add('hidden');
    if (primBtn) {
      primBtn.disabled = false;
      primBtn.textContent = `⬇ Baixar e Instalar v${lat}`;
    }
    cancelBtn?.classList.add('hidden');
  } else {
    progWrap?.classList.add('hidden');
    if (primBtn) {
      primBtn.disabled = true;
      primBtn.textContent = '✅ Sistema Atualizado';
    }
    cancelBtn?.classList.add('hidden');
  }
}

function openSystemUpdateModal(autoCountdown = false) {
  closeAllModals(true);
  if (latestUpdateStatus) syncUpdateUi(latestUpdateStatus);
  state.systemUpdateOpen = true;
  $('modal-system-update')?.classList.add('open');
  $('overlay-backdrop')?.classList.add('open');
  window.ps5Audio.playConfirm();
  if (autoCountdown && latestUpdateStatus && latestUpdateStatus.ready) {
    startUpdateCountdown(10);
  }
}

function ensureUpdatePolling() {
  if (updatePollTimer) return;
  updatePollTimer = setInterval(async () => {
    try {
      const st = await api('/api/system/update-status');
      const wasReady = latestUpdateStatus && latestUpdateStatus.ready;
      syncUpdateUi(st);

      if (st.state !== 'downloading' && st.state !== 'verifying' && st.state !== 'checking') {
        clearInterval(updatePollTimer);
        updatePollTimer = null;
      }

      if (st.ready && !wasReady) {
        window.ps5Audio.playNotification();
        const autoInstall = !state.config || state.config.autoUpdateInstall !== false;
        if (autoInstall && updateDismissedVersion !== st.latestVersion) {
          if (externalGameRunning) {
            pendingAutoInstallPrompt = true;
            showToast(`✨ PCS5 v${st.latestVersion} baixado! Será instalado quando você sair do jogo.`, 4500);
          } else {
            openSystemUpdateModal(true);
          }
        } else {
          showToast(`✨ PCS5 v${st.latestVersion} baixado e pronto para instalar!`, 4500);
        }
      }
    } catch {
      clearInterval(updatePollTimer);
      updatePollTimer = null;
    }
  }, 650);
}

async function triggerApplyUpdateNow() {
  stopUpdateCountdown();
  try {
    const res = await api('/api/system/apply-update', { method: 'POST', body: '{}' });
    if (res && res.ok) {
      window.ps5Audio.playConfirm();
      syncUpdateUi({ ...(latestUpdateStatus || {}), state: 'installing', progress: 100, message: res.message });
      showToast(res.message || 'Reiniciando PCS5 para instalar atualização...', 6000);
    } else {
      showToast(res?.error || 'Falha ao iniciar atualização automática.');
    }
  } catch (err) {
    showToast(`Erro ao aplicar atualização: ${err.message}`);
  }
}

async function runSystemUpdateCheck({ manual = false, auto = false } = {}) {
  if (manual) setElText('sys-update-status', 'Verificando atualizações do Software do Sistema PCS5...');
  try {
    const qs = auto ? '?auto=1' : '';
    const st = await api(`/api/system/check-update${qs}`);
    syncUpdateUi(st);

    if (st && (st.state === 'downloading' || st.state === 'verifying')) {
      ensureUpdatePolling();
      if (manual) openSystemUpdateModal(false);
    } else if (st && st.ready) {
      const autoInstall = !state.config || state.config.autoUpdateInstall !== false;
      if (manual) {
        openSystemUpdateModal(false);
      } else if (autoInstall && updateDismissedVersion !== st.latestVersion) {
        if (externalGameRunning) pendingAutoInstallPrompt = true;
        else openSystemUpdateModal(true);
      }
    } else if (st && st.updateAvailable) {
      if (manual) {
        window.ps5Audio.playNotification();
        openSystemUpdateModal(false);
      }
    } else if (manual) {
      showToast(`✅ Seu PCS5 já está atualizado (v${st?.currentVersion || '1.4.0'})!`);
    }
  } catch (err) {
    if (manual) {
      setElText('sys-update-status', `Erro ao verificar: ${err.message}`);
      showToast(`Erro ao verificar atualização: ${err.message}`);
    }
  }
}

function onReturnedFromGameCheckPendingUpdate() {
  if (pendingAutoInstallPrompt && latestUpdateStatus && latestUpdateStatus.ready && !externalGameRunning) {
    pendingAutoInstallPrompt = false;
    openSystemUpdateModal(true);
  }
}

window.__pcs5OpenUpdateCheck = () => runSystemUpdateCheck({ manual: true, auto: false });

onEl('btn-check-system-update', 'click', () => runSystemUpdateCheck({ manual: true, auto: false }));

onEl('btn-install-system-update', 'click', async () => {
  if (latestUpdateStatus && latestUpdateStatus.ready) {
    openSystemUpdateModal(false);
    await triggerApplyUpdateNow();
    return;
  }
  const url = (latestUpdateStatus && latestUpdateStatus.downloadUrl) || '';
  if (!url) {
    await runSystemUpdateCheck({ manual: true, auto: false });
    return;
  }
  const st = await api('/api/system/download-update', {
    method: 'POST',
    body: JSON.stringify({ downloadUrl: url, autoApply: true }),
  }).catch((e) => ({ ok: false, error: e.message }));
  syncUpdateUi(st);
  openSystemUpdateModal(false);
  ensureUpdatePolling();
});

onEl('sys-update-pill', 'click', () => openSystemUpdateModal(false));

onEl('close-system-update', 'click', () => {
  stopUpdateCountdown();
  if (latestUpdateStatus && latestUpdateStatus.latestVersion)
    updateDismissedVersion = latestUpdateStatus.latestVersion;
  closeAllModals();
});

onEl('upd-btn-later', 'click', () => {
  stopUpdateCountdown();
  if (latestUpdateStatus && latestUpdateStatus.latestVersion)
    updateDismissedVersion = latestUpdateStatus.latestVersion;
  closeAllModals();
  showToast('Atualização adiada. Você pode instalar pelo aviso no canto superior quando quiser.');
});

onEl('upd-btn-cancel', 'click', async () => {
  stopUpdateCountdown();
  const st = await api('/api/system/cancel-update', { method: 'POST', body: '{}' }).catch(() => null);
  if (st) syncUpdateUi(st);
  showToast('Download da atualização cancelado.');
});

onEl('upd-btn-primary', 'click', async () => {
  stopUpdateCountdown();
  if (latestUpdateStatus && latestUpdateStatus.ready) {
    await triggerApplyUpdateNow();
    return;
  }
  const url = (latestUpdateStatus && latestUpdateStatus.downloadUrl) || '';
  if (!url) return;
  const st = await api('/api/system/download-update', {
    method: 'POST',
    body: JSON.stringify({ downloadUrl: url, autoApply: true }),
  }).catch((e) => ({ ok: false, error: e.message }));
  syncUpdateUi(st);
  ensureUpdatePolling();
});

// Automatic console startup check + post-update celebration + periodic 2-hour background check
setTimeout(async () => {
  try {
    const curSt = await api('/api/system/update-status');
    if (curSt) {
      syncUpdateUi(curSt);
      if (curSt.justUpdatedVersion) {
        window.ps5Audio.playTrophyUnlock('gold');
        showToast(`✨ Software do Sistema atualizado para PCS5 v${curSt.justUpdatedVersion}!`, 6500);
        api('/api/system/dismiss-just-updated', { method: 'POST', body: '{}' }).catch(() => {});
      }
    }
    if (!state.config || state.config.autoUpdateCheck !== false) {
      await runSystemUpdateCheck({ manual: false, auto: true });
    }
  } catch {}
}, 4500);

setInterval(() => {
  if (!externalGameRunning && (!state.config || state.config.autoUpdateCheck !== false)) {
    runSystemUpdateCheck({ manual: false, auto: true }).catch(() => {});
  }
}, 2 * 60 * 60 * 1000);

// 5. DualSense RGB Lightbar Sync & Trophy Flash
onEl('btn-dualsense-sync-led', 'click', async () => {
  const accent = (state.config && state.config.customization && state.config.customization.accentColor) || '#58c4ff';
  const res = await api('/api/dualsense/led', { method: 'POST', body: JSON.stringify({ color: accent }) }).catch(() => null);
  window.ps5Audio.playConfirm();
  showToast(res && res.devicesUpdated > 0
    ? `🎮 LED do DualSense sincronizado com ${accent}!`
    : `Cor ${accent} pronta (conecte um DualSense via USB para ativar o LED).`);
});

onEl('btn-dualsense-test-gold', 'click', async () => {
  await api('/api/dualsense/led', { method: 'POST', body: JSON.stringify({ flashTrophy: true }) }).catch(() => {});
  window.ps5Audio.playTrophyUnlock('gold');
  showToast('🏆 Flash dourado de Troféu enviado ao DualSense!');
});

// 6. Visual PS2 Memory Card Save Browser
onEl('mc-inspect-slot1', 'click', async () => {
  const slot1 = $('mc-slot1-select')?.value || (state.config && state.config.memcardSlot1) || 'Mcd001.ps2';
  const panel = $('mc-inspector-panel');
  const list = $('mc-inspector-list');
  if (!panel || !list) return;
  panel.classList.remove('hidden');
  setElText('mc-inspector-title', `🔍 Saves dentro de ${slot1}`);
  list.innerHTML = '<small style="color:var(--ps5-muted);">Lendo sistema de arquivos PS2...</small>';
  try {
    const res = await api(`/api/memcards/inspect?file=${encodeURIComponent(slot1)}`);
    if (!res || !res.ok) {
      list.innerHTML = `<small style="color:#fca5a5;">${escapeHtml(res?.error || 'Cartão vazio ou não formatado.')}</small>`;
      return;
    }
    setElText('mc-inspector-sub', `${res.fileName} • ${res.sizeMB} MB • ${res.saveCount} save(s) encontrado(s)`);
    if (!res.saves || res.saves.length === 0) {
      list.innerHTML = '<small style="color:var(--ps5-muted);">Nenhum save de jogo PS2 encontrado neste Memory Card ainda.</small>';
      return;
    }
    list.innerHTML = res.saves.map((s) => `
      <div style="padding:12px 14px; border-radius:12px; background:rgba(255,255,255,0.05); border:1px solid rgba(88,196,255,0.22); display:flex; flex-direction:column; gap:4px;">
        <div style="display:flex; justify-content:space-between; align-items:center; gap:6px;">
          <strong style="font-size:13px; color:#fff;">💾 ${escapeHtml(s.serial)}</strong>
          <span style="font-size:11px; color:#7dd3fc;">~${s.estimatedKB} KB</span>
        </div>
        <div style="font-size:11.5px; color:rgba(255,255,255,0.72); word-break:break-all;">${escapeHtml(s.name)}</div>
        <div style="font-size:11px; color:var(--ps5-muted);">${s.filesCount} arquivo(s) ${s.modified ? '• ' + escapeHtml(s.modified) : ''}</div>
      </div>`).join('');
    window.ps5Audio.playConfirm();
  } catch (err) {
    list.innerHTML = `<small style="color:#fca5a5;">Erro: ${escapeHtml(err.message)}</small>`;
  }
});

onEl('mc-backup-slot1', 'click', async () => {
  const slot1 = $('mc-slot1-select')?.value || (state.config && state.config.memcardSlot1) || 'Mcd001.ps2';
  try {
    const res = await api('/api/memcards/backup', { method: 'POST', body: JSON.stringify({ name: slot1 }) });
    if (res && res.ok) {
      window.ps5Audio.playNotification();
      showToast(`💾 Backup criado: memcards/backups/${res.fileName}`, 4200);
    } else {
      showToast(res?.error || 'Falha ao criar backup.');
    }
  } catch (err) {
    showToast(err.message);
  }
});

onEl('mc-inspector-close', 'click', () => {
  $('mc-inspector-panel')?.classList.add('hidden');
});

// ==========================================================================
// PlayStation 3 (Núcleo Nativo Integrado) Settings & Library Integration
// ==========================================================================
(function wirePs3Subtabs() {
  const bar = $('ps3-subtabs');
  if (!bar) return;
  const panel = bar.closest('.settings-panel');
  const btns = Array.from(bar.querySelectorAll('.subtab-btn[data-subtab]'));
  const panes = panel ? Array.from(panel.querySelectorAll('[data-subpanel]')) : [];
  btns.forEach((btn) => {
    btn.addEventListener('click', () => {
      const target = btn.dataset.subtab;
      btns.forEach((b) => b.classList.toggle('active', b === btn));
      panes.forEach((p) => p.classList.toggle('hidden', p.dataset.subpanel !== target));
      if (window.ps5Audio) window.ps5Audio.playMove();
    });
  });
})();

async function refreshPs3Status() {
  try {
    const st = await api('/api/ps3/status');
    if (!st || !st.ok) return;

    const engBadge = $('ps3-engine-badge');
    if (engBadge) {
      engBadge.textContent = st.engineReady ? 'Pronto (Embutido)' : 'Não encontrado';
      engBadge.classList.toggle('valid', Boolean(st.engineReady));
    }
    setElText('ps3-engine-path', st.engineReady ? 'Núcleo PlayStation 3 integrado e gerenciado 100% pelo PCS5.' : 'Núcleo PS3 não encontrado.');

    const fwBadge = $('ps3-fw-badge');
    if (fwBadge) {
      fwBadge.textContent = st.firmwareInstalled ? `Instalado (v${st.firmwareVersion || 'OFW'})` : 'Não instalado';
      fwBadge.classList.toggle('valid', Boolean(st.firmwareInstalled));
    }
    setElText(
      'ps3-fw-status',
      st.firmwareInstalled
        ? `Firmware oficial PS3 v${st.firmwareVersion || 'OFW'} pronto • ${st.gamesCount || 0} jogo(s) PS3 detectado(s).`
        : 'Importe o arquivo gratuito PS3UPDAT.PUP da Sony uma única vez.'
    );

    setElVal('cfg-ps3-renderer', st.renderer || 'Vulkan');
    setElVal('cfg-ps3-scale', String(st.resolutionScale || 150));
    setElVal('cfg-ps3-aspect', st.aspectRatio || '16:9');
    setElVal('cfg-ps3-aniso', String(st.anisotropy ?? 16));
    setElVal('cfg-ps3-framelimit', st.frameLimit || 'Auto');
    setElVal('cfg-ps3-shader', st.shaderMode || 'Async Shader Recompiler');
    setElCheck('cfg-ps3-vsync', st.vsync !== false);
    setElCheck('cfg-ps3-wcb', Boolean(st.writeColorBuffers));
    setElCheck('cfg-ps3-rcb', Boolean(st.readColorBuffers));
    setElCheck('cfg-ps3-strict', Boolean(st.strictRendering));
    setElCheck('cfg-ps3-fps', st.showFps !== false);
    setElVal('cfg-ps3-spu-block', st.spuBlockSize || 'Safe');
    setElVal('cfg-ps3-spu-threads', String(st.spuThreads ?? 0));
    setElVal('cfg-ps3-pad', st.padHandler || 'XInput');
    setElVal('cfg-ps3-lang', st.consoleLanguage || 'Portuguese (Brazil)');
    setElVal('cfg-ps3-vol', String(st.audioVolume || 100));
    setElCheck('cfg-ps3-timestretch', st.timeStretching !== false);

    const list = $('ps3-dirs-list');
    if (list) {
      const dirs = st.gamesDirs || [];
      if (dirs.length === 0) {
        list.innerHTML = '<small style="color:var(--ps5-muted);">Pastas padrão monitoradas automaticamente: <code>Games\\PS3</code> e jogos instalados via <code>.PKG</code>.</small>';
      } else {
        list.innerHTML = '';
        for (const d of dirs) {
          const row = document.createElement('div');
          row.className = 'setting-row';
          row.style.padding = '8px 12px';
          row.innerHTML = `<span style="font-size:12px; word-break:break-all;">📁 ${escapeHtml(d)}</span><button type="button" class="btn-pill" style="height:28px; font-size:11.5px;">Remover</button>`;
          row.querySelector('button').addEventListener('click', async () => {
            await api('/api/ps3/remove-dir', { method: 'POST', body: JSON.stringify({ dir: d }) });
            await refreshPs3Status();
            await loadAll();
            showToast('Pasta PS3 removida.');
          });
          list.appendChild(row);
        }
      }
    }
  } catch {}
}

document.querySelector('#settings-nav button[data-sec="ps3"]')?.addEventListener('click', () => {
  refreshPs3Status();
});

onEl('btn-ps3-import-fw', 'click', async () => {
  const btn = $('btn-ps3-import-fw');
  if (btn) btn.disabled = true;
  showToast('Selecione o arquivo PS3UPDAT.PUP oficial da Sony...', 4000);
  try {
    const r = await api('/api/ps3/import-firmware', { method: 'POST', body: '{}' });
    if (r && r.cancelled) return;
    if (r && r.ok) {
      window.ps5Audio.playNotification();
      showToast(`✨ ${r.message}`, 5000);
      await refreshPs3Status();
    } else {
      showToast(r?.message || 'Falha ao importar Firmware PS3.', 5000);
    }
  } catch (err) {
    showToast(err.message, 5000);
  } finally {
    if (btn) btn.disabled = false;
  }
});

onEl('btn-ps3-install-pkg', 'click', async () => {
  const btn = $('btn-ps3-install-pkg');
  if (btn) btn.disabled = true;
  showToast('Selecione o arquivo .PKG do jogo PS3...', 4000);
  try {
    const r = await api('/api/ps3/install-pkg', { method: 'POST', body: '{}' });
    if (r && r.cancelled) return;
    if (r && r.ok) {
      window.ps5Audio.playNotification();
      showToast(`📦 ${r.message}`, 5000);
      await refreshPs3Status();
      await loadAll();
    } else {
      showToast(r?.message || 'Falha ao instalar .PKG.', 5000);
    }
  } catch (err) {
    showToast(err.message, 5000);
  } finally {
    if (btn) btn.disabled = false;
  }
});

onEl('btn-ps3-add-dir', 'click', async () => {
  try {
    const r = await api('/api/ps3/add-dir', { method: 'POST', body: '{}' });
    if (r && r.ok) {
      window.ps5Audio.playConfirm();
      showToast(`📁 Pasta PS3 adicionada: ${r.dir}`);
      await refreshPs3Status();
      await loadAll();
    }
  } catch (err) {
    showToast(err.message);
  }
});

onEl('cfg-ps3-renderer', 'change', (e) => saveConfigPatch({ ps3Renderer: e.target.value }));
onEl('cfg-ps3-scale', 'change', (e) => saveConfigPatch({ ps3ResolutionScale: Number(e.target.value) || 150 }));
onEl('cfg-ps3-aspect', 'change', (e) => saveConfigPatch({ ps3AspectRatio: e.target.value }));
onEl('cfg-ps3-aniso', 'change', (e) => saveConfigPatch({ ps3Anisotropy: Number(e.target.value) || 0 }));
onEl('cfg-ps3-framelimit', 'change', (e) => saveConfigPatch({ ps3FrameLimit: e.target.value }));
onEl('cfg-ps3-shader', 'change', (e) => saveConfigPatch({ ps3ShaderMode: e.target.value }));
onEl('cfg-ps3-vsync', 'change', (e) => saveConfigPatch({ ps3Vsync: e.target.checked }));
onEl('cfg-ps3-wcb', 'change', (e) => saveConfigPatch({ ps3WriteColorBuffers: e.target.checked }));
onEl('cfg-ps3-rcb', 'change', (e) => saveConfigPatch({ ps3ReadColorBuffers: e.target.checked }));
onEl('cfg-ps3-strict', 'change', (e) => saveConfigPatch({ ps3StrictRendering: e.target.checked }));
onEl('cfg-ps3-fps', 'change', (e) => saveConfigPatch({ ps3ShowFps: e.target.checked }));
onEl('cfg-ps3-spu-block', 'change', (e) => saveConfigPatch({ ps3SpuBlockSize: e.target.value }));
onEl('cfg-ps3-spu-threads', 'change', (e) => saveConfigPatch({ ps3SpuThreads: Number(e.target.value) || 0 }));
onEl('cfg-ps3-pad', 'change', (e) => saveConfigPatch({ ps3PadHandler: e.target.value }));
onEl('cfg-ps3-lang', 'change', (e) => saveConfigPatch({ ps3ConsoleLanguage: e.target.value }));
onEl('cfg-ps3-vol', 'change', (e) => saveConfigPatch({ ps3AudioVolume: Number(e.target.value) || 100 }));
onEl('cfg-ps3-timestretch', 'change', (e) => saveConfigPatch({ ps3TimeStretching: e.target.checked }));

onEl('lib-filter-platform', 'change', () => renderLibraryGrid());

// PS3 1-Click Graphics Presets
async function applyPs3Preset(scale, aniso, label) {
  await saveConfigPatch({
    ps3Renderer: 'Vulkan',
    ps3ResolutionScale: scale,
    ps3Anisotropy: aniso,
    ps3ShaderMode: 'Async Recompiler with Shader Interpreter',
    ps3FrameLimit: 'Auto',
    ps3Vsync: true,
  });
  await refreshPs3Status();
  window.ps5Audio.playConfirm();
  showToast(`⚡ Perfil PS3 aplicado: ${label}`);
}
onEl('btn-ps3-preset-720', 'click', () => applyPs3Preset(100, 4, '720p Leve'));
onEl('btn-ps3-preset-1080', 'click', () => applyPs3Preset(150, 16, '1080p PS5 Remaster ★'));
onEl('btn-ps3-preset-1440', 'click', () => applyPs3Preset(200, 16, '1440p Ultra QHD'));
onEl('btn-ps3-preset-4k', 'click', () => applyPs3Preset(300, 16, '4K UHD (2160p)'));

// PS3 Visual Save Browser & 1-Click Backup
async function renderPs3SavesList() {
  const list = $('ps3-saves-list');
  if (!list) return;
  list.innerHTML = '<small style="color:var(--ps5-muted);">Escaneando saves do PlayStation 3...</small>';
  try {
    const r = await api('/api/ps3/saves');
    const saves = (r && r.saves) || [];
    if (saves.length === 0) {
      list.innerHTML = '<small style="color:var(--ps5-muted);">Nenhum save de PS3 criado ainda. Jogue e salve um jogo PS3 para vê-lo aqui.</small>';
      return;
    }
    list.innerHTML = saves.map((s) => `
      <div style="padding:10px 12px; border-radius:12px; background:rgba(255,255,255,0.04); border:1px solid rgba(255,255,255,0.1); display:flex; gap:10px; align-items:center;">
        ${s.iconUrl ? `<img src="${escapeHtml(s.iconUrl)}" alt="" style="width:52px; height:32px; object-fit:cover; border-radius:6px; flex-shrink:0;" />` : '<div style="width:42px; height:32px; border-radius:6px; background:rgba(59,130,246,0.2); display:grid; place-items:center; font-size:11px; font-weight:700;">PS3</div>'}
        <div style="min-width:0; flex:1;">
          <strong style="font-size:12.5px; color:#fff; display:block; white-space:nowrap; overflow:hidden; text-overflow:ellipsis;">${escapeHtml(s.title)}</strong>
          <small style="font-size:11px; color:var(--ps5-muted); display:block; white-space:nowrap; overflow:hidden; text-overflow:ellipsis;">${escapeHtml(s.subtitle || s.folder)}</small>
          <small style="font-size:10.5px; color:rgba(147,197,253,0.75);">${s.sizeKb} KB • ${s.filesCount} arq • ${escapeHtml(s.modified)}</small>
        </div>
      </div>`).join('');
  } catch (err) {
    list.innerHTML = `<small style="color:#fca5a5;">Erro: ${escapeHtml(err.message)}</small>`;
  }
}

onEl('btn-ps3-scan-saves', 'click', async () => {
  await renderPs3SavesList();
  window.ps5Audio.playConfirm();
});

onEl('btn-ps3-backup-saves', 'click', async () => {
  try {
    const r = await api('/api/ps3/saves/backup', { method: 'POST', body: '{}' });
    if (r && r.ok) {
      window.ps5Audio.playNotification();
      showToast(`💾 Backup PS3 criado: data/ps3-saves-backup/${r.fileName}`, 4600);
    } else {
      showToast(r?.error || 'Nenhum save PS3 encontrado ainda.');
    }
  } catch (err) {
    showToast(err.message);
  }
});

// PS3 Local 2P / 4P Co-op 1-Click Presets
async function applyPs3Coop(preset, label) {
  try {
    const r = await api('/api/ps3/local-coop', { method: 'POST', body: JSON.stringify({ preset }) });
    if (r && r.ok) {
      window.ps5Audio.playConfirm();
      showToast(`🎮 Multiplayer Local PS3 configurado: ${label}`);
    }
  } catch (err) {
    showToast(err.message);
  }
}
onEl('btn-ps3-coop-2p', 'click', () => applyPs3Coop('2pads', '2 Controles (P1 + P2)'));
onEl('btn-ps3-coop-pk', 'click', () => applyPs3Coop('pad_kb', 'Controle 1 + Teclado (P2)'));
onEl('btn-ps3-coop-4p', 'click', () => applyPs3Coop('4pads', '4 Jogadores (P1–P4)'));

// ==========================================================================
// Beginner-Friendly + Pro UX: Home Platform Filter & Settings Easy/Pro Mode
// ==========================================================================
state.homePlatformFilter = 'all';
document.querySelectorAll('#home-platform-pills [data-home-plat]').forEach((btn) => {
  btn.addEventListener('click', () => {
    state.homePlatformFilter = btn.dataset.homePlat || 'all';
    document.querySelectorAll('#home-platform-pills [data-home-plat]').forEach((b) =>
      b.classList.toggle('active', b === btn)
    );
    window.ps5Audio.playMove();
    if (state.selectedSlot >= 1 && state.selectedSlot <= state.games.length) {
      const cur = state.games[state.selectedSlot - 1];
      const curPlat = (cur?.platform || 'ps2').toLowerCase();
      if (state.homePlatformFilter !== 'all' && curPlat !== state.homePlatformFilter) {
        const firstMatch = state.games.findIndex((g) => (g.platform || 'ps2').toLowerCase() === state.homePlatformFilter);
        state.selectedSlot = firstMatch >= 0 ? firstMatch + 1 : 0;
      }
    }
    renderCarousel();
    renderHero();
  });
});

function applySettingsUiMode(isPro) {
  const modal = $('modal-settings');
  if (modal) modal.classList.toggle('easy-mode', !isPro);
  $('btn-mode-easy')?.classList.toggle('active', !isPro);
  $('btn-mode-pro')?.classList.toggle('active', isPro);
  try { localStorage.setItem('pcs5_settings_pro_mode', isPro ? '1' : '0'); } catch {}
  if (!isPro) {
    const activeNav = document.querySelector('#settings-nav button.active');
    if (activeNav && activeNav.dataset.proTab === 'true') {
      selectSettingsSection('graphics');
    }
  }
}

onEl('btn-mode-easy', 'click', () => {
  applySettingsUiMode(false);
  window.ps5Audio.playMove();
  showToast('🟢 Modo Fácil ativado — apenas configurações essenciais visíveis');
});
onEl('btn-mode-pro', 'click', () => {
  applySettingsUiMode(true);
  window.ps5Audio.playMove();
  showToast('⚙️ Modo Avançado ativado — todos os ajustes técnicos liberados');
});

(() => {
  let savedPro = false;
  try { savedPro = localStorage.getItem('pcs5_settings_pro_mode') === '1'; } catch {}
  applySettingsUiMode(savedPro);
})();

// Welcome Hub Beginner Quick-Action Buttons
onEl('wh-qa-add-games', 'click', (e) => {
  e.stopPropagation();
  window.ps5Audio.playConfirm();
  pickIsoFolder();
});
onEl('wh-qa-ps3', 'click', (e) => {
  e.stopPropagation();
  window.ps5Audio.playConfirm();
  openSettings('ps3');
  refreshPs3Status();
});
onEl('wh-qa-wallpaper', 'click', (e) => {
  e.stopPropagation();
  window.ps5Audio.playConfirm();
  openSettings('personalize');
  document.querySelector('#pers-subtabs button[data-subtab="pers-media"]')?.click();
});
onEl('wh-qa-guide', 'click', (e) => {
  e.stopPropagation();
  window.ps5Audio.playConfirm();
  $('btn-guide')?.click();
});

// Control Center Quick Shortcuts & Live Game Volume Slider
onEl('cc-open-pad-settings', 'click', () => {
  setControlCenter(false);
  openSettings('controllers');
});
onEl('cc-open-ps3-settings', 'click', () => {
  setControlCenter(false);
  openSettings('ps3');
  refreshPs3Status();
});
onEl('cc-emu-vol-slider', 'input', (e) => {
  setElText('cc-emu-vol-val', `${e.target.value}%`);
});
onEl('cc-emu-vol-slider', 'change', async (e) => {
  const v = Number(e.target.value) || 100;
  setElText('cc-emu-vol-val', `${v}%`);
  await saveConfigPatch({ emuVolume: v, ps3AudioVolume: v });
  showToast(`🔊 Volume dos jogos: ${v}%`);
});

// Media Hub Spotlight Shortcuts
onEl('media-open-ps3', 'click', () => {
  window.ps5Audio.playConfirm();
  openSettings('ps3');
  refreshPs3Status();
});
onEl('media-open-gallery', 'click', () => {
  window.ps5Audio.playConfirm();
  openGallery();
});
onEl('media-open-netplay', 'click', () => {
  window.ps5Audio.playConfirm();
  $('btn-netplay')?.click();
});
