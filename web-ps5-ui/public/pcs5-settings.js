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
        return `
          <tr class="clickable-row ${selected ? 'selected-row' : ''}" data-bios-name="${f.name}">
            <td><strong>${f.name}</strong></td>
            <td>${f.region} • ${f.version}</td>
            <td>${f.sizeMB} MB</td>
            <td><span class="bios-badge">${selected ? 'Ativa' : (f.validSize ? 'Válida' : 'Verificar')}</span></td>
          </tr>`;
      }).join('');

      tbody.querySelectorAll('[data-bios-name]').forEach((row) => {
        row.addEventListener('click', async () => {
          const name = row.dataset.biosName;
          await saveConfigPatch({ biosFile: name });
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

  // Sub-tabs
  function wireSubtabs(barId, panelAttr) {
    const bar = $(barId);
    if (!bar) return;
    bar.querySelectorAll('.subtab-btn').forEach((btn) => {
      btn.addEventListener('click', () => {
        window.ps5Audio.playMove();
        const target = btn.dataset.subtab;
        bar.querySelectorAll('.subtab-btn').forEach((b) => b.classList.toggle('active', b === btn));
        document.querySelectorAll(`[${panelAttr}]`).forEach((p) => {
          p.classList.toggle('hidden', p.getAttribute(panelAttr) !== target);
        });
      });
    });
  }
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
    await saveConfigPatch({ upscale: 2, widescreen: true, linearFilter: true, frameLimiter: true, showFps: true, showResolution: true });
    await loadAll();
    showToast('Configurações restauradas para o padrão do PCS5');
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
      window.ps5OS.startEmuViewport?.(res.pickedPath.split('\\').pop());
      showToast(`Iniciando ${res.pickedPath.split('\\').pop()} no PCS5 Core`, 4200);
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

  window.ps5Settings = {
    onOpenSettings(section) {
      this.onSelectSection(section);
    },
    onSelectSection(sec) {
      const descEl = $('settings-footer-desc');
      if (descEl) descEl.textContent = SECTION_DESCS[sec] || '';
      if (sec === 'memcards') loadMemcards();
      if (sec === 'bios') renderBiosTables();
      if (sec === 'gamelist') renderGameListTables();
      if (sec === 'folders') renderFoldersPanel();
      if (sec === 'controllers') renderDualShockGuide();
    },
  };
})();
