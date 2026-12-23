// language: JavaScript, file: web-ps5-ui/public/pcs5-settings.js, target: PCS5 Native Settings, Memcards, Pad Mapper & Setup Wizard
(() => {
  const os = window.ps5OS;
  if (!os) return;

  const { state, api, loadAll, saveConfigPatch, saveCustomizationPatch, showToast, renderHero, closeAllModals, launchBIOS, openProjectInspector } = os;
  const $ = (id) => document.getElementById(id);

  let memcardData = null;
  let wizardStep = 0;

  const SECTION_DESCS = {
    personalize: 'Personalize temas, cores, papel de parede, vidro fosco e efeitos visuais do Console PS5.',
    interface: 'Comportamento geral, tela cheia, idioma e preferências do PCS5.',
    gamelist: 'Diretórios escaneados (.ISO / .ELF) e pastas ignoradas pelo PCS5.Core.',
    bios: 'Gerencie a pasta de BIOS PS2 em data\\bios\\ e selecione a BIOS ativa.',
    emulation: 'Limitador de quadros, multiplicador de velocidade e comportamento do R5900.',
    graphics: 'Escala interna (1x–4x), proporção 16:9 / 4:3, filtro linear e VSync do GS Rasterizer.',
    osd: 'Contadores de FPS, MIPS, resolução e telemetria na tela durante o jogo.',
    audio: 'Controles de volume e saída de áudio do console.',
    memcards: 'Slots 1 e 2 de Cartões de Memória (.ps2) gerenciados nativamente em data\\memcards\\.',
    network: 'Configurações de adaptador de rede virtual do PCS5.',
    folders: 'Diretórios internos do PCS5 (BIOS, Capas, Capturas, Save States, Memory Cards).',
    achievements: 'Troféus locais e metas do console.',
    controllers: 'Multi-controle (DualSense / Xbox / Switch / USB) e mapeamento DualShock 2.',
  };

  function renderGameListTables() {
    const c = state.config || {};
    const dirsBody = $('gamelist-dirs-body');
    if (dirsBody) {
      const dirs = c.isoDirs || [];
      dirsBody.innerHTML = dirs.length
        ? dirs.map((d, i) => `
            <tr>
              <td>${d}</td>
              <td><span class="bios-badge">Recursivo</span></td>
              <td><button class="btn-pill" style="height:28px; padding:0 10px; font-size:11.5px;" data-rm-isodir="${i}">Remover</button></td>
            </tr>`).join('')
        : `<tr><td colspan="3" style="color:var(--ps5-muted);">Nenhuma pasta adicionada. Clique em "+ Adicionar Pasta" para buscar arquivos .ISO ou .ELF.</td></tr>`;

      dirsBody.querySelectorAll('[data-rm-isodir]').forEach((btn) => {
        btn.addEventListener('click', async () => {
          const idx = Number(btn.dataset.rmIsoDir || btn.dataset.rmIsodir);
          const next = [...(state.config.isoDirs || [])];
          next.splice(idx, 1);
          await saveConfigPatch({ isoDirs: next });
          await loadAll();
          renderGameListTables();
        });
      });
    }

    const exBody = $('gamelist-excluded-body');
    if (exBody) {
      const ex = c.excludedPaths || [];
      exBody.innerHTML = ex.length
        ? ex.map((p, i) => `
            <tr>
              <td>${p}</td>
              <td><button class="btn-pill" style="height:28px; padding:0 10px; font-size:11.5px;" data-rm-ex="${i}">Remover</button></td>
            </tr>`).join('')
        : `<tr><td colspan="2" style="color:var(--ps5-muted);">Nenhum caminho excluído.</td></tr>`;

      exBody.querySelectorAll('[data-rm-ex]').forEach((btn) => {
        btn.addEventListener('click', async () => {
          const idx = Number(btn.dataset.rmEx);
          const next = [...(state.config.excludedPaths || [])];
          next.splice(idx, 1);
          await saveConfigPatch({ excludedPaths: next });
          await loadAll();
          renderGameListTables();
        });
      });
    }
  }

  function getBiosFlagSvg(regionCode = 'GLOBAL') {
    const code = String(regionCode || 'GLOBAL').toUpperCase();
    const wrap = (inner) => `<svg width="26" height="18" viewBox="0 0 26 18" style="border-radius:3px; box-shadow:0 1px 4px rgba(0,0,0,0.45); border:1px solid rgba(255,255,255,0.22); flex-shrink:0; vertical-align:middle;">${inner}</svg>`;
    if (code === 'US') {
      return wrap(`
        <rect width="26" height="18" fill="#b22234"/>
        <rect y="2.6" width="26" height="2" fill="#fff"/><rect y="6.6" width="26" height="2" fill="#fff"/>
        <rect y="10.6" width="26" height="2" fill="#fff"/><rect y="14.6" width="26" height="2" fill="#fff"/>
        <rect width="11.5" height="9.8" fill="#3c3b6e"/>
        <circle cx="2.5" cy="2.5" r="0.8" fill="#fff"/><circle cx="5.7" cy="2.5" r="0.8" fill="#fff"/><circle cx="9" cy="2.5" r="0.8" fill="#fff"/>
        <circle cx="4.1" cy="5" r="0.8" fill="#fff"/><circle cx="7.4" cy="5" r="0.8" fill="#fff"/>
        <circle cx="2.5" cy="7.5" r="0.8" fill="#fff"/><circle cx="5.7" cy="7.5" r="0.8" fill="#fff"/><circle cx="9" cy="7.5" r="0.8" fill="#fff"/>
      `);
    }
    if (code === 'EU') {
      return wrap(`
        <rect width="26" height="18" fill="#003399"/>
        <circle cx="13" cy="3.8" r="0.9" fill="#ffcc00"/><circle cx="13" cy="14.2" r="0.9" fill="#ffcc00"/>
        <circle cx="7.8" cy="9" r="0.9" fill="#ffcc00"/><circle cx="18.2" cy="9" r="0.9" fill="#ffcc00"/>
        <circle cx="9.3" cy="5.3" r="0.9" fill="#ffcc00"/><circle cx="16.7" cy="5.3" r="0.9" fill="#ffcc00"/>
        <circle cx="9.3" cy="12.7" r="0.9" fill="#ffcc00"/><circle cx="16.7" cy="12.7" r="0.9" fill="#ffcc00"/>
      `);
    }
    if (code === 'JP') {
      return wrap(`<rect width="26" height="18" fill="#ffffff"/><circle cx="13" cy="9" r="4.6" fill="#bc002d"/>`);
    }
    if (code === 'CN') {
      return wrap(`
        <rect width="26" height="18" fill="#de2910"/>
        <circle cx="5.5" cy="5.5" r="2.2" fill="#ffde00"/>
        <circle cx="10" cy="3" r="0.7" fill="#ffde00"/><circle cx="11.2" cy="5" r="0.7" fill="#ffde00"/>
        <circle cx="11.2" cy="7.2" r="0.7" fill="#ffde00"/><circle cx="10" cy="9" r="0.7" fill="#ffde00"/>
      `);
    }
    if (code === 'HK') {
      return wrap(`<rect width="26" height="18" fill="#de2910"/><circle cx="13" cy="9" r="3.6" fill="#ffffff"/><circle cx="13" cy="9" r="1.4" fill="#de2910"/>`);
    }
    return wrap(`<rect width="26" height="18" fill="#0f2547"/><circle cx="13" cy="9" r="5.5" fill="none" stroke="#58c4ff" stroke-width="1.3"/><line x1="7.5" y1="9" x2="18.5" y2="9" stroke="#58c4ff" stroke-width="1"/>`);
  }

  function renderBiosTables() {
    const bios = state.projectStatus?.bios || { dir: 'data\\bios', files: [] };
    if ($('cfg-bios-label')) $('cfg-bios-label').textContent = bios.dir || 'data\\bios';
    if ($('wiz-bios-dir')) $('wiz-bios-dir').textContent = bios.dir || 'data\\bios';
    const activeFile = state.config?.biosFile || '';

    const fill = (tbody) => {
      if (!tbody) return;
      if (!bios.files || bios.files.length === 0) {
        tbody.innerHTML = `<tr><td colspan="4" style="color:var(--ps5-muted);">Nenhuma BIOS (.bin/.rom) encontrada em ${bios.dir}. Clique em "+ Importar BIOS (.bin)" ou use o Kernel HLE integrado.</td></tr>`;
        return;
      }
      tbody.innerHTML = bios.files.map((f) => {
        const selected = activeFile ? f.name === activeFile : bios.files[0].name === f.name;
        const flag = getBiosFlagSvg(f.regionCode);
        const datePart = f.date ? ` • ${f.date}` : '';
        return `
          <tr class="clickable-row ${selected ? 'selected-row' : ''}" data-bios-name="${f.name}">
            <td><div style="display:flex; align-items:center; gap:10px;">${flag}<strong>${f.name}</strong></div></td>
            <td><div style="display:flex; align-items:center; gap:8px;"><span>${f.region} • ${f.version}${datePart}</span></div></td>
            <td>${f.sizeMB} MB</td>
            <td><span class="bios-badge">${selected ? 'Ativa' : (f.validSize ? 'Válida' : 'Verificar')}</span></td>
          </tr>`;
      }).join('');

      tbody.querySelectorAll('[data-bios-name]').forEach((row) => {
        row.addEventListener('click', async () => {
          const name = row.dataset.biosName;
          await saveConfigPatch({ biosFile: name });
          await saveIniKey('Filenames.BIOS', name, true);
          await loadAll();
          renderBiosTables();
          showToast(`BIOS ativa: ${name}`);
        });
      });
    };

    fill($('settings-bios-table'));
    fill($('wiz-bios-table'));
  }

  async function loadMemcards() {
    try {
      memcardData = await api('/api/memcards');
      renderMemcards();
    } catch {}
  }

  function renderMemcards() {
    if (!memcardData) return;
    if ($('mc-dir-label')) $('mc-dir-label').textContent = memcardData.dir || 'data\\memcards';
    if ($('mc-slot1-enable')) $('mc-slot1-enable').checked = memcardData.slot1Enable !== false;
    if ($('mc-slot2-enable')) $('mc-slot2-enable').checked = memcardData.slot2Enable !== false;

    const opts = memcardData.cards.map((c) => `<option value="${c.name}">${c.name} (${c.sizeMB} MB)</option>`).join('');
    if ($('mc-slot1-select')) {
      $('mc-slot1-select').innerHTML = opts || '<option value="Mcd001.ps2">Mcd001.ps2</option>';
      $('mc-slot1-select').value = memcardData.slot1Filename;
    }
    if ($('mc-slot2-select')) {
      $('mc-slot2-select').innerHTML = opts || '<option value="Mcd002.ps2">Mcd002.ps2</option>';
      $('mc-slot2-select').value = memcardData.slot2Filename;
    }

    const tbody = $('mc-table-body');
    if (!tbody) return;
    if (!memcardData.cards.length) {
      tbody.innerHTML = `<tr><td colspan="4" style="color:var(--ps5-muted);">Nenhum Memory Card (.ps2) criado ainda. Clique em "+ Criar 8MB PS2".</td></tr>`;
      return;
    }
    tbody.innerHTML = memcardData.cards.map((c) => {
      const slotTags = [];
      if (memcardData.slot1Filename === c.name && memcardData.slot1Enable) slotTags.push('Slot 1');
      if (memcardData.slot2Filename === c.name && memcardData.slot2Enable) slotTags.push('Slot 2');
      return `
        <tr>
          <td><strong>${c.name}</strong></td>
          <td>${c.type}</td>
          <td>${slotTags.length ? `<span class="bios-badge">${slotTags.join(' • ')}</span>` : '<span style="color:var(--ps5-muted);">Inativo</span>'}</td>
          <td>
            <div style="display:flex; gap:6px;">
              <button class="btn-pill" style="height:28px; padding:0 10px; font-size:11px;" data-mc-s1="${c.name}">→ S1</button>
              <button class="btn-pill" style="height:28px; padding:0 10px; font-size:11px;" data-mc-s2="${c.name}">→ S2</button>
              <button class="btn-pill" style="height:28px; padding:0 10px; font-size:11px; color:#fca5a5;" data-mc-del="${c.name}">Excluir</button>
            </div>
          </td>
        </tr>`;
    }).join('');

    tbody.querySelectorAll('[data-mc-s1]').forEach((b) => b.addEventListener('click', async () => {
      await saveConfigPatch({ memcardSlot1: b.dataset.mcS1 });
      await loadMemcards();
      showToast(`Slot 1 -> ${b.dataset.mcS1}`);
    }));
    tbody.querySelectorAll('[data-mc-s2]').forEach((b) => b.addEventListener('click', async () => {
      await saveConfigPatch({ memcardSlot2: b.dataset.mcS2 });
      await loadMemcards();
      showToast(`Slot 2 -> ${b.dataset.mcS2}`);
    }));
    tbody.querySelectorAll('[data-mc-del]').forEach((b) => b.addEventListener('click', async () => {
      memcardData = await api('/api/memcards/delete', { method: 'POST', body: JSON.stringify({ name: b.dataset.mcDel }) });
      renderMemcards();
      showToast(`Removido: ${b.dataset.mcDel}`);
    }));
  }

  function renderFoldersPanel() {
    const list = $('folders-rows-list');
    if (!list) return;
    const c = state.config || {};
    const rows = [
      { key: 'Bios', label: 'BIOS PlayStation 2', val: c.biosDir || 'data\\bios' },
      { key: 'Covers', label: 'Capas dos Jogos', val: c.coversDir || 'data\\covers' },
      { key: 'Savestates', label: 'Save States (.pcs5s)', val: c.savestatesDir || 'data\\sstates' },
      { key: 'MemoryCards', label: 'Memory Cards (.ps2)', val: c.memcardsDir || 'data\\memcards' },
      { key: 'Snapshots', label: 'Capturas de Tela (F8)', val: c.snapshotsDir || 'data\\snaps' },
      { key: 'Videos', label: 'Vídeos', val: c.videosDir || 'data\\videos' },
    ];
    list.innerHTML = rows.map((r) => `
      <div class="setting-row">
        <div style="min-width:0; flex:1;">
          <label>${r.label}</label>
          <small style="word-break:break-all;">${r.val}</small>
        </div>
        <button class="btn-pill" data-open-folder="${r.key}">Abrir Pasta</button>
      </div>`).join('');

    list.querySelectorAll('[data-open-folder]').forEach((btn) => {
      btn.addEventListener('click', () => api('/api/open-folder', { method: 'POST', body: JSON.stringify({ folderKey: btn.dataset.openFolder }) }));
    });
  }

  function renderDualShockGuide() {
    const grid = $('pad-bind-grid');
    if (grid) {
      const binds = [
        ['D-Pad (Cima/Baixo/Esq/Dir)', 'Setas do Teclado / D-Pad'],
        ['✕ Cruz (Confirmar)', 'Z / K / Botão Sul'],
        ['○ Círculo (Voltar)', 'X / L / Botão Leste'],
        ['□ Quadrado', 'A / J / Botão Oeste'],
        ['△ Triângulo', 'S / I / Botão Norte'],
        ['Start / Select', 'Enter / Shift Direito'],
        ['L1 / R1', 'Q / E'],
        ['L2 / R2', '1 / 3'],
      ];
      grid.innerHTML = binds.map(([k, v]) => `
        <div class="pad-bind-item">
          <span>${k}</span>
          <button class="pad-bind-btn">${v}</button>
        </div>`).join('');
    }
    const hk = $('hotkeys-bind-grid');
    if (hk) {
      const keys = [
        ['Centro de Controle PS5 (sobre o jogo)', 'Tab / F9 / Shift+Tab'],
        ['Capturar Screenshot para Galeria', 'F8'],
        ['Pausar / Retomar Emulação', 'Espaço'],
        ['Alternar Tela Cheia / Janela', 'F11'],
        ['Monitor de Hardware EE/GS', 'Centro de Controle'],
      ];
      hk.innerHTML = keys.map(([k, v]) => `
        <div class="pad-bind-item">
          <span>${k}</span>
          <button class="pad-bind-btn">${v}</button>
        </div>`).join('');
    }
  }

  // Sub-tabs (strictly scoped to the parent .settings-panel so Graphics & Controllers never collide!)
  function wireSubtabs(barId, panelAttr) {
    const bar = $(barId);
    if (!bar) return;
    const panel = bar.closest('.settings-panel') || document;
    bar.querySelectorAll('.subtab-btn').forEach((btn) => {
      btn.addEventListener('click', () => {
        window.ps5Audio.playMove();
        const target = btn.dataset.subtab;
        bar.querySelectorAll('.subtab-btn').forEach((b) => b.classList.toggle('active', b === btn));
        panel.querySelectorAll(`[${panelAttr}]`).forEach((p) => {
          p.classList.toggle('hidden', p.getAttribute(panelAttr) !== target);
        });
      });
    });
  }
  wireSubtabs('pers-subtabs', 'data-subpanel');
  wireSubtabs('iface-subtabs', 'data-subpanel');
  wireSubtabs('gfx-subtabs', 'data-subpanel');
  wireSubtabs('pad-subtabs', 'data-subpanel');

  // BIOS & GameList actions
  $('rescan-all-games')?.addEventListener('click', async () => {
    await loadAll();
    renderGameListTables();
    showToast(`Biblioteca atualizada: ${state.games.length} título(s)`);
  });
  $('btn-import-bios-settings')?.addEventListener('click', async () => {
    await os.importBiosFile();
    renderBiosTables();
  });
  $('open-bios-dir')?.addEventListener('click', () => api('/api/open-folder', { method: 'POST', body: JSON.stringify({ folderKey: 'Bios' }) }));
  $('refresh-bios-list')?.addEventListener('click', async () => {
    await loadAll();
    renderBiosTables();
    showToast('Lista de BIOS atualizada');
  });
  $('btn-test-bios-from-settings')?.addEventListener('click', launchBIOS);

  // Memcards actions
  $('mc-slot1-enable')?.addEventListener('change', (e) => saveConfigPatch({ memcardSlot1Enable: e.target.checked }).then(loadMemcards));
  $('mc-slot2-enable')?.addEventListener('change', (e) => saveConfigPatch({ memcardSlot2Enable: e.target.checked }).then(loadMemcards));
  $('mc-slot1-select')?.addEventListener('change', (e) => saveConfigPatch({ memcardSlot1: e.target.value }).then(loadMemcards));
  $('mc-slot2-select')?.addEventListener('change', (e) => saveConfigPatch({ memcardSlot2: e.target.value }).then(loadMemcards));
  $('mc-swap-slots')?.addEventListener('click', async () => {
    if (!memcardData) return;
    await saveConfigPatch({
      memcardSlot1: memcardData.slot2Filename,
      memcardSlot2: memcardData.slot1Filename,
      memcardSlot1Enable: memcardData.slot2Enable,
      memcardSlot2Enable: memcardData.slot1Enable,
    });
    await loadMemcards();
    showToast('Slots 1 e 2 invertidos');
  });
  $('mc-create-btn')?.addEventListener('click', async () => {
    const name = `Mcd-PCS5-${String(Date.now()).slice(-4)}.ps2`;
    memcardData = await api('/api/memcards/create', { method: 'POST', body: JSON.stringify({ name }) });
    renderMemcards();
    showToast(`Memory Card criado: ${name} (8 MB)`);
  });
  $('mc-open-dir')?.addEventListener('click', () => api('/api/open-folder', { method: 'POST', body: JSON.stringify({ folderKey: 'MemoryCards' }) }));
  $('mc-refresh-btn')?.addEventListener('click', loadMemcards);

  $('settings-reset-section')?.addEventListener('click', async () => {
    const sec = state.activeSettingsSection || 'interface';
    if (sec === 'personalize') { $('reset-theme')?.click(); return; }
    await saveConfigPatch({ renderer: 'Vulkan', upscale: 3, anisotropy: 16, widescreen: true, vsync: true, fastBoot: true, linearFilter: true, frameLimiter: true, showFps: true, showResolution: true, emuVolume: 100 });
    await loadAll();
    await loadAllIniControls();
    window.ps5Audio.playConfirm();
    showToast('Padrões recomendados do PCS5 (Vulkan 3x + 16x Anisotrópico) restaurados!');
  });

  // Library toolbar
  $('lib-scan-btn')?.addEventListener('click', async () => {
    await loadAll();
    showToast(`${state.games.length} título(s) escaneado(s)`);
  });
  $('lib-covers-btn')?.addEventListener('click', async () => {
    await api('/api/covers/download-all', { method: 'POST', body: '{}' });
    showToast('Capas atualizadas');
    setTimeout(loadAll, 1200);
  });

  // Media / System / Tools cards
  $('media-launch-file')?.addEventListener('click', async () => {
    showToast('Selecione um arquivo .ISO ou .ELF...');
    const res = await api('/api/launch-file', { method: 'POST', body: '{}' });
    if (res.ok) {
      const name = res.pickedPath ? res.pickedPath.split('\\').pop() : 'Jogo PS2';
      if (!res.externalRenderer) {
        window.ps5OS.startEmuViewport?.(name);
      }
      showToast(`Iniciando ${name} no PCS5`, 4200);
    } else if (!res.cancelled && res.error) {
      showToast(res.error);
    }
  });
  $('media-download-covers')?.addEventListener('click', () => $('lib-covers-btn')?.click());
  $('media-open-datadir')?.addEventListener('click', () => api('/api/open-folder', { method: 'POST', body: JSON.stringify({ folderKey: 'data' }) }));
  $('media-open-cheats-dir')?.addEventListener('click', () => api('/api/open-folder', { method: 'POST', body: JSON.stringify({ folderKey: 'Savestates' }) }));
  $('media-open-inspector')?.addEventListener('click', openProjectInspector);
  $('media-create-shortcut')?.addEventListener('click', async () => {
    const res = await api('/api/create-shortcut', { method: 'POST', body: '{}' });
    showToast(res.ok ? 'Atalho PCS5 criado na Área de Trabalho!' : 'Falha ao criar atalho');
  });
  $('media-about-pcsx2')?.addEventListener('click', () => {
    showToast('PCS5 v1.0 • Emulador PS2 Próprio (R5900 + DMAC + GIF + GS Rasterizer + Console OS PS5)', 5000);
  });

  // 6-Step Setup Wizard
  function renderWizardStep() {
    $('wiz-step-badge').textContent = `Etapa ${wizardStep + 1} de 6`;
    document.querySelectorAll('#wizard-steps-nav .wizard-step-pill').forEach((btn, idx) => {
      btn.classList.toggle('active', idx === wizardStep);
      btn.classList.toggle('done', idx < wizardStep);
    });
    document.querySelectorAll('[data-wiz-step]').forEach((pane) => {
      pane.classList.toggle('hidden', Number(pane.dataset.wizStep) !== wizardStep);
    });
    $('wiz-prev').style.visibility = wizardStep === 0 ? 'hidden' : 'visible';
    $('wiz-next').classList.toggle('hidden', wizardStep === 5);
    $('wiz-finish').classList.toggle('hidden', wizardStep !== 5);

    if (wizardStep === 1) renderBiosTables();
    if (wizardStep === 2) {
      const tbody = $('wiz-gamedirs-table');
      if (tbody) {
        const dirs = (state.config && state.config.isoDirs) || [];
        tbody.innerHTML = dirs.length
          ? dirs.map((d) => `<tr><td>${d}</td><td><span class="bios-badge">Ativo</span></td></tr>`).join('')
          : `<tr><td colspan="2" style="color:var(--ps5-muted);">Nenhuma pasta adicionada ainda.</td></tr>`;
      }
    }
    if (wizardStep === 5 && $('wiz-summary-card')) {
      const bios = state.projectStatus?.bios;
      const biosTxt = bios?.validCount > 0 ? bios.files[0].name : 'Kernel HLE integrado (sem BIOS externa)';
      const dirsTxt = (state.config?.isoDirs || []).length;
      $('wiz-summary-card').innerHTML = `
        <h3>Resumo da Configuração PCS5</h3>
        <div class="compat-list">
          <div class="compat-row"><span>Núcleo Emulador</span><span class="bios-badge">PCS5.Core v1.0 (MIPS R5900 + GS)</span></div>
          <div class="compat-row"><span>BIOS PlayStation 2</span><span class="bios-badge">${biosTxt}</span></div>
          <div class="compat-row"><span>Pastas de Jogos</span><span>${dirsTxt} diretório(s) (${state.games.length} título(s))</span></div>
          <div class="compat-row"><span>Escala GS</span><span>${state.config?.upscale || 2}x Software GS</span></div>
        </div>`;
    }
  }

  function openWizard() {
    closeAllModals(true);
    state.wizardOpen = true;
    $('modal-wizard')?.classList.add('open');
    $('overlay-backdrop')?.classList.add('open');
    wizardStep = 0;
    if ($('wiz-preset')) $('wiz-preset').value = state.config?.customization?.preset || 'ps5-classic';
    renderWizardStep();
    window.ps5Audio.playConfirm();
  }

  window.__pcs5OpenWizard = openWizard;
  $('media-open-wizard')?.addEventListener('click', openWizard);
  $('btn-open-wizard-from-settings')?.addEventListener('click', openWizard);
  $('close-wizard')?.addEventListener('click', closeAllModals);
  document.querySelectorAll('#wizard-steps-nav .wizard-step-pill').forEach((btn) => {
    btn.addEventListener('click', () => { wizardStep = Number(btn.dataset.step); renderWizardStep(); });
  });
  $('wiz-prev')?.addEventListener('click', () => { if (wizardStep > 0) { wizardStep--; renderWizardStep(); } });
  $('wiz-next')?.addEventListener('click', () => { if (wizardStep < 5) { wizardStep++; renderWizardStep(); } });
  $('wiz-preset')?.addEventListener('change', (e) => saveCustomizationPatch({ preset: e.target.value }));
  $('wiz-import-bios')?.addEventListener('click', async () => { await os.importBiosFile(); renderBiosTables(); });
  $('wiz-pick-bios')?.addEventListener('click', async () => { await os.pickBiosFolder(); renderBiosTables(); });
  $('wiz-open-bios')?.addEventListener('click', () => api('/api/open-folder', { method: 'POST', body: JSON.stringify({ folderKey: 'Bios' }) }));
  $('wiz-add-gamedir')?.addEventListener('click', async () => { await os.pickIsoFolder(); renderWizardStep(); });
  $('wiz-finish')?.addEventListener('click', async () => {
    await api('/api/setup/complete', { method: 'POST', body: '{}' });
    if ($('wiz-shortcut')?.checked) await api('/api/create-shortcut', { method: 'POST', body: '{}' });
    closeAllModals();
    renderHero();
    showToast('Configuração PCS5 concluída!', 3500);
  });

  // ========================================================================
  // Full Engine INI Sync — wires ALL [data-ini] & [data-ini-range] controls
  // in the PS5 Settings UI directly to the Vulkan/DX12 engine INI!
  // ========================================================================
  let iniBound = false;

  function parseIniSpec(spec) {
    const dot = spec.lastIndexOf('.');
    if (dot <= 0) return null;
    return { section: spec.slice(0, dot), key: spec.slice(dot + 1) };
  }

  async function saveIniKey(spec, value, silent = false) {
    const parsed = parseIniSpec(spec);
    if (!parsed) return;
    try {
      await api('/api/engine/ini', {
        method: 'POST',
        body: JSON.stringify({ section: parsed.section, key: parsed.key, value: String(value) }),
      });
      // Sync OsdShowMessages automatically when OsdMessagesPos changes
      if (parsed.section === 'EmuCore/GS' && parsed.key === 'OsdMessagesPos') {
        await api('/api/engine/ini', {
          method: 'POST',
          body: JSON.stringify({ section: 'EmuCore/GS', key: 'OsdShowMessages', value: String(value) !== '0' ? 'true' : 'false' }),
        });
      }
      if (!silent) {
        showToast('Configuração salva no motor PS2 (reabra o jogo se já estiver rodando)', 2200);
      }
    } catch {}
  }

  async function loadAllIniControls() {
    try {
      const res = await api('/api/engine/ini');
      const sections = res?.sections || {};
      const getVal = (spec) => {
        const p = parseIniSpec(spec);
        if (!p) return undefined;
        const secKey = Object.keys(sections).find((k) => k.toLowerCase() === p.section.toLowerCase());
        if (!secKey) return undefined;
        const sec = sections[secKey] || {};
        const keyName = Object.keys(sec).find((k) => k.toLowerCase() === p.key.toLowerCase());
        return keyName !== undefined ? sec[keyName] : undefined;
      };

      document.querySelectorAll('[data-ini]').forEach((el) => {
        const val = getVal(el.dataset.ini);
        if (val === undefined) return;
        if (el.type === 'checkbox') {
          el.checked = val === 'true' || val === '1';
        } else {
          el.value = val;
        }
      });

      document.querySelectorAll('[data-ini-range]').forEach((el) => {
        const val = getVal(el.dataset.iniRange);
        if (val !== undefined) el.value = val;
        const lbl = document.querySelector(`[data-range-val="${el.dataset.iniRange}"]`);
        if (lbl) lbl.textContent = `${el.value}${lbl.textContent.includes('%') ? '%' : ''}`;
      });
    } catch {}
  }

  function bindAllIniControls() {
    if (iniBound) return;
    iniBound = true;

    document.querySelectorAll('[data-ini]').forEach((el) => {
      const ev = el.type === 'text' || el.type === 'number' ? 'change' : 'change';
      el.addEventListener(ev, () => {
        const val = el.type === 'checkbox' ? (el.checked ? 'true' : 'false') : el.value;
        saveIniKey(el.dataset.ini, val);
      });
    });

    document.querySelectorAll('[data-ini-range]').forEach((el) => {
      let debounceTimer = null;
      el.addEventListener('input', () => {
        const lbl = document.querySelector(`[data-range-val="${el.dataset.iniRange}"]`);
        if (lbl) lbl.textContent = `${el.value}${lbl.textContent.includes('%') ? '%' : ''}`;
        clearTimeout(debounceTimer);
        debounceTimer = setTimeout(() => saveIniKey(el.dataset.iniRange, el.value, true), 220);
      });
      el.addEventListener('change', () => {
        clearTimeout(debounceTimer);
        saveIniKey(el.dataset.iniRange, el.value);
      });
    });

    const toggleAllOsd = async (checked) => {
      const entries = {};
      document.querySelectorAll('#osd-indicators-grid input[type="checkbox"][data-ini]').forEach((cb) => {
        cb.checked = checked;
        const parsed = parseIniSpec(cb.dataset.ini);
        if (parsed && parsed.section === 'EmuCore/GS') {
          entries[parsed.key] = checked ? 'true' : 'false';
        } else if (parsed) {
          saveIniKey(cb.dataset.ini, checked ? 'true' : 'false', true);
        }
      });
      await api('/api/engine/ini/batch', {
        method: 'POST',
        body: JSON.stringify({ section: 'EmuCore/GS', entries }),
      }).catch(() => {});
      window.ps5Audio.playConfirm();
      showToast(checked ? 'Todos os indicadores OSD ativados no motor PS2' : 'Todos os indicadores OSD desativados');
    };

    const btnOsdAll = $('osd-select-all');
    if (btnOsdAll) btnOsdAll.addEventListener('click', () => toggleAllOsd(true));
    const btnOsdClear = $('osd-clear-all');
    if (btnOsdClear) btnOsdClear.addEventListener('click', () => toggleAllOsd(false));
  }

  bindAllIniControls();

  // Wire Lista de Jogos Exclusion Buttons & Setup Wizard Controller Preset Buttons
  const bindEl = (id, fn) => { const el = $(id); if (el) el.addEventListener('click', fn); };

  bindEl('add-excluded-dir', async () => {
    const res = await api('/api/browse', { method: 'POST', body: JSON.stringify({ mode: 'folder' }) });
    if (res && res.path) {
      const next = [...new Set([...(state.config?.excludedPaths || []), res.path])];
      await saveConfigPatch({ excludedPaths: next });
      await loadAll();
      renderGameListTables();
      showToast('Pasta excluída do escaneamento');
    }
  });

  bindEl('add-excluded-file', async () => {
    const res = await api('/api/browse', { method: 'POST', body: JSON.stringify({ mode: 'game' }) });
    if (res && res.path) {
      const next = [...new Set([...(state.config?.excludedPaths || []), res.path])];
      await saveConfigPatch({ excludedPaths: next });
      await loadAll();
      renderGameListTables();
      showToast('Arquivo excluído do escaneamento');
    }
  });

  const applySdlPadPreset = async (portSection, dev) => {
    const entries = {
      Type: 'DualShock2',
      Up: `${dev}/DPadUp`, Right: `${dev}/DPadRight`, Down: `${dev}/DPadDown`, Left: `${dev}/DPadLeft`,
      Triangle: `${dev}/FaceNorth`, Circle: `${dev}/FaceEast`, Cross: `${dev}/FaceSouth`, Square: `${dev}/FaceWest`,
      Select: `${dev}/Back`, Start: `${dev}/Start`,
      L1: `${dev}/LeftShoulder`, L2: `${dev}/+LeftTrigger`, R1: `${dev}/RightShoulder`, R2: `${dev}/+RightTrigger`,
      L3: `${dev}/LeftStick`, R3: `${dev}/RightStick`,
      LUp: `${dev}/-LeftY`, LRight: `${dev}/+LeftX`, LDown: `${dev}/+LeftY`, LLeft: `${dev}/-LeftX`,
      RUp: `${dev}/-RightY`, RRight: `${dev}/+RightX`, RDown: `${dev}/+RightY`, RLeft: `${dev}/-RightX`,
      LargeMotor: `${dev}/LargeMotor`, SmallMotor: `${dev}/SmallMotor`,
    };
    await api('/api/engine/ini/batch', { method: 'POST', body: JSON.stringify({ section: portSection, entries }) });
  };

  bindEl('wiz-pad1-sdl', async () => {
    await applySdlPadPreset('Pad1', 'SDL-0');
    const st = $('wiz-pad1-status');
    if (st) st.textContent = '✅ Porta 1 auto-mapeada para Controle SDL-0 (DualSense / Xbox)';
    window.ps5Audio.playConfirm();
    showToast('Porta 1 auto-mapeada para Controle!');
  });

  bindEl('wiz-pad1-kbd', async () => {
    const entries = {
      Type: 'DualShock2',
      Up: 'Keyboard/W', Down: 'Keyboard/S', Left: 'Keyboard/A', Right: 'Keyboard/D',
      Cross: 'Keyboard/K', Circle: 'Keyboard/L', Square: 'Keyboard/J', Triangle: 'Keyboard/I',
      Start: 'Keyboard/Return', Select: 'Keyboard/Backspace',
      L1: 'Keyboard/Q', R1: 'Keyboard/E', L2: 'Keyboard/1', R2: 'Keyboard/3',
    };
    await api('/api/engine/ini/batch', { method: 'POST', body: JSON.stringify({ section: 'Pad1', entries }) });
    const st = $('wiz-pad1-status');
    if (st) st.textContent = '✅ Porta 1 mapeada para Teclado (WASD + J/K/L/I)';
    window.ps5Audio.playConfirm();
    showToast('Porta 1 configurada para Teclado!');
  });

  bindEl('wiz-pad2-sdl', async () => {
    await applySdlPadPreset('Pad2', 'SDL-1');
    const st = $('wiz-pad2-status');
    if (st) st.textContent = '✅ Porta 2 auto-mapeada para Controle SDL-1';
    window.ps5Audio.playConfirm();
    showToast('Porta 2 auto-mapeada para Controle 2!');
  });

  bindEl('wiz-pad2-none', async () => {
    await saveIniKey('Pad2.Type', 'None', true);
    const st = $('wiz-pad2-status');
    if (st) st.textContent = 'Porta 2 desativada (Não Conectado).';
    window.ps5Audio.playConfirm();
    showToast('Porta 2 definida como Não Conectado');
  });

  // ========================================================================
  // Interactive DualShock 2 Pad Mapper, Hotkeys Mapper & RetroAchievements
  // ========================================================================
  const PAD_KEYS = [
    ['Up', 'D-Pad Cima'], ['Down', 'D-Pad Baixo'], ['Left', 'D-Pad Esquerda'], ['Right', 'D-Pad Direita'],
    ['Triangle', 'Triângulo (△)'], ['Circle', 'Círculo (○)'], ['Cross', 'Cruz (✕)'], ['Square', 'Quadrado (□)'],
    ['Select', 'Select'], ['Start', 'Start'], ['L1', 'L1'], ['R1', 'R1'],
    ['L2', 'L2'], ['R2', 'R2'], ['L3', 'L3'], ['R3', 'R3'],
    ['LUp', 'Analógico Esq ↑'], ['LDown', 'Analógico Esq ↓'], ['LLeft', 'Analógico Esq ←'], ['LRight', 'Analógico Esq →'],
    ['RUp', 'Analógico Dir ↑'], ['RDown', 'Analógico Dir ↓'], ['RLeft', 'Analógico Dir ←'], ['RRight', 'Analógico Dir →'],
    ['LargeMotor', 'Motor Grande'], ['SmallMotor', 'Motor Pequeno'],
  ];

  const HOTKEY_KEYS = [
    ['TogglePause', 'Alternar Pausa'],
    ['FrameAdvance', 'Avanço de Frames'],
    ['ToggleFrameLimit', 'Alternar Limite de FPS'],
    ['ToggleTurbo', 'Alternar Turbo (Fast-Forward)'],
    ['HoldTurbo', 'Turbo (Segurar)'],
    ['ToggleSlowMotion', 'Câmera Lenta'],
    ['IncreaseSpeed', 'Aumentar Velocidade'],
    ['DecreaseSpeed', 'Diminuir Velocidade'],
    ['Screenshot', 'Captura de Tela'],
    ['SaveStateToSlot', 'Salvar Estado no Slot'],
    ['LoadStateFromSlot', 'Carregar Estado do Slot'],
    ['ResetVM', 'Reiniciar Console PS2'],
  ];

  const SDL_BTN_NAMES = {
    0: 'A', 1: 'B', 2: 'X', 3: 'Y',
    4: 'LeftShoulder', 5: 'RightShoulder',
    6: '+LeftTrigger', 7: '+RightTrigger',
    8: 'Back', 9: 'Start',
    10: 'LeftStick', 11: 'RightStick',
    12: 'DPadUp', 13: 'DPadDown', 14: 'DPadLeft', 15: 'DPadRight',
  };

  let cachedIniSections = {};
  let activeCapture = null;

  function jsKeyToPcsx2(e) {
    const code = e.code || '';
    if (code.startsWith('Key')) return `Keyboard/${code.slice(3)}`;
    if (code.startsWith('Digit')) return `Keyboard/${code.slice(5)}`;
    if (code.startsWith('Arrow')) return `Keyboard/${code.slice(5)}`;
    if (code === 'Enter') return 'Keyboard/Return';
    if (code === 'Space') return 'Keyboard/Space';
    if (code === 'Backspace') return 'Keyboard/Backspace';
    if (code === 'ShiftLeft') return 'Keyboard/Shift';
    if (code === 'ShiftRight') return 'Keyboard/Shift';
    if (code.startsWith('F') && /^F\d+$/.test(code)) return `Keyboard/${code}`;
    return `Keyboard/${e.key.length === 1 ? e.key.toUpperCase() : code}`;
  }

  function startBindingCapture(section, key, btnEl) {
    if (activeCapture) activeCapture.cancel();
    const prevText = btnEl.textContent;
    btnEl.textContent = 'Aperte tecla ou botão... (ESC cancela)';
    btnEl.classList.add('gp-focus');

    let done = false;
    let rafId = 0;

    const finish = async (bindStr) => {
      if (done) return;
      done = true;
      window.removeEventListener('keydown', onKey, true);
      cancelAnimationFrame(rafId);
      btnEl.classList.remove('gp-focus');
      activeCapture = null;
      if (bindStr !== null) {
        await saveIniKey(`${section}.${key}`, bindStr);
        btnEl.textContent = bindStr || '(Vazio)';
        window.ps5Audio.playConfirm();
        showToast(`${section}.${key} → ${bindStr || 'Removido'}`);
      } else {
        btnEl.textContent = prevText;
      }
    };

    const onKey = (e) => {
      e.preventDefault();
      e.stopPropagation();
      if (e.key === 'Escape') { finish(null); return; }
      finish(jsKeyToPcsx2(e));
    };

    const pollPadBind = () => {
      if (done) return;
      const pads = navigator.getGamepads ? Array.from(navigator.getGamepads()).filter((p) => p && p.connected) : [];
      for (let pi = 0; pi < pads.length; pi++) {
        const p = pads[pi];
        for (let bi = 0; bi < p.buttons.length; bi++) {
          if (p.buttons[bi]?.pressed && SDL_BTN_NAMES[bi]) {
            finish(`SDL-${pi}/${SDL_BTN_NAMES[bi]}`);
            return;
          }
        }
        const axisMap = [
          [0, -1, '-LeftX'], [0, 1, '+LeftX'],
          [1, -1, '-LeftY'], [1, 1, '+LeftY'],
          [2, -1, '-RightX'], [2, 1, '+RightX'],
          [3, -1, '-RightY'], [3, 1, '+RightY'],
        ];
        for (const [ai, sign, name] of axisMap) {
          const v = p.axes[ai] || 0;
          if (sign < 0 ? v < -0.75 : v > 0.75) {
            finish(`SDL-${pi}/${name}`);
            return;
          }
        }
      }
      rafId = requestAnimationFrame(pollPadBind);
    };

    window.addEventListener('keydown', onKey, true);
    rafId = requestAnimationFrame(pollPadBind);
    activeCapture = { cancel: () => finish(null) };
  }

  async function renderInteractivePadAndHotkeys() {
    try {
      const res = await api('/api/engine/ini');
      cachedIniSections = res?.sections || {};
    } catch {}

    const port = $('pad-edit-port')?.value || 'Pad1';
    const padSec = cachedIniSections[port] || {};

    if ($('pad-port-type')) $('pad-port-type').value = padSec.Type || 'DualShock2';
    const dz = Number(padSec.Deadzone ?? 0.15);
    const sc = Number(padSec.AxisScale ?? 1.33);
    if ($('pad-deadzone')) $('pad-deadzone').value = String(dz);
    if ($('pad-deadzone-val')) $('pad-deadzone-val').textContent = `${Math.round(dz * 100)}%`;
    if ($('pad-axis-scale')) $('pad-axis-scale').value = String(sc);
    if ($('pad-axis-scale-val')) $('pad-axis-scale-val').textContent = `${Math.round(sc * 100)}%`;

    const grid = $('pad-bind-grid');
    if (grid) {
      grid.innerHTML = PAD_KEYS.map(([k, label]) => `
        <div class="pad-bind-item">
          <span>${label}</span>
          <button class="pad-bind-btn" data-rebind-sec="${port}" data-rebind-key="${k}">
            ${padSec[k] || '(Não mapeado)'}
          </button>
        </div>`).join('');

      grid.querySelectorAll('[data-rebind-key]').forEach((btn) => {
        btn.addEventListener('click', () => startBindingCapture(btn.dataset.rebindSec, btn.dataset.rebindKey, btn));
      });
    }

    const hkSec = cachedIniSections.Hotkeys || {};
    const hkGrid = $('hotkeys-bind-grid');
    if (hkGrid) {
      hkGrid.innerHTML = HOTKEY_KEYS.map(([k, label]) => `
        <div class="pad-bind-item">
          <span>${label}</span>
          <button class="pad-bind-btn" data-rebind-sec="Hotkeys" data-rebind-key="${k}">
            ${hkSec[k] || '(Não atribuído)'}
          </button>
        </div>`).join('');

      hkGrid.querySelectorAll('[data-rebind-key]').forEach((btn) => {
        btn.addEventListener('click', () => startBindingCapture(btn.dataset.rebindSec, btn.dataset.rebindKey, btn));
      });
    }
  }

  $('pad-edit-port')?.addEventListener('change', renderInteractivePadAndHotkeys);
  $('pad-port-type')?.addEventListener('change', async (e) => {
    const port = $('pad-edit-port')?.value || 'Pad1';
    await saveIniKey(`${port}.Type`, e.target.value);
    showToast(`${port} alterado para ${e.target.value}`);
  });
  $('pad-deadzone')?.addEventListener('input', (e) => {
    if ($('pad-deadzone-val')) $('pad-deadzone-val').textContent = `${Math.round(Number(e.target.value) * 100)}%`;
  });
  $('pad-deadzone')?.addEventListener('change', (e) => {
    const port = $('pad-edit-port')?.value || 'Pad1';
    saveIniKey(`${port}.Deadzone`, Number(e.target.value).toFixed(6));
  });
  $('pad-axis-scale')?.addEventListener('input', (e) => {
    if ($('pad-axis-scale-val')) $('pad-axis-scale-val').textContent = `${Math.round(Number(e.target.value) * 100)}%`;
  });
  $('pad-axis-scale')?.addEventListener('change', (e) => {
    const port = $('pad-edit-port')?.value || 'Pad1';
    saveIniKey(`${port}.AxisScale`, Number(e.target.value).toFixed(6));
  });

  $('pad-automap-sdl')?.addEventListener('click', async () => {
    const port = $('pad-edit-port')?.value || 'Pad1';
    const dev = port === 'Pad2' ? 'SDL-1' : 'SDL-0';
    await api('/api/engine/ini/batch', {
      method: 'POST',
      body: JSON.stringify({
        section: port,
        entries: {
          Type: 'DualShock2',
          Up: `${dev}/DPadUp`, Right: `${dev}/DPadRight`, Down: `${dev}/DPadDown`, Left: `${dev}/DPadLeft`,
          Triangle: `${dev}/Y`, Circle: `${dev}/B`, Cross: `${dev}/A`, Square: `${dev}/X`,
          Select: `${dev}/Back`, Start: `${dev}/Start`,
          L1: `${dev}/LeftShoulder`, L2: `${dev}/+LeftTrigger`, R1: `${dev}/RightShoulder`, R2: `${dev}/+RightTrigger`,
          L3: `${dev}/LeftStick`, R3: `${dev}/RightStick`,
          LUp: `${dev}/-LeftY`, LRight: `${dev}/+LeftX`, LDown: `${dev}/+LeftY`, LLeft: `${dev}/-LeftX`,
          RUp: `${dev}/-RightY`, RRight: `${dev}/+RightX`, RDown: `${dev}/+RightY`, RLeft: `${dev}/-RightX`,
          LargeMotor: `${dev}/LargeMotor`, SmallMotor: `${dev}/SmallMotor`,
          Deadzone: '0.150000', AxisScale: '1.330000',
        },
      }),
    });
    window.ps5Audio.playConfirm();
    await renderInteractivePadAndHotkeys();
    showToast(`${port} auto-mapeado para ${dev} (DualShock 2)!`);
  });

  $('pad-automap-kbd')?.addEventListener('click', async () => {
    const port = $('pad-edit-port')?.value || 'Pad1';
    await api('/api/engine/ini/batch', {
      method: 'POST',
      body: JSON.stringify({
        section: port,
        entries: {
          Type: 'DualShock2',
          Up: 'Keyboard/Up', Right: 'Keyboard/Right', Down: 'Keyboard/Down', Left: 'Keyboard/Left',
          Triangle: 'Keyboard/I', Circle: 'Keyboard/L', Cross: 'Keyboard/K', Square: 'Keyboard/J',
          Select: 'Keyboard/Backspace', Start: 'Keyboard/Return',
          L1: 'Keyboard/Q', L2: 'Keyboard/1', R1: 'Keyboard/E', R2: 'Keyboard/3',
          L3: 'Keyboard/2', R3: 'Keyboard/4',
          LUp: 'Keyboard/W', LLeft: 'Keyboard/A', LDown: 'Keyboard/S', LRight: 'Keyboard/D',
        },
      }),
    });
    window.ps5Audio.playConfirm();
    await renderInteractivePadAndHotkeys();
    showToast(`${port} mapeado para Teclado!`);
  });

  $('pad-disable-port')?.addEventListener('click', async () => {
    const port = $('pad-edit-port')?.value || 'Pad1';
    await saveIniKey(`${port}.Type`, 'None');
    window.ps5Audio.playBack();
    await renderInteractivePadAndHotkeys();
    showToast(`${port} desconectada.`);
  });

  async function refreshRetroAchievementsUi() {
    if ($('cfg-ra-user')) $('cfg-ra-user').value = state.config?.raUsername || '';
    if ($('cfg-ra-key')) $('cfg-ra-key').value = state.config?.raApiKey || '';
    try {
      const st = await api('/api/achievements/status');
      const card = $('ra-logged-card');
      const formRow = $('ra-login-form-row');
      const lbl = $('ra-account-status');
      if (st && st.loggedIn) {
        if (card) card.classList.remove('hidden');
        if (formRow) formRow.classList.add('hidden');
        const nameEl = $('ra-logged-name');
        const metaEl = $('ra-logged-meta');
        const picEl = $('ra-avatar-pic');
        if (nameEl) nameEl.textContent = `✅ Conectado como ${st.username}`;
        if (metaEl) metaEl.textContent = `Hardcore: ${st.score || 0} pts • Softcore: ${st.softcoreScore || 0} pts • rcheevos ativo no motor PS2`;
        if (picEl && st.avatarUrl) picEl.style.backgroundImage = `url('${st.avatarUrl}')`;
      } else {
        if (card) card.classList.add('hidden');
        if (formRow) formRow.classList.remove('hidden');
        if (lbl) lbl.textContent = 'Não conectado. Entre com seu usuário e senha do RetroAchievements (igual ao PCSX2).';
      }
    } catch {}
  }

  $('btn-ra-login')?.addEventListener('click', async () => {
    const username = $('cfg-ra-user')?.value.trim() || '';
    const password = $('cfg-ra-pass')?.value || '';
    if (!username || !password) {
      showToast('Digite seu usuário e senha do RetroAchievements');
      return;
    }
    const btn = $('btn-ra-login');
    if (btn) btn.disabled = true;
    showToast('🔐 Autenticando no RetroAchievements...');
    try {
      const res = await api('/api/achievements/login', {
        method: 'POST',
        body: JSON.stringify({ username, password }),
      });
      if (res && res.ok) {
        if ($('cfg-ra-pass')) $('cfg-ra-pass').value = '';
        await loadAll();
        await loadAllIniControls();
        await refreshRetroAchievementsUi();
        window.ps5Audio.playConfirm();
        showToast(`🏆 RetroAchievements conectado como ${res.username} (${res.score} pts)!`, 4200);
      } else {
        showToast(res?.error || 'Falha no login RetroAchievements', 4500);
      }
    } catch (err) {
      showToast(err.message);
    } finally {
      if (btn) btn.disabled = false;
    }
  });

  $('btn-ra-logout')?.addEventListener('click', async () => {
    await api('/api/achievements/logout', { method: 'POST' });
    await loadAll();
    await loadAllIniControls();
    await refreshRetroAchievementsUi();
    window.ps5Audio.playBack();
    showToast('Conta RetroAchievements desconectada.');
  });

  $('btn-ra-register')?.addEventListener('click', () => {
    api('/api/store/open-url', { method: 'POST', body: JSON.stringify({ url: 'https://retroachievements.org/createaccount.php' }) }).catch(() => {});
  });

  $('btn-ra-sync')?.addEventListener('click', async () => {
    const raApiKey = $('cfg-ra-key')?.value.trim() || '';
    await saveConfigPatch({ raApiKey });
    window.ps5Audio.playConfirm();
    await refreshRetroAchievementsUi();
    showToast(raApiKey ? 'Web API Key salva!' : 'Web API Key removida.');
  });

  // 1-Click PS5 Remaster Graphics Presets
  const GFX_PRESETS = {
    original: {
      label: 'PS2 Original (1x 480p)',
      cfg: { renderer: 'Vulkan', upscale: 1, anisotropy: 0, widescreen: false, noInterlacing: false, vsync: true },
      ini: {
        'EmuCore/GS': {
          AspectRatio: '4:3', HWAA: '0', fxaa: 'false', CASMode: '0', filter: '2', TriFilter: '-1',
          hw_mipmap: 'true', texture_preloading: '2', dithering_ps2: '1', accurate_blending_unit: '1',
          linear_present_mode: '1', pcrtc_antiblur: 'false', ShadeBoost: 'false', UserHacks: 'false',
        },
      },
    },
    hd: {
      label: 'HD Fluido (2x 720p)',
      cfg: { renderer: 'Vulkan', upscale: 2, anisotropy: 8, widescreen: true, noInterlacing: true, vsync: true },
      ini: {
        'EmuCore/GS': {
          AspectRatio: '16:9', HWAA: '0', fxaa: 'true', CASMode: '1', CASSharpness: '35', filter: '2', TriFilter: '-1',
          hw_mipmap: 'true', texture_preloading: '2', dithering_ps2: '2', accurate_blending_unit: '1',
          linear_present_mode: '2', pcrtc_antiblur: 'true', LoadTextureReplacements: 'true',
          LoadTextureReplacementsAsync: 'true', UserHacks: 'false',
        },
      },
    },
    remaster: {
      label: 'PS5 Remaster 1080p (3x Vulkan + 16x AF + CAS)',
      cfg: { renderer: 'Vulkan', upscale: 3, anisotropy: 16, widescreen: true, noInterlacing: true, vsync: true },
      ini: {
        'EmuCore/GS': {
          AspectRatio: '16:9', HWAA: '0', fxaa: 'true', CASMode: '2', CASSharpness: '50', filter: '2', TriFilter: '-1',
          hw_mipmap: 'true', texture_preloading: '2', dithering_ps2: '2', accurate_blending_unit: '2',
          linear_present_mode: '2', pcrtc_antiblur: 'true', ShadeBoost: 'true',
          ShadeBoost_Brightness: '52', ShadeBoost_Contrast: '56', ShadeBoost_Saturation: '60',
          LoadTextureReplacements: 'true', LoadTextureReplacementsAsync: 'true', UserHacks: 'false',
        },
      },
    },
    qhd: {
      label: 'Ultra QHD (4x 1440p + 16x AF + Blending Alto)',
      cfg: { renderer: 'Vulkan', upscale: 4, anisotropy: 16, widescreen: true, noInterlacing: true, vsync: true },
      ini: {
        'EmuCore/GS': {
          AspectRatio: '16:9', HWAA: '0', fxaa: 'true', CASMode: '2', CASSharpness: '55', filter: '2', TriFilter: '-1',
          hw_mipmap: 'true', texture_preloading: '2', dithering_ps2: '2', accurate_blending_unit: '3',
          linear_present_mode: '2', pcrtc_antiblur: 'true', ShadeBoost: 'true',
          ShadeBoost_Brightness: '52', ShadeBoost_Contrast: '56', ShadeBoost_Saturation: '60',
          LoadTextureReplacements: 'true', LoadTextureReplacementsAsync: 'true', UserHacks: 'false',
        },
      },
    },
    '4k': {
      label: '4K UHD Máximo (6x 2160p + 16x AF + Blending Alto)',
      cfg: { renderer: 'Vulkan', upscale: 6, anisotropy: 16, widescreen: true, noInterlacing: true, vsync: true },
      ini: {
        'EmuCore/GS': {
          AspectRatio: '16:9', HWAA: '0', fxaa: 'true', CASMode: '2', CASSharpness: '60', filter: '2', TriFilter: '-1',
          hw_mipmap: 'true', texture_preloading: '2', dithering_ps2: '2', accurate_blending_unit: '3',
          linear_present_mode: '2', pcrtc_antiblur: 'true', ShadeBoost: 'true',
          ShadeBoost_Brightness: '52', ShadeBoost_Contrast: '56', ShadeBoost_Saturation: '60',
          LoadTextureReplacements: 'true', LoadTextureReplacementsAsync: 'true', UserHacks: 'false',
        },
      },
    },
  };

  document.querySelectorAll('[data-gfx-preset]').forEach((btn) => {
    btn.addEventListener('click', async () => {
      const preset = GFX_PRESETS[btn.dataset.gfxPreset];
      if (!preset) return;
      try {
        await saveConfigPatch(preset.cfg);
        await api('/api/engine/ini', { method: 'POST', body: JSON.stringify(preset.ini) });
        await loadAll();
        await loadAllIniControls();
        window.ps5Audio.playConfirm();
        showToast(`✨ Perfil aplicado: ${preset.label}`, 4000);
      } catch (err) {
        showToast(`Erro ao aplicar perfil gráfico: ${err.message}`);
      }
    });
  });

  window.ps5Settings = {
    onOpenSettings(section) {
      loadAllIniControls();
      this.onSelectSection(section);
    },
    onSelectSection(sec) {
      const descEl = $('settings-footer-desc');
      if (descEl) descEl.textContent = SECTION_DESCS[sec] || '';
      if (sec === 'memcards') loadMemcards();
      if (sec === 'bios') renderBiosTables();
      if (sec === 'gamelist') renderGameListTables();
      if (sec === 'folders') renderFoldersPanel();
      if (sec === 'controllers') renderInteractivePadAndHotkeys();
      if (sec === 'achievements') refreshRetroAchievementsUi();
    },
  };
})();
