// language: JavaScript, file: docs/site.js, target: Official PCS5 Website Interactive Script
(() => {
  // 1. Live Clock in Console Showcase
  const clk = document.getElementById('mock-clock');
  const tickClock = () => {
    if (!clk) return;
    const d = new Date();
    clk.textContent = `${String(d.getHours()).padStart(2, '0')}:${String(d.getMinutes()).padStart(2, '0')}`;
  };
  tickClock();
  setInterval(tickClock, 15000);

  // 2. Interactive Graphics Presets Showcase (Multi-Language aware!)
  const PRESETS_I18N = {
    'pt-BR': {
      '1x': { res: '640 × 448 (1x Nativo PS2)', filters: 'Bilinear PS2 Clássico • Sem filtros extras', wide: '4:3 Original de Tubo • GameDB Automático', gpu: 'Qualquer GPU integrada (Intel UHD / Vega)' },
      '2x': { res: '1280 × 896 (2x HD 720p)', filters: '8x Anisotrópico + FXAA + AMD CAS 35%', wide: '16:9 Widescreen + No-Interlacing + GameDB', gpu: 'GT 1030 / GTX 750 Ti / Vega 8 (60 FPS)' },
      '3x': { res: '1920 × 1344 (3x Full HD 1080p)', filters: '16x AF + FXAA + AMD CAS 50% + Anti-Blur', wide: '16:9 Widescreen + No-Interlacing + GameDB', gpu: 'GTX 1050 Ti / GTX 1650 / RX 570 ou superior (60 FPS)' },
      '4x': { res: '2560 × 1792 (4x Ultra QHD 1440p)', filters: '16x AF + FXAA + AMD CAS 55% + Blending Alto', wide: '16:9 Widescreen + No-Interlacing + Texturas HD', gpu: 'GTX 1660 / RTX 2060 / RX 5600 XT ou superior' },
      '6x': { res: '3840 × 2688 (6x 4K UHD)', filters: '16x AF + FXAA + AMD CAS 60% + Blending Alto', wide: '16:9 Widescreen + No-Interlacing + Texturas HD', gpu: 'RTX 3060 / RX 6600 XT ou superior (4K 60 FPS)' },
    },
    'en-US': {
      '1x': { res: '640 × 448 (1x Native PS2)', filters: 'Classic PS2 Bilinear • No extra filters', wide: '4:3 Original CRT • Automatic GameDB', gpu: 'Any integrated GPU (Intel UHD / Vega)' },
      '2x': { res: '1280 × 896 (2x HD 720p)', filters: '8x Anisotropic + FXAA + AMD CAS 35%', wide: '16:9 Widescreen + No-Interlacing + GameDB', gpu: 'GT 1030 / GTX 750 Ti / Vega 8 (60 FPS)' },
      '3x': { res: '1920 × 1344 (3x Full HD 1080p)', filters: '16x AF + FXAA + AMD CAS 50% + Anti-Blur', wide: '16:9 Widescreen + No-Interlacing + GameDB', gpu: 'GTX 1050 Ti / GTX 1650 / RX 570 or better (60 FPS)' },
      '4x': { res: '2560 × 1792 (4x Ultra QHD 1440p)', filters: '16x AF + FXAA + AMD CAS 55% + High Blending', wide: '16:9 Widescreen + No-Interlacing + HD Textures', gpu: 'GTX 1660 / RTX 2060 / RX 5600 XT or better' },
      '6x': { res: '3840 × 2688 (6x 4K UHD)', filters: '16x AF + FXAA + AMD CAS 60% + High Blending', wide: '16:9 Widescreen + No-Interlacing + HD Textures', gpu: 'RTX 3060 / RX 6600 XT or better (4K 60 FPS)' },
    },
    'es-ES': {
      '1x': { res: '640 × 448 (1x Nativo PS2)', filters: 'Bilineal PS2 Clásico • Sin filtros extra', wide: '4:3 Original CRT • GameDB Automático', gpu: 'Cualquier GPU integrada (Intel UHD / Vega)' },
      '2x': { res: '1280 × 896 (2x HD 720p)', filters: '8x Anisotrópico + FXAA + AMD CAS 35%', wide: '16:9 Widescreen + Sin Entrelazado + GameDB', gpu: 'GT 1030 / GTX 750 Ti / Vega 8 (60 FPS)' },
      '3x': { res: '1920 × 1344 (3x Full HD 1080p)', filters: '16x AF + FXAA + AMD CAS 50% + Anti-Blur', wide: '16:9 Widescreen + Sin Entrelazado + GameDB', gpu: 'GTX 1050 Ti / GTX 1650 / RX 570 o superior (60 FPS)' },
      '4x': { res: '2560 × 1792 (4x Ultra QHD 1440p)', filters: '16x AF + FXAA + AMD CAS 55% + Blending Alto', wide: '16:9 Widescreen + Sin Entrelazado + Texturas HD', gpu: 'GTX 1660 / RTX 2060 / RX 5600 XT o superior' },
      '6x': { res: '3840 × 2688 (6x 4K UHD)', filters: '16x AF + FXAA + AMD CAS 60% + Blending Alto', wide: '16:9 Widescreen + Sin Entrelazado + Texturas HD', gpu: 'RTX 3060 / RX 6600 XT o superior (4K 60 FPS)' },
    },
    'fr-FR': {
      '1x': { res: '640 × 448 (1x Natif PS2)', filters: 'Bilinéaire PS2 Classique • Sans filtres', wide: '4:3 Original • GameDB Automatique', gpu: 'Tout GPU intégré (Intel UHD / Vega)' },
      '2x': { res: '1280 × 896 (2x HD 720p)', filters: '8x Anisotrope + FXAA + AMD CAS 35%', wide: '16:9 + Désentrelacement + GameDB', gpu: 'GT 1030 / GTX 750 Ti / Vega 8 (60 FPS)' },
      '3x': { res: '1920 × 1344 (3x Full HD 1080p)', filters: '16x AF + FXAA + AMD CAS 50% + Anti-Flou', wide: '16:9 + Désentrelacement + GameDB', gpu: 'GTX 1050 Ti / GTX 1650 / RX 570 ou supérieur (60 FPS)' },
      '4x': { res: '2560 × 1792 (4x Ultra QHD 1440p)', filters: '16x AF + FXAA + AMD CAS 55% + Blending Haut', wide: '16:9 + Désentrelacement + Textures HD', gpu: 'GTX 1660 / RTX 2060 / RX 5600 XT ou supérieur' },
      '6x': { res: '3840 × 2688 (6x 4K UHD)', filters: '16x AF + FXAA + AMD CAS 60% + Blending Haut', wide: '16:9 + Désentrelacement + Textures HD', gpu: 'RTX 3060 / RX 6600 XT ou supérieur (4K 60 FPS)' },
    },
    'de-DE': {
      '1x': { res: '640 × 448 (1x Nativ PS2)', filters: 'Klassisches PS2 Bilinear • Keine Filter', wide: '4:3 Original CRT • Automatisches GameDB', gpu: 'Jede integrierte GPU (Intel UHD / Vega)' },
      '2x': { res: '1280 × 896 (2x HD 720p)', filters: '8x Anisotrop + FXAA + AMD CAS 35%', wide: '16:9 Widescreen + Kein Interlacing + GameDB', gpu: 'GT 1030 / GTX 750 Ti / Vega 8 (60 FPS)' },
      '3x': { res: '1920 × 1344 (3x Full HD 1080p)', filters: '16x AF + FXAA + AMD CAS 50% + Anti-Blur', wide: '16:9 Widescreen + Kein Interlacing + GameDB', gpu: 'GTX 1050 Ti / GTX 1650 / RX 570 oder besser (60 FPS)' },
      '4x': { res: '2560 × 1792 (4x Ultra QHD 1440p)', filters: '16x AF + FXAA + AMD CAS 55% + Hohes Blending', wide: '16:9 Widescreen + Kein Interlacing + HD-Texturen', gpu: 'GTX 1660 / RTX 2060 / RX 5600 XT oder besser' },
      '6x': { res: '3840 × 2688 (6x 4K UHD)', filters: '16x AF + FXAA + AMD CAS 60% + Hohes Blending', wide: '16:9 Widescreen + Kein Interlacing + HD-Texturen', gpu: 'RTX 3060 / RX 6600 XT oder besser (4K 60 FPS)' },
    },
    'it-IT': {
      '1x': { res: '640 × 448 (1x Nativo PS2)', filters: 'Bilineare PS2 Classico • Nessun filtro', wide: '4:3 Originale CRT • GameDB Automatico', gpu: 'Qualsiasi GPU integrata (Intel UHD / Vega)' },
      '2x': { res: '1280 × 896 (2x HD 720p)', filters: '8x Anisotropico + FXAA + AMD CAS 35%', wide: '16:9 Widescreen + No-Interlacing + GameDB', gpu: 'GT 1030 / GTX 750 Ti / Vega 8 (60 FPS)' },
      '3x': { res: '1920 × 1344 (3x Full HD 1080p)', filters: '16x AF + FXAA + AMD CAS 50% + Anti-Blur', wide: '16:9 Widescreen + No-Interlacing + GameDB', gpu: 'GTX 1050 Ti / GTX 1650 / RX 570 o superiore (60 FPS)' },
      '4x': { res: '2560 × 1792 (4x Ultra QHD 1440p)', filters: '16x AF + FXAA + AMD CAS 55% + Blending Alto', wide: '16:9 Widescreen + No-Interlacing + Texture HD', gpu: 'GTX 1660 / RTX 2060 / RX 5600 XT o superiore' },
      '6x': { res: '3840 × 2688 (6x 4K UHD)', filters: '16x AF + FXAA + AMD CAS 60% + Blending Alto', wide: '16:9 Widescreen + No-Interlacing + Texture HD', gpu: 'RTX 3060 / RX 6600 XT o superiore (4K 60 FPS)' },
    },
    'ja-JP': {
      '1x': { res: '640 × 448 (1x PS2ネイティブ)', filters: 'クラシックPS2バイリニア • 追加フィルターなし', wide: '4:3 オリジナル • GameDB自動補正', gpu: '内蔵GPU (Intel UHD / Vega) で動作' },
      '2x': { res: '1280 × 896 (2x HD 720p)', filters: '8x 異方性 + FXAA + AMD CAS 35%', wide: '16:9 ワイド + インターレース解除 + GameDB', gpu: 'GT 1030 / GTX 750 Ti / Vega 8 (60 FPS)' },
      '3x': { res: '1920 × 1344 (3x Full HD 1080p)', filters: '16x AF + FXAA + AMD CAS 50% + アンチブラー', wide: '16:9 ワイド + インターレース解除 + GameDB', gpu: 'GTX 1050 Ti / GTX 1650 / RX 570 以上 (60 FPS)' },
      '4x': { res: '2560 × 1792 (4x Ultra QHD 1440p)', filters: '16x AF + FXAA + AMD CAS 55% + 高精度ブレンディング', wide: '16:9 ワイド + インターレース解除 + HDテクスチャ', gpu: 'GTX 1660 / RTX 2060 / RX 5600 XT 以上' },
      '6x': { res: '3840 × 2688 (6x 4K UHD)', filters: '16x AF + FXAA + AMD CAS 60% + 高精度ブレンディング', wide: '16:9 ワイド + インターレース解除 + HDテクスチャ', gpu: 'RTX 3060 / RX 6600 XT 以上 (4K 60 FPS)' },
    },
  };

  let activeGfxPreset = '3x';
  function renderGfxPreset(presetKey) {
    activeGfxPreset = presetKey || activeGfxPreset;
    const lang = document.documentElement.lang || 'pt-BR';
    const table = PRESETS_I18N[lang] || PRESETS_I18N['pt-BR'];
    const p = table[activeGfxPreset] || table['3x'];
    if (!p) return;
    const r = document.getElementById('gs-res');
    const f = document.getElementById('gs-filters');
    const w = document.getElementById('gs-wide');
    const g = document.getElementById('gs-gpu');
    if (r) r.textContent = p.res;
    if (f) f.textContent = p.filters;
    if (w) w.textContent = p.wide;
    if (g) g.textContent = p.gpu;
  }
  window.__pcs5RefreshGfxPreset = () => renderGfxPreset(activeGfxPreset);

  document.querySelectorAll('.gfx-pill:not(.tut-pill)').forEach((btn) => {
    btn.addEventListener('click', () => {
      document.querySelectorAll('.gfx-pill:not(.tut-pill)').forEach((b) => b.classList.toggle('active', b === btn));
      renderGfxPreset(btn.dataset.preset);
    });
  });

  // 2b. Interactive Step-by-Step Tutorial Tabs
  document.querySelectorAll('.tut-pill').forEach((btn) => {
    btn.addEventListener('click', () => {
      const target = btn.dataset.tut;
      document.querySelectorAll('.tut-pill').forEach((b) => b.classList.toggle('active', b === btn));
      document.querySelectorAll('.tut-pane').forEach((pane) => {
        pane.style.display = pane.dataset.pane === target ? '' : 'none';
      });
    });
  });

  // 3. Auto-fetch Latest Release from GitHub API (updates version, size, and direct download URL automatically when public)
  fetch('https://api.github.com/repos/Silxyst/PCS5/releases/latest')
    .then((r) => (r.ok ? r.json() : null))
    .then((rel) => {
      if (!rel || !rel.tag_name) return;
      const ver = rel.tag_name;
      const navVer = document.getElementById('nav-ver');
      const dlVer = document.getElementById('dl-version');
      if (navVer) navVer.textContent = ver;
      if (dlVer) dlVer.textContent = ver;

      const exeAsset = Array.isArray(rel.assets)
        ? rel.assets.find((a) => a.name && a.name.toLowerCase().endsWith('.exe'))
        : null;
      if (exeAsset && exeAsset.browser_download_url) {
        const mb = (exeAsset.size / (1024 * 1024)).toFixed(1).replace('.', ',');
        const dlSize = document.getElementById('dl-size');
        const heroMeta = document.getElementById('hero-dl-meta');
        const heroBtn = document.getElementById('hero-download-btn');
        const mainBtn = document.getElementById('main-download-btn');
        if (dlSize) dlSize.textContent = `${mb} MB`;
        if (heroMeta) heroMeta.textContent = `${exeAsset.name} • ${ver} • ${mb} MB • Win 10/11 64-bit`;
        if (heroBtn) heroBtn.href = exeAsset.browser_download_url;
        if (mainBtn) mainBtn.href = exeAsset.browser_download_url;
      }
    })
    .catch(() => {});

  // 4. PS5-Inspired Subtle Floating Sapphire & Gold Dust Canvas
  const canvas = document.getElementById('bg-canvas');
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

  const motes = Array.from({ length: 70 }, (_, i) => ({
    x: Math.random() * w,
    y: Math.random() * h,
    vx: (Math.random() - 0.5) * 0.25,
    vy: -0.15 - Math.random() * 0.35,
    r: 0.9 + Math.random() * 2.1,
    alpha: 0.14 + Math.random() * 0.45,
    phase: Math.random() * Math.PI * 2,
    rgb: i % 3 === 0 ? '245, 196, 81' : '88, 196, 255',
  }));

  const t0 = performance.now();
  const loop = (now) => {
    if (document.hidden) {
      setTimeout(() => requestAnimationFrame(loop), 250);
      return;
    }
    const t = (now - t0) * 0.001;
    ctx.clearRect(0, 0, w, h);
    for (const m of motes) {
      m.x += m.vx + Math.sin(t * 0.6 + m.phase) * 0.16;
      m.y += m.vy;
      if (m.y < -12) { m.y = h + 12; m.x = Math.random() * w; }
      if (m.x < -12) m.x = w + 12;
      if (m.x > w + 12) m.x = -12;
      const a = m.alpha * (0.55 + 0.45 * Math.sin(t * 1.8 + m.phase));
      ctx.beginPath();
      ctx.arc(m.x, m.y, m.r, 0, Math.PI * 2);
      ctx.fillStyle = `rgba(${m.rgb}, ${a.toFixed(3)})`;
      ctx.fill();
    }
    requestAnimationFrame(loop);
  };
  requestAnimationFrame(loop);
})();


// 5. Interactive Fullscreen Gallery Lightbox
(() => {
  const lb = document.getElementById('site-lightbox');
  const lbImg = document.getElementById('lb-img');
  const lbCap = document.getElementById('lb-cap');
  const lbClose = document.getElementById('lb-close');
  if (!lb || !lbImg) return;

  const closeLb = () => lb.classList.add('hidden');
  document.querySelectorAll('[data-lightbox]').forEach((el) => {
    el.addEventListener('click', () => {
      lbImg.src = el.getAttribute('data-lightbox') || '';
      if (lbCap) lbCap.textContent = el.getAttribute('data-caption') || '';
      lb.classList.remove('hidden');
    });
  });
  lbClose?.addEventListener('click', closeLb);
  lb.addEventListener('click', (e) => { if (e.target === lb) closeLb(); });
  window.addEventListener('keydown', (e) => { if (e.key === 'Escape') closeLb(); });
})();
