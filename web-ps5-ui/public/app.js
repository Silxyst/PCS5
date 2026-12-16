// language: JavaScript, file: web-ps5-ui/public/app.js, target: PCS5 PlayStation 5 Console OS
const state = {
  config: null,
  games: [],
  projectStatus: null,
  systemStats: null,
  captures: [],
  galleryFilter: 'all',
  lightboxItem: null,
  gameOptionsTarget: null,
  selectedSlot: 0, // 0 = Boas-vindas (Welcome Hub), 1..N = Jogos
  activeTab: 'games',
  hubScrolled: false,
  controlCenterOpen: false,
  settingsOpen: false,
  libraryOpen: false,
  projectOpen: false,
  galleryOpen: false,
  switcherOpen: false,
  gameOptionsOpen: false,
  pcsx2Ready: false,
  hasLocalGames: false,
  lastPadMove: 0,
  detectedLayout: null,
  connectedPads: [],
  prevButtonsByPad: {},
};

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

function updateClock() {
  const now = new Date();
  $('clock').textContent = now.toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' });
}
setInterval(updateClock, 1000);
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
  refreshConnectedPads();
  renderCarousel();
  renderHero();
  renderProjectStatus(projectStatus);
  renderSystemStats(systemStats);
  renderLibraryGrid();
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
    avatar.style.backgroundImage = `url('/api/cover?file=${encodeURIComponent(cust.avatarImage)}')`;
  } else {
    avatar.classList.remove('has-img');
    avatar.style.backgroundImage = '';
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
  $('hero-upscale-chip').textContent = `${upscaleLabel(c.upscale || 3)} • Software Renderer`;
  $('cc-pcsx2-status').textContent = 'PCS5.Core v1.0 (R5900 + GS Nativo)';

  setElText('cfg-pcsx2-label', c.pcsx2Path || 'Não configurado');
  setElText('cfg-bios-label', c.biosDir || 'Não configurado');
  setElText('cfg-isodirs-label', (c.isoDirs && c.isoDirs.length)
    ? c.isoDirs.join('  |  ')
    : 'Nenhuma pasta adicionada (Modo Demonstração)');
  setElVal('cfg-covers-dir', c.coversDir || '');
  setElVal('cfg-renderer', 'Software');
  setElVal('cfg-upscale', String(c.upscale || 3));
  setElCheck('cfg-widescreen', c.widescreen !== false);
  setElVal('cfg-anisotropy', String(c.anisotropy ?? 16));
  setElCheck('cfg-vsync', c.vsync !== false);
  setElCheck('cfg-nointerlace', c.noInterlacing !== false);
  setElCheck('cfg-showfps', Boolean(c.showFps));
  setElCheck('cfg-showres', Boolean(c.showResolution));
  setElCheck('cfg-fullscreen', Boolean(c.fullscreen));
  setElCheck('cfg-bigpicture', Boolean(c.bigPicture));
  setElVal('cfg-username', c.username || 'AN0N');
  setElVal('cfg-emu-vol', String(c.emuVolume ?? 100));
  setElText('val-emu-vol', `${c.emuVolume ?? 100}%`);
  setElCheck('cfg-fastboot', Boolean(c.fastBoot));
  setElCheck('cfg-cheats', Boolean(c.cheats));
  setElCheck('cfg-autosavestate', Boolean(c.autoSaveState));
  setElCheck('cfg-uiaudio', Boolean(c.uiAudio));
  setElCheck('cfg-showcase', Boolean(c.showShowcaseWhenEmpty));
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
    ? cust.customWallpaper.split('\\').pop()
    : 'Nenhuma imagem selecionada';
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
  strip.innerHTML = '';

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
  strip.appendChild(welcomeTile);

  state.games.forEach((game, idx) => {
    const slot = idx + 1;
    const tile = document.createElement('div');
    tile.className = `game-tile ${state.selectedSlot === slot ? 'active' : ''}`;
    const hasCover = Boolean(game.coverUrl);
    tile.innerHTML = `
      <div class="game-tile-inner">
        <div class="tile-art ${hasCover ? '' : 'no-cover'}" style="${tileBackgroundStyle(game)}">
          ${game.favorite ? '<span class="tile-fav-dot">★</span>' : ''}
          ${!hasCover ? `<div class="tile-monogram">${game.title}</div>` : ''}
          <span class="tile-disc-icon">◎</span>
        </div>
      </div>
    `;
    tile.addEventListener('click', () => {
      if (state.selectedSlot === slot) launchSelectedGame('default');
      else selectSlot(slot);
    });
    strip.appendChild(tile);
  });

  // Project & BIOS Inspector utility tile (matching PS5 Media Gallery tile)
  const inspTile = document.createElement('div');
  inspTile.className = 'game-tile utility-tile';
  inspTile.title = 'Inspetor do Sistema PCS5 & BIOS';
  inspTile.innerHTML = `
    <div class="game-tile-inner">
      <svg width="26" height="26" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9"><rect x="3" y="4" width="18" height="14" rx="2"/><path d="M8 20h8"/><path d="M9 11l2 2 4-4"/></svg>
      <div style="font-size:10.5px;">PCS5</div>
    </div>
  `;
  inspTile.addEventListener('click', openProjectInspector);
  strip.appendChild(inspTile);

  // Media Gallery utility tile
  const galTile = document.createElement('div');
  galTile.className = 'game-tile utility-tile';
  galTile.title = 'Galeria de Mídia PCS5 (F5)';
  galTile.innerHTML = `
    <div class="game-tile-inner">
      <svg width="26" height="26" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9"><rect x="3" y="4" width="18" height="16" rx="2"/><circle cx="8.5" cy="9.5" r="1.5"/><path d="M21 15l-5-5L5 20"/></svg>
      <div style="font-size:10.5px;">Galeria</div>
    </div>
  `;
  galTile.addEventListener('click', openGallery);
  strip.appendChild(galTile);

  // PS5 Game Library utility tile (matching PS5 9-dot + controller icon)
  const libTile = document.createElement('div');
  libTile.className = 'game-tile utility-tile';
  libTile.title = 'Biblioteca de Jogos';
  libTile.innerHTML = `
    <div class="game-tile-inner">
      <svg width="26" height="26" viewBox="0 0 24 24" fill="currentColor">
        <circle cx="5" cy="5" r="1.6"/><circle cx="10.5" cy="5" r="1.6"/><circle cx="16" cy="5" r="1.6"/>
        <circle cx="5" cy="10.5" r="1.6"/><circle cx="10.5" cy="10.5" r="1.6"/><circle cx="16" cy="10.5" r="1.6"/>
        <path d="M11 14c-1.5 0-2.7 1-3 2.5L7.3 20c-.2 1 .6 2 1.6 2 .8 0 1.4-.5 1.7-1.2l.4-.8h5l.4.8c.3.7.9 1.2 1.7 1.2 1 0 1.8-1 1.6-2l-.7-3.5C18.7 15 17.5 14 16 14h-5z"/>
      </svg>
    </div>
  `;
  libTile.addEventListener('click', openLibrary);
  strip.appendChild(libTile);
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
    strip.innerHTML = '';
    list.forEach((item) => {
      const el = document.createElement('div');
      el.className = 'activity-card';
      el.innerHTML = `
        <div>
          <div class="activity-tag">${item.tag}</div>
          <h4>${item.title}</h4>
        </div>
        <p>${item.desc}</p>
      `;
      el.addEventListener('click', item.action);
      strip.appendChild(el);
    });
  };

  renderCardsList(cards);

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
    $('strip-active-name').textContent = 'Boas-vindas';
    $('backdrop-layer').style.background = 'radial-gradient(ellipse at 65% 24%, #1a2d4e 0%, #091224 52%, #03060d 100%)';
    if (cust.bgMode === 'custom' && cust.customWallpaper) {
      bgImg.style.backgroundImage = `url('/api/cover?file=${encodeURIComponent(cust.customWallpaper)}')`;
      bgImg.classList.add('visible');
    } else {
      bgImg.classList.remove('visible');
      bgImg.style.backgroundImage = '';
    }
  } else {
    const [c1, c2, c3] = game.gradient || ['#0d2238', '#1f4e5f', '#070d19'];
    $('backdrop-layer').style.background = `radial-gradient(ellipse at 72% 26%, ${c2} 0%, ${c1} 48%, ${c3} 100%)`;

    if (cust.bgMode === 'custom' && cust.customWallpaper) {
      bgImg.style.backgroundImage = `url('/api/cover?file=${encodeURIComponent(cust.customWallpaper)}')`;
      bgImg.classList.add('visible');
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

  const activeTile = $('game-strip').children[state.selectedSlot];
  if (activeTile) {
    activeTile.scrollIntoView({ behavior: 'smooth', inline: 'center', block: 'nearest' });
  }
}

function selectSlot(slot) {
  const clamped = Math.max(0, Math.min(state.games.length, slot));
  if (clamped === state.selectedSlot) return;
  state.selectedSlot = clamped;
  window.ps5Audio.playMove();
  const children = Array.from($('game-strip').children);
  children.forEach((el, i) => {
    if (i <= state.games.length) {
      el.classList.toggle('active', i === clamped);
    }
  });
  renderHero();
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
  $('home-track').classList.toggle('hub-scrolled', scrolled);
  $('hub-cue-text').textContent = scrolled
    ? 'Voltar para a Barra de Jogos (↑)'
    : 'Rolar para Cartões de Atividade do Jogo';
  window.ps5Audio.playMove();
}

function switchTab(tab) {
  state.activeTab = tab;
  setHubScrolled(false);
  window.ps5Audio.playMove();
  $('tab-games').classList.toggle('active', tab === 'games');
  $('tab-media').classList.toggle('active', tab === 'media');
  $('view-games').classList.toggle('hidden', tab !== 'games');
  $('view-media').classList.toggle('hidden', tab !== 'media');
}

async function launchSelectedGame(mode = 'default', loadSlot = null) {
  const game = getActiveGame();
  if (!game) {
    openProjectInspector();
    return;
  }
  window.ps5Audio.playConfirm();

  if (game.showcase && !game.playable) {
    showToast(`"${game.title}" está em Modo Demonstração. Adicione sua pasta de ISOs em Configurações.`);
    return;
  }

  try {
    await api('/api/launch', {
      method: 'POST',
      body: JSON.stringify({
        gamePath: game.path,
        mode: game.isBuiltinDemo ? 'demo' : mode,
        title: game.title,
        serial: game.serial,
        coverUrl: game.coverUrl,
        ...(loadSlot !== null ? { loadSlot } : {}),
      }),
    });
    startEmuViewport(game.title);
    const extra = loadSlot !== null ? ` (Slot ${loadSlot + 1})` : '';
    showToast(`Emulando ${game.title}${extra} — Tab/F9 abre o Centro de Controle PS5`, 4200);
  } catch (err) {
    showToast(err.message, 4600);
    openSettings('gamelist');
  }
}

async function launchBIOS() {
  window.ps5Audio.playConfirm();
  try {
    await api('/api/launch', { method: 'POST', body: JSON.stringify({ mode: 'bios' }) });
    startEmuViewport('BIOS PlayStation 2');
    showToast('Iniciando BIOS do PlayStation 2 no PCS5.Core...');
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
    $('cc-ingame-title').textContent = res.game.title || 'Jogo PS2';
    $('cc-ingame-serial').textContent = res.game.serial || 'PS2';
    const badge = $('cc-pine-badge');
    badge.textContent = res.pineConnected ? 'PINE Conectado' : 'Conectando PINE...';
    badge.style.color = res.pineConnected ? '#86efac' : '#fde047';

    if (res.game.serial && res.game.serial !== 'PS2-DISC') {
      api(`/api/game/savestates?serial=${encodeURIComponent(res.game.serial)}`)
        .then((st) => {
          const occupied = new Set((st.slots || []).map((s) => s.slot));
          document.querySelectorAll('[data-save-slot], [data-load-slot]').forEach((btn) => {
            const slotNum = Number(btn.dataset.saveSlot ?? btn.dataset.loadSlot);
            btn.classList.toggle('slot-occupied', occupied.has(slotNum));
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
    window.ps5Audio.playControlCenter();
    refreshActiveGameCard();
  } else {
    window.ps5Audio.playBack();
  }
}

function openSettings(section = 'interface') {
  state.settingsOpen = true;
  state.controlCenterOpen = false;
  state.libraryOpen = false;
  state.projectOpen = false;
  state.wizardOpen = false;
  $('control-center').classList.remove('open');
  $('modal-library').classList.remove('open');
  $('modal-project').classList.remove('open');
  if ($('modal-wizard')) $('modal-wizard').classList.remove('open');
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
  const anyOpen = state.controlCenterOpen || state.settingsOpen || state.libraryOpen || state.projectOpen || state.wizardOpen || state.galleryOpen || state.switcherOpen || state.gameOptionsOpen || state.hwMonOpen;
  state.controlCenterOpen = false;
  state.settingsOpen = false;
  state.libraryOpen = false;
  state.projectOpen = false;
  state.wizardOpen = false;
  state.galleryOpen = false;
  state.switcherOpen = false;
  state.gameOptionsOpen = false;
  state.hwMonOpen = false;
  $('control-center').classList.remove('open');
  $('modal-settings').classList.remove('open');
  $('modal-library').classList.remove('open');
  $('modal-project').classList.remove('open');
  if ($('modal-wizard')) $('modal-wizard').classList.remove('open');
  if ($('modal-gallery')) $('modal-gallery').classList.remove('open');
  if ($('modal-switcher')) $('modal-switcher').classList.remove('open');
  if ($('modal-game-options')) $('modal-game-options').classList.remove('open');
  if ($('modal-hw-monitor')) $('modal-hw-monitor').classList.remove('open');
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
  const typeFilter = $('lib-filter-type') ? $('lib-filter-type').value : 'ALL';
  const regionFilter = $('lib-filter-region') ? $('lib-filter-region').value : 'ALL';

  const list = state.games.filter((g) => {
    const matchText = !q || g.title.toLowerCase().includes(q) || (g.serial || '').toLowerCase().includes(q);
    const matchType = typeFilter === 'ALL' || (g.format || '').toUpperCase() === typeFilter;
    const matchRegion = regionFilter === 'ALL' || (g.region || '').toUpperCase() === regionFilter;
    return matchText && matchType && matchRegion;
  });

  grid.className = state.libraryListView ? 'library-list-view' : 'library-grid';
  grid.innerHTML = '';

  if (list.length === 0) {
    grid.innerHTML = `<div style="color:var(--ps5-muted); padding:20px;">Nenhum jogo encontrado com os filtros selecionados.</div>`;
    return;
  }

  list.forEach((game) => {
    const el = document.createElement('div');
    if (state.libraryListView) {
      el.className = 'library-list-row';
      el.innerHTML = `
        <div class="library-list-thumb" style="${tileBackgroundStyle(game)}"></div>
        <div>
          <strong style="font-size:14.5px; display:block;">${game.favorite ? '★ ' : ''}${game.title}</strong>
          <small style="color:var(--ps5-muted); font-size:12px;">${game.genre || 'PlayStation 2'}</small>
        </div>
        <span style="font-size:12.5px; color:var(--ps5-cyan);">${game.serial}</span>
        <span style="font-size:12.5px;">${game.region}</span>
        <span style="font-size:12.5px;">${game.format}</span>
        <span style="font-size:12px; color:var(--ps5-muted); text-align:right;">${formatPlayTime(game.playTimeMinutes)}</span>
      `;
    } else {
      el.className = 'lib-card';
      el.innerHTML = `
        <div class="lib-cover" style="${tileBackgroundStyle(game)}">
          ${game.favorite ? '<span class="tile-fav-dot">★</span>' : ''}
        </div>
        <div class="lib-meta">
          <h4>${game.title}</h4>
          <span>${game.serial} • ${game.region} • ${game.format}</span>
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

function dismissBoot() {
  const splash = $('boot-splash');
  if (!splash || splash.classList.contains('hidden')) return;
  window.ps5Audio.playBoot();
  splash.classList.add('hidden');
}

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
$('welcome-trophy-card').addEventListener('click', openLibrary);
$('btn-search').addEventListener('click', openLibrary);
$('avatar-btn').addEventListener('click', () => openSettings('personalize'));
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
$('cc-btn-resume').addEventListener('click', async () => {
  await api('/api/emu/resume', { method: 'POST' }).catch(() => {});
  setControlCenter(false);
});
onEl('cc-btn-pause', 'click', async () => {
  const st = await api('/api/emu/status').catch(() => ({ paused: false }));
  if (st.paused) {
    await api('/api/emu/resume', { method: 'POST' });
    setElText('cc-btn-pause', '⏸ Pausar');
    showToast('Emulação retomada');
  } else {
    await api('/api/emu/pause', { method: 'POST' });
    setElText('cc-btn-pause', '▶ Continuar');
    showToast('Emulação pausada');
  }
});
onEl('cc-btn-reset', 'click', async () => {
  await api('/api/emu/reset', { method: 'POST' });
  setControlCenter(false);
  showToast('Console PS2 reiniciado');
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

if (window.chrome && window.chrome.webview) {
  window.chrome.webview.addEventListener('message', (event) => {
    if (event.data === 'open-ingame-cc') {
      closeAllModals();
      setControlCenter(true);
    } else if (event.data === 'toggle-cc') {
      setControlCenter(!state.controlCenterOpen);
    } else if (event.data === 'game-exited') {
      setControlCenter(false);
      loadAll().catch(() => {});
      showToast('Jogo encerrado — de volta ao Console PS5');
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
    await saveConfigPatch({ upscale: scale });
    window.ps5Audio.playConfirm();
    renderHero();
    showToast(`Resolução interna definida para ${upscaleLabel(scale)}`);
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

onEl('cfg-covers-dir', 'change', (e) => saveConfigPatch({ coversDir: e.target.value }).then(loadAll));
onEl('cfg-renderer', 'change', (e) => saveConfigPatch({ renderer: e.target.value }).then(renderHero));
onEl('cfg-upscale', 'change', (e) => saveConfigPatch({ upscale: Number(e.target.value) }).then(renderHero));
onEl('cfg-widescreen', 'change', (e) => saveConfigPatch({ widescreen: e.target.checked }));
onEl('cfg-anisotropy', 'change', (e) => saveConfigPatch({ anisotropy: Number(e.target.value) }));
onEl('cfg-vsync', 'change', (e) => saveConfigPatch({ vsync: e.target.checked }));
onEl('cfg-nointerlace', 'change', (e) => saveConfigPatch({ noInterlacing: e.target.checked }));
onEl('cfg-showfps', 'change', (e) => saveConfigPatch({ showFps: e.target.checked }));
onEl('cfg-showres', 'change', (e) => saveConfigPatch({ showResolution: e.target.checked }));
onEl('cfg-fullscreen', 'change', (e) => saveConfigPatch({ fullscreen: e.target.checked }));
onEl('cfg-bigpicture', 'change', (e) => saveConfigPatch({ bigPicture: e.target.checked }));
onEl('cfg-username', 'change', (e) => saveConfigPatch({ username: e.target.value || 'AN0N' }));
onEl('cfg-emu-vol', 'input', (e) => saveConfigPatch({ emuVolume: Number(e.target.value) }));
onEl('cfg-fastboot', 'change', (e) => saveConfigPatch({ fastBoot: e.target.checked }));
onEl('cfg-cheats', 'change', (e) => saveConfigPatch({ cheats: e.target.checked }));
onEl('cfg-autosavestate', 'change', (e) => saveConfigPatch({ autoSaveState: e.target.checked }));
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
      ? `<div class="gallery-thumb"><span class="bios-badge">▶ VÍDEO ${item.ext}</span></div>`
      : `<div class="gallery-thumb" style="background-image:url('${item.url}')"></div>`;
    card.innerHTML = `
      ${thumbHtml}
      <div class="gallery-meta">
        <h4>${item.name}</h4>
        <span>${item.ext} • ${when}</span>
      </div>
    `;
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
  setElVal('gopt-profile', ov.profile || '');
  setElVal('gopt-upscale', ov.upscale ? String(ov.upscale) : '');
  setElVal('gopt-renderer', ov.renderer || '');
  setElVal('gopt-widescreen', typeof ov.widescreen === 'boolean' ? String(ov.widescreen) : '');
  $('modal-game-options')?.classList.add('open');
  $('overlay-backdrop')?.classList.add('open');
  window.ps5Audio.playConfirm();
}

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
onEl('lightbox-close', 'click', () => $('gallery-lightbox')?.classList.add('hidden'));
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
  const override = {
    title: ($('gopt-title')?.value || '').trim(),
    profile: $('gopt-profile')?.value || '',
    upscale: $('gopt-upscale')?.value ? Number($('gopt-upscale').value) : '',
    renderer: $('gopt-renderer')?.value || '',
    widescreen: wsVal === 'true' ? true : wsVal === 'false' ? false : null,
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
const emuKeys = new Set();

function buildDualShockMaskFromKeys() {
  let mask = 0;
  if (emuKeys.has('ShiftRight')) mask |= 1 << 0; // Select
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
    const p = pads[0];
    const b = (idx) => Boolean(p.buttons[idx] && p.buttons[idx].pressed);
    if (b(8)) mask |= 1 << 0;
    if (b(9)) mask |= 1 << 3;
    if (b(12) || (p.axes[1] || 0) < -0.5) mask |= 1 << 4;
    if (b(15) || (p.axes[0] || 0) > 0.5) mask |= 1 << 5;
    if (b(13) || (p.axes[1] || 0) > 0.5) mask |= 1 << 6;
    if (b(14) || (p.axes[0] || 0) < -0.5) mask |= 1 << 7;
    if (b(6)) mask |= 1 << 8;
    if (b(7)) mask |= 1 << 9;
    if (b(4)) mask |= 1 << 10;
    if (b(5)) mask |= 1 << 11;
    if (b(3)) mask |= 1 << 12;
    if (b(1)) mask |= 1 << 13;
    if (b(0)) mask |= 1 << 14;
    if (b(2)) mask |= 1 << 15;
  }
  return mask;
}

function sendEmuInput() {
  if (!emuActive || state.controlCenterOpen || state.hwMonOpen || state.settingsOpen) return;
  const mask = buildDualShockMaskFromKeys();
  fetch('/api/emu/input', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ buttons: mask, lx: 128, ly: 128, rx: 128, ry: 128 }),
  }).catch(() => {});
}

async function pollEmuFrame() {
  if (!emuActive) return;
  try {
    const resp = await fetch('/api/emu/frame');
    if (resp.ok) {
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
  if (emuActive) {
    emuTimer = setTimeout(() => requestAnimationFrame(pollEmuFrame), 16);
  }
}

async function pollEmuTelemetry() {
  if (!emuActive) return;
  try {
    const t = await api('/api/emu/status');
    setElText('osd-title', t.serial || 'PCS5');
    setElText('osd-fps', `${t.fps ?? 0} FPS`);
    setElText('osd-mips', `${Number(t.mips ?? 0).toFixed(2)} MIPS`);
    setElText('osd-res', `${t.width || 640}x${t.height || 448} (${t.upscale || 1}x)`);
    setElText('osd-pc', `PC ${(t.pc >>> 0).toString(16).toUpperCase().padStart(8, '0')}`);
    setElText('osd-draws', `Draws: ${t.drawCalls ?? 0}`);

    if (state.hwMonOpen) {
      renderHwMonitorData(t);
    }
  } catch {}
}

function startEmuViewport(title) {
  emuActive = true;
  window.ps5Audio.stopAmbient();
  closeAllModals(true);
  $('emu-viewport')?.classList.remove('hidden');
  setElText('osd-title', title || 'PCS5');
  clearTimeout(emuTimer);
  clearInterval(emuStatsTimer);
  pollEmuFrame();
  emuStatsTimer = setInterval(() => {
    pollEmuTelemetry();
    sendEmuInput();
  }, 100);
}

function stopEmuViewport() {
  emuActive = false;
  clearTimeout(emuTimer);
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
  if (m) {
    m.innerHTML = `
      <div class="compat-row"><span>Status</span><span class="bios-badge">${t.paused ? 'Pausado' : (t.running ? 'Executando' : 'Parado')}</span></div>
      <div class="compat-row"><span>EE PC</span><strong>0x${(t.pc >>> 0).toString(16).toUpperCase().padStart(8, '0')}</strong></div>
      <div class="compat-row"><span>Instruções Totais</span><span>${(t.totalInstructions || 0).toLocaleString('pt-BR')}</span></div>
      <div class="compat-row"><span>Desempenho</span><span>${t.fps} FPS • ${Number(t.mips || 0).toFixed(2)} MIPS</span></div>
      <div class="compat-row"><span>DMAC Qwords / GIF Packets</span><span>${t.dmaQwords} / ${t.gifPackets}</span></div>
      <div class="compat-row"><span>GS Draw Calls / Syscalls</span><span>${t.drawCalls} / ${t.syscallCount}</span></div>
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

async function openHwMonitor() {
  closeAllModals(true);
  state.hwMonOpen = true;
  $('modal-hw-monitor')?.classList.add('open');
  $('overlay-backdrop')?.classList.add('open');
  const t = await api('/api/emu/status').catch(() => null);
  if (t) renderHwMonitorData(t);
}

window.addEventListener('keyup', (e) => {
  if (emuKeys.delete(e.code)) sendEmuInput();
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
  showToast('Abrindo seletor de imagem do Windows...');
  const res = await api('/api/browse', { method: 'POST', body: JSON.stringify({ mode: 'image' }) });
  if (res.path) {
    await saveCustomizationPatch({ customWallpaper: res.path, bgMode: 'custom' });
    renderHero();
    showToast('Papel de parede personalizado aplicado!');
  }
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
  if (state.settingsOpen || state.libraryOpen || state.projectOpen || state.controlCenterOpen || state.activeTab !== 'games' || state.selectedSlot === 0) return;
  if (e.deltaY > 25) setHubScrolled(true);
  else if (e.deltaY < -25) setHubScrolled(false);
});

// Keyboard Navigation
window.addEventListener('keydown', (e) => {
  if (!$('boot-splash').classList.contains('hidden')) {
    dismissBoot();
    return;
  }
  if (document.activeElement && ['INPUT', 'SELECT', 'TEXTAREA'].includes(document.activeElement.tagName)) {
    if (e.key === 'Escape') closeAllModals();
    return;
  }

  const anyModal = state.settingsOpen || state.libraryOpen || state.projectOpen || state.wizardOpen || state.galleryOpen || state.switcherOpen || state.gameOptionsOpen || state.hwMonOpen;

  if (emuActive && !anyModal && !state.controlCenterOpen) {
    if (e.key === 'Tab') {
      e.preventDefault();
      setControlCenter(true);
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
    launchSelectedGame('default');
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
    $('cc-gamepad-detail').textContent = `${count} ativo(s): ${primary.id.slice(0, 38)}`;
    $('wh-pad-port').textContent = String(primary.index + 1);
    $('wh-pad-name').textContent = `Controle sem fio ${famLabel}`;
    $('wh-pad-sub').textContent = primary.id.slice(0, 42);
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

function pollGamepad() {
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
    } else if (emuActive && !state.controlCenterOpen && !state.settingsOpen && !state.hwMonOpen) {
      if (justPressed(16) || justPressed(8)) {
        setControlCenter(true);
      } else {
        sendEmuInput();
      }
    } else {
      const { right, left, down, up } = readDirectInputDirections(pad);
      const anyModal = state.settingsOpen || state.libraryOpen || state.projectOpen || state.wizardOpen || state.galleryOpen || state.switcherOpen || state.gameOptionsOpen || state.hwMonOpen;

      if ((right || left) && now - state.lastPadMove > 175) {
        if (!anyModal && state.activeTab === 'games') {
          selectSlot(state.selectedSlot + (right ? 1 : -1));
          state.lastPadMove = now;
        }
      }
      if (down && !anyModal && state.activeTab === 'games' && state.selectedSlot >= 1) setHubScrolled(true);
      if (up && !anyModal && state.activeTab === 'games') setHubScrolled(false);

      if (justPressed(confirmIdx) && !anyModal && !state.controlCenterOpen && state.activeTab === 'games') {
        launchSelectedGame('default');
      }
      if (justPressed(cancelIdx)) {
        if (state.hubScrolled && !anyModal && !state.controlCenterOpen) setHubScrolled(false);
        else closeAllModals();
      }
      if (justPressed(2)) toggleFavorite();
      if (justPressed(3)) openLibrary();
      if (justPressed(4)) switchTab('games');
      if (justPressed(5)) switchTab('media');
      if (justPressed(8) || justPressed(16)) setControlCenter(!state.controlCenterOpen);
      if (justPressed(9)) openSettings('controllers');
    }

    state.prevButtonsByPad[pad.index] = pad.buttons.map((b) => Boolean(b && b.pressed));
  }

  requestAnimationFrame(pollGamepad);
}
requestAnimationFrame(pollGamepad);

loadAll().catch((err) => showToast(`Falha ao carregar: ${err.message}`, 5000));
