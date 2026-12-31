// language: JavaScript, file: app.js, target: PCS5 Android & TV Box WebView
(function () {
  "use strict";

  const BRIDGE = window.Pcs5Android || null;

  const I18N = {
    "pt-BR": {
      tabGames: "Jogos",
      tabRemote: "Remote Play",
      tabSettings: "Configurações",
      welcomeTitle: "Início Rápido • PCS5 Mobile & TV",
      welcomeSub: "Jogue PlayStation 2 nativo no Android/TV Box ou conecte ao PC via Remote Play para rodar PS2 e PS3 em 60 FPS.",
      addFolderTitle: "Adicionar Pasta de Jogos",
      addFolderSub: "Selecione a pasta com seus jogos .ISO, .CHD, .CSO ou .BIN no aparelho, cartão SD ou pendrive.",
      remoteTileTitle: "PCS5 Remote Play (PS2 & PS3)",
      remoteTileSub: "Transmita jogos de PS2 e PS3 direto do seu PC Windows para o celular ou TV Box pela rede Wi-Fi / LAN.",
      btnPlay: "▶ Jogar Agora",
      btnAddFolder: "+ Adicionar Pasta",
      btnImportBios: "+ Importar BIOS (.bin)",
      btnRescan: "Atualizar Jogos",
      btnOpenRemote: "Abrir Remote Play",
      btnGetEngine: "Baixar Motor PS2",
      btnRecheck: "Verificar Motor",
      btnClearFolders: "Limpar Pastas",
      btnConnectPc: "Conectar ao PC",
      engineBuiltInDesc: "Motor nativo PCSX2 ARM64 (ARMSX2 v3.1) integrado 100% dentro do PCS5 com Vulkan. Importe uma BIOS PS2 (.bin) e escolha sua pasta de jogos.",
      engineReady: "PCSX2 ARM64 • Vulkan",
      engineMissing: "Núcleo Indisponível",
      biosReady: "BIOS PS2 Pronta",
      biosMissing: "Importar BIOS (.bin)",
      remoteTitle: "Jogue PS2 & PS3 do seu PC no Celular ou TV Box",
      remoteDesc: "Conecte-se ao seu PC rodando o PCS5 v2.0 na mesma rede Wi-Fi, Cabo ou Radmin VPN para jogar PlayStation 2 e PlayStation 3 em até 60 FPS mesmo em TV Box básica.",
      remoteStep1Title: "Mesma Rede ou Radmin VPN",
      remoteStep1Desc: "PC e Celular/TV Box conectados no mesmo Wi-Fi ou rede LAN.",
      remoteStep2Title: "Abra o PCS5 no Windows",
      remoteStep2Desc: "Use o endereço IP exibido no painel Remote Play do PCS5 no PC.",
      remoteStep3Title: "Controle Bluetooth ou TV",
      remoteStep3Desc: "Funciona com DualSense, Xbox, controles genéricos Bluetooth/USB e controle remoto.",
      secEngine: "MOTOR PLAYSTATION 2 NATIVO",
      secLibrary: "BIBLIOTECA DE JOGOS",
      secLanguage: "IDIOMA & SISTEMA",
      langTitle: "Idioma da Interface",
      libraryDesc: "Escolha a pasta onde ficam seus arquivos .ISO, .CHD, .CSO ou .BIN no celular, cartão SD ou pendrive da TV Box.",
      hintNav: "Navegar",
      hintSelect: "Abrir / Jogar",
      hintTabs: "Abas",
      hintBack: "Voltar",
      foldersCount: (n) => `${n} pasta(s) configurada(s)`,
      gamesCount: (n) => `${n} jogo(s) encontrado(s)`,
      toastScanned: (n) => `Biblioteca atualizada: ${n} jogo(s) PS2 encontrado(s).`,
      toastEngineMissing: "Motor PS2 (NetherSX2) não instalado. Abrindo página de download...",
      toastInvalidUrl: "Digite o endereço IP do PC (ex: http://192.168.0.10:5175)."
    },
    "en-US": {
      tabGames: "Games",
      tabRemote: "Remote Play",
      tabSettings: "Settings",
      welcomeTitle: "Quick Start • PCS5 Mobile & TV",
      welcomeSub: "Play PlayStation 2 natively on Android/TV Box or stream PS2 & PS3 at 60 FPS from your Windows PC.",
      addFolderTitle: "Add Games Folder",
      addFolderSub: "Select the folder containing your .ISO, .CHD, .CSO or .BIN games on storage, SD card or USB drive.",
      remoteTileTitle: "PCS5 Remote Play (PS2 & PS3)",
      remoteTileSub: "Stream PS2 and PS3 games straight from your Windows PC over Wi-Fi / LAN.",
      btnPlay: "▶ Play Now",
      btnAddFolder: "+ Add Folder",
      btnRescan: "Rescan Games",
      btnOpenRemote: "Open Remote Play",
      btnGetEngine: "Get PS2 Engine (NetherSX2)",
      btnRecheck: "Recheck",
      btnClearFolders: "Clear Folders",
      btnConnectPc: "Connect to PC",
      engineReady: "PS2 Engine Ready",
      engineMissing: "Install PS2 Engine",
      remoteTitle: "Play PS2 & PS3 from your PC on Phone or TV Box",
      remoteDesc: "Connect to your PC running PCS5 v2.0 on the same Wi-Fi, Ethernet, or Radmin VPN network to play PS2 and PS3 at up to 60 FPS.",
      remoteStep1Title: "Same Network or Radmin VPN",
      remoteStep1Desc: "PC and Phone/TV Box on the same Wi-Fi or LAN.",
      remoteStep2Title: "Open PCS5 on Windows",
      remoteStep2Desc: "Enter the IP address shown in PCS5 Remote Play on your PC.",
      remoteStep3Title: "Bluetooth or TV Remote",
      remoteStep3Desc: "Works with DualSense, Xbox, USB/Bluetooth gamepads, and TV remotes.",
      secEngine: "NATIVE PLAYSTATION 2 ENGINE",
      secLibrary: "GAME LIBRARY",
      secLanguage: "LANGUAGE & SYSTEM",
      langTitle: "Interface Language",
      libraryDesc: "Choose the folder with your .ISO, .CHD, .CSO, or .BIN files on phone storage, SD card, or TV Box USB.",
      hintNav: "Navigate",
      hintSelect: "Open / Play",
      hintTabs: "Tabs",
      hintBack: "Back",
      foldersCount: (n) => `${n} folder(s) configured`,
      gamesCount: (n) => `${n} game(s) found`,
      toastScanned: (n) => `Library updated: ${n} PS2 game(s) found.`,
      toastEngineMissing: "PS2 Engine (NetherSX2) not installed. Opening download page...",
      toastInvalidUrl: "Enter your PC IP address (e.g. http://192.168.0.10:5175)."
    },
    "es-ES": {
      tabGames: "Juegos",
      tabRemote: "Remote Play",
      tabSettings: "Ajustes",
      welcomeTitle: "Inicio Rápido • PCS5 Móvil y TV",
      welcomeSub: "Juega PlayStation 2 nativo en Android/TV Box o transmite PS2 y PS3 a 60 FPS desde tu PC.",
      addFolderTitle: "Añadir Carpeta de Juegos",
      addFolderSub: "Elige la carpeta con tus juegos .ISO, .CHD, .CSO o .BIN en tu dispositivo, SD o USB.",
      remoteTileTitle: "PCS5 Remote Play (PS2 y PS3)",
      remoteTileSub: "Transmite juegos de PS2 y PS3 desde tu PC Windows por Wi-Fi o LAN.",
      btnPlay: "▶ Jugar Ahora",
      btnAddFolder: "+ Añadir Carpeta",
      btnRescan: "Actualizar Juegos",
      btnOpenRemote: "Abrir Remote Play",
      btnGetEngine: "Descargar Motor PS2 (NetherSX2)",
      btnRecheck: "Verificar",
      btnClearFolders: "Limpiar Carpetas",
      btnConnectPc: "Conectar al PC",
      engineReady: "Motor PS2 Listo",
      engineMissing: "Instalar Motor PS2",
      remoteTitle: "Juega PS2 y PS3 de tu PC en Móvil o TV Box",
      remoteDesc: "Conéctate a tu PC con PCS5 v2.0 en la misma red Wi-Fi, Cable o Radmin VPN para jugar hasta a 60 FPS.",
      remoteStep1Title: "Misma Red o Radmin VPN",
      remoteStep1Desc: "PC y Móvil/TV Box en el mismo Wi-Fi o LAN.",
      remoteStep2Title: "Abre PCS5 en Windows",
      remoteStep2Desc: "Usa la dirección IP mostrada en Remote Play de tu PC.",
      remoteStep3Title: "Mando Bluetooth o TV",
      remoteStep3Desc: "Compatible con DualSense, Xbox, mandos Bluetooth/USB y control remoto.",
      secEngine: "MOTOR PLAYSTATION 2 NATIVO",
      secLibrary: "BIBLIOTECA DE JUEGOS",
      secLanguage: "IDIOMA Y SISTEMA",
      langTitle: "Idioma de la Interfaz",
      libraryDesc: "Selecciona la carpeta con tus archivos .ISO, .CHD, .CSO o .BIN.",
      hintNav: "Navegar",
      hintSelect: "Abrir / Jugar",
      hintTabs: "Pestañas",
      hintBack: "Volver",
      foldersCount: (n) => `${n} carpeta(s) configurada(s)`,
      gamesCount: (n) => `${n} juego(s) encontrado(s)`,
      toastScanned: (n) => `Biblioteca actualizada: ${n} juego(s) PS2.`,
      toastEngineMissing: "Motor PS2 no instalado. Abriendo descarga...",
      toastInvalidUrl: "Escribe la IP del PC (ej: http://192.168.0.10:5175)."
    },
    "fr-FR": {
      tabGames: "Jeux",
      tabRemote: "Remote Play",
      tabSettings: "Paramètres",
      welcomeTitle: "Démarrage Rapide • PCS5 Mobile & TV",
      welcomeSub: "Jouez à la PS2 nativement sur Android/TV Box ou streamez PS2 & PS3 à 60 FPS depuis votre PC.",
      addFolderTitle: "Ajouter un Dossier",
      addFolderSub: "Sélectionnez votre dossier contenant les fichiers .ISO, .CHD, .CSO ou .BIN.",
      remoteTileTitle: "PCS5 Remote Play (PS2 & PS3)",
      remoteTileSub: "Streamez vos jeux PS2 et PS3 depuis Windows via Wi-Fi / LAN.",
      btnPlay: "▶ Jouer",
      btnAddFolder: "+ Ajouter Dossier",
      btnRescan: "Actualiser",
      btnOpenRemote: "Ouvrir Remote Play",
      btnGetEngine: "Télécharger Moteur PS2",
      btnRecheck: "Revérifier",
      btnClearFolders: "Effacer Dossiers",
      btnConnectPc: "Connecter au PC",
      engineReady: "Moteur PS2 Prêt",
      engineMissing: "Installer Moteur PS2",
      remoteTitle: "Jouez à la PS2 & PS3 de votre PC sur Mobile ou TV Box",
      remoteDesc: "Connectez-vous à votre PC exécutant PCS5 v2.0 sur le même réseau Wi-Fi ou Radmin VPN.",
      remoteStep1Title: "Même Réseau / Radmin VPN",
      remoteStep1Desc: "PC et appareil Android sur le même réseau.",
      remoteStep2Title: "Ouvrez PCS5 sur Windows",
      remoteStep2Desc: "Saisissez l'IP affichée dans PCS5 Remote Play.",
      remoteStep3Title: "Manette Bluetooth ou TV",
      remoteStep3Desc: "Compatible DualSense, Xbox et télécommande TV.",
      secEngine: "MOTEUR PLAYSTATION 2 NATIF",
      secLibrary: "BIBLIOTHÈQUE",
      secLanguage: "LANGUE ET SYSTÈME",
      langTitle: "Langue de l'interface",
      libraryDesc: "Choisissez le dossier contenant vos jeux .ISO, .CHD, .CSO ou .BIN.",
      hintNav: "Naviguer",
      hintSelect: "Ouvrir / Jouer",
      hintTabs: "Onglets",
      hintBack: "Retour",
      foldersCount: (n) => `${n} dossier(s)`,
      gamesCount: (n) => `${n} jeu(x)`,
      toastScanned: (n) => `Bibliothèque mise à jour : ${n} jeu(x).`,
      toastEngineMissing: "Moteur PS2 manquant. Ouverture du téléchargement...",
      toastInvalidUrl: "Entrez l'IP du PC (ex: http://192.168.0.10:5175)."
    },
    "de-DE": {
      tabGames: "Spiele",
      tabRemote: "Remote Play",
      tabSettings: "Einstellungen",
      welcomeTitle: "Schnellstart • PCS5 Mobil & TV",
      welcomeSub: "Spiele PS2 nativ auf Android/TV Box oder streame PS2 & PS3 mit 60 FPS vom PC.",
      addFolderTitle: "Spieleordner hinzufügen",
      addFolderSub: "Wähle den Ordner mit deinen .ISO-, .CHD-, .CSO- oder .BIN-Spielen.",
      remoteTileTitle: "PCS5 Remote Play (PS2 & PS3)",
      remoteTileSub: "Streame PS2- und PS3-Spiele direkt vom Windows-PC über WLAN / LAN.",
      btnPlay: "▶ Jetzt spielen",
      btnAddFolder: "+ Ordner hinzufügen",
      btnRescan: "Aktualisieren",
      btnOpenRemote: "Remote Play öffnen",
      btnGetEngine: "PS2-Engine laden",
      btnRecheck: "Erneut prüfen",
      btnClearFolders: "Ordner leeren",
      btnConnectPc: "Mit PC verbinden",
      engineReady: "PS2-Engine bereit",
      engineMissing: "PS2-Engine installieren",
      remoteTitle: "PS2 & PS3 vom PC auf Handy oder TV Box spielen",
      remoteDesc: "Verbinde dich mit deinem PC mit PCS5 v2.0 im selben WLAN oder Radmin VPN.",
      remoteStep1Title: "Selbes Netzwerk / Radmin",
      remoteStep1Desc: "PC und Gerät im selben WLAN/LAN.",
      remoteStep2Title: "PCS5 auf Windows öffnen",
      remoteStep2Desc: "Gib die IP-Adresse aus PCS5 Remote Play ein.",
      remoteStep3Title: "Bluetooth-Controller & TV",
      remoteStep3Desc: "DualSense, Xbox, USB-Gamepads und TV-Fernbedienung.",
      secEngine: "NATIVE PLAYSTATION 2 ENGINE",
      secLibrary: "SPIELEBIBLIOTHEK",
      secLanguage: "SPRACHE & SYSTEM",
      langTitle: "Sprache der Oberfläche",
      libraryDesc: "Wähle den Ordner mit deinen .ISO-, .CHD-, .CSO- oder .BIN-Dateien.",
      hintNav: "Navigieren",
      hintSelect: "Starten",
      hintTabs: "Tabs",
      hintBack: "Zurück",
      foldersCount: (n) => `${n} Ordner`,
      gamesCount: (n) => `${n} Spiel(e)`,
      toastScanned: (n) => `Bibliothek aktualisiert: ${n} PS2-Spiel(e).`,
      toastEngineMissing: "PS2-Engine nicht installiert. Download wird geöffnet...",
      toastInvalidUrl: "PC-IP eingeben (z.B. http://192.168.0.10:5175)."
    },
    "it-IT": {
      tabGames: "Giochi",
      tabRemote: "Remote Play",
      tabSettings: "Impostazioni",
      welcomeTitle: "Avvio Rapido • PCS5 Mobile & TV",
      welcomeSub: "Gioca PS2 nativo su Android/TV Box o trasmetti PS2 e PS3 a 60 FPS dal tuo PC.",
      addFolderTitle: "Aggiungi Cartella Giochi",
      addFolderSub: "Seleziona la cartella con i tuoi file .ISO, .CHD, .CSO o .BIN.",
      remoteTileTitle: "PCS5 Remote Play (PS2 & PS3)",
      remoteTileSub: "Trasmetti PS2 e PS3 dal PC Windows su Wi-Fi / LAN.",
      btnPlay: "▶ Gioca Ora",
      btnAddFolder: "+ Aggiungi Cartella",
      btnRescan: "Aggiorna Giochi",
      btnOpenRemote: "Apri Remote Play",
      btnGetEngine: "Scarica Motore PS2",
      btnRecheck: "Ricontrolla",
      btnClearFolders: "Svuota Cartelle",
      btnConnectPc: "Connetti al PC",
      engineReady: "Motore PS2 Pronto",
      engineMissing: "Installa Motore PS2",
      remoteTitle: "Gioca PS2 e PS3 dal PC su Telefono o TV Box",
      remoteDesc: "Collegati al tuo PC con PCS5 v2.0 sulla stessa rete Wi-Fi o Radmin VPN.",
      remoteStep1Title: "Stessa Rete / Radmin VPN",
      remoteStep1Desc: "PC e dispositivo Android sulla stessa rete.",
      remoteStep2Title: "Apri PCS5 su Windows",
      remoteStep2Desc: "Inserisci l'IP mostrato in PCS5 Remote Play.",
      remoteStep3Title: "Controller Bluetooth / TV",
      remoteStep3Desc: "DualSense, Xbox, gamepad USB e telecomando TV.",
      secEngine: "MOTORE PLAYSTATION 2 NATIVO",
      secLibrary: "LIBRERIA GIOCHI",
      secLanguage: "LINGUA E SISTEMA",
      langTitle: "Lingua Interfaccia",
      libraryDesc: "Scegli la cartella con i tuoi file .ISO, .CHD, .CSO o .BIN.",
      hintNav: "Naviga",
      hintSelect: "Apri / Gioca",
      hintTabs: "Schede",
      hintBack: "Indietro",
      foldersCount: (n) => `${n} cartella/e`,
      gamesCount: (n) => `${n} gioco/hi`,
      toastScanned: (n) => `Libreria aggiornata: ${n} gioco/hi PS2.`,
      toastEngineMissing: "Motore PS2 non installato. Apertura download...",
      toastInvalidUrl: "Inserisci l'IP del PC (es: http://192.168.0.10:5175)."
    },
    "ja-JP": {
      tabGames: "ゲーム",
      tabRemote: "リモートプレイ",
      tabSettings: "設定",
      welcomeTitle: "クイックスタート • PCS5 モバイル & TV",
      welcomeSub: "Android/TV BoxでPS2をネイティブ起動、またはPCからPS2/PS3を60 FPSでリモートプレイ。",
      addFolderTitle: "ゲームフォルダを追加",
      addFolderSub: ".ISO / .CHD / .CSO / .BIN ゲームが入ったフォルダを選択します。",
      remoteTileTitle: "PCS5 リモートプレイ (PS2 & PS3)",
      remoteTileSub: "Windows PCのPS2・PS3ゲームをWi-Fi / LAN経由でストリーミング。",
      btnPlay: "▶ プレイ",
      btnAddFolder: "+ フォルダ追加",
      btnRescan: "再スキャン",
      btnOpenRemote: "リモートプレイを開く",
      btnGetEngine: "PS2エンジンを入手",
      btnRecheck: "再確認",
      btnClearFolders: "フォルダをクリア",
      btnConnectPc: "PCに接続",
      engineReady: "PS2エンジン準備完了",
      engineMissing: "PS2エンジンをインストール",
      remoteTitle: "PCのPS2・PS3をスマホやTV Boxでプレイ",
      remoteDesc: "同じWi-FiまたはRadmin VPN上のPCS5 v2.0搭載PCに接続して最大60 FPSでプレイ。",
      remoteStep1Title: "同じネットワーク / Radmin",
      remoteStep1Desc: "PCとAndroid端末を同じWi-Fi/LANに接続。",
      remoteStep2Title: "WindowsでPCS5を起動",
      remoteStep2Desc: "PC側のリモートプレイに表示されるIPを入力。",
      remoteStep3Title: "Bluetoothコントローラー対応",
      remoteStep3Desc: "DualSense、Xbox、USBパッド、TVリモコン対応。",
      secEngine: "ネイティブ PS2 エンジン",
      secLibrary: "ゲームライブラリ",
      secLanguage: "言語とシステム",
      langTitle: "インターフェース言語",
      libraryDesc: "本体・SDカード・USB内のゲームフォルダを選択します。",
      hintNav: "移動",
      hintSelect: "決定 / 起動",
      hintTabs: "タブ切替",
      hintBack: "戻る",
      foldersCount: (n) => `${n} フォルダ設定済み`,
      gamesCount: (n) => `${n} 本のゲーム`,
      toastScanned: (n) => `ライブラリ更新: ${n} 本のPS2ゲームを検出。`,
      toastEngineMissing: "PS2エンジン(NetherSX2)が未インストールです。",
      toastInvalidUrl: "PCのIPアドレスを入力してください (例: http://192.168.0.10:5175)。"
    }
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

  const state = {
    tab: "games",
    lang: "pt-BR",
    selectedIndex: 0,
    device: {
      version: "2.0.0",
      isTv: false,
      model: "Android Preview",
      manufacturer: "PCS5",
      sdkInt: 35,
      engine: { installed: true, name: "PCS5 PS2 (PCSX2 ARM64 • Vulkan)", packageName: "com.silxyst.pcs5", biosReady: false, biosName: "" },
      folders: [],
      remotePlayUrl: ""
    },
    games: [],
    tiles: []
  };

  function t(key) {
    const pack = I18N[state.lang] || I18N["pt-BR"];
    return pack[key] !== undefined ? pack[key] : I18N["pt-BR"][key] || key;
  }

  function escapeHtml(str) {
    return String(str || "")
      .replace(/&/g, "&amp;")
      .replace(/</g, "&lt;")
      .replace(/>/g, "&gt;")
      .replace(/"/g, "&quot;")
      .replace(/'/g, "&#39;");
  }

  function formatSize(bytes) {
    const n = Number(bytes) || 0;
    if (n <= 0) return "";
    if (n >= 1024 * 1024 * 1024) return `${(n / (1024 * 1024 * 1024)).toFixed(2)} GB`;
    return `${(n / (1024 * 1024)).toFixed(0)} MB`;
  }

  let toastTimer = null;
  function showToast(msg) {
    const el = document.getElementById("toast");
    if (!el) return;
    el.textContent = msg;
    el.classList.add("show");
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => el.classList.remove("show"), 3200);
  }

  function updateClock() {
    const now = new Date();
    const hh = String(now.getHours()).padStart(2, "0");
    const mm = String(now.getMinutes()).padStart(2, "0");
    const el = document.getElementById("clock");
    if (el) el.textContent = `${hh}:${mm}`;
  }

  function loadDeviceState() {
    if (BRIDGE && typeof BRIDGE.getDeviceInfo === "function") {
      try {
        state.device = JSON.parse(BRIDGE.getDeviceInfo());
        if (state.device.lang && I18N[state.device.lang]) {
          state.lang = state.device.lang;
        }
      } catch (_) {}
    }
    if (BRIDGE && typeof BRIDGE.getCachedGames === "function") {
      try {
        const cached = JSON.parse(BRIDGE.getCachedGames());
        if (Array.isArray(cached)) state.games = cached;
      } catch (_) {}
    }

    const remoteInput = document.getElementById("remote-url-input");
    if (remoteInput && state.device.remotePlayUrl) {
      remoteInput.value = state.device.remotePlayUrl;
    }
  }

  function buildTiles() {
    const list = [
      {
        type: "welcome",
        id: "__welcome",
        icon: "🎮",
        label: "PCS5",
        title: t("welcomeTitle"),
        subtitle: t("welcomeSub")
      }
    ];

    for (const g of state.games) {
      list.push({
        type: "game",
        id: g.id,
        title: g.title,
        fileName: g.fileName,
        uri: g.uri,
        ext: g.ext || "ISO",
        sizeBytes: g.sizeBytes || 0,
        serial: g.serial || "",
        coverUrl: g.coverUrl || "",
        platform: g.platform || "PS2"
      });
    }

    list.push({
      type: "add_folder",
      id: "__add_folder",
      icon: "📁",
      label: t("btnAddFolder"),
      title: t("addFolderTitle"),
      subtitle: t("addFolderSub")
    });

    list.push({
      type: "remote",
      id: "__remote",
      icon: "📡",
      label: "Remote Play",
      title: t("remoteTileTitle"),
      subtitle: t("remoteTileSub")
    });

    state.tiles = list;
    if (state.selectedIndex >= state.tiles.length) {
      state.selectedIndex = Math.max(0, state.tiles.length - 1);
    }
  }

  function renderCarousel() {
    const container = document.getElementById("game-carousel");
    if (!container) return;

    container.innerHTML = state.tiles
      .map((tile, idx) => {
        const selected = idx === state.selectedIndex ? " selected" : "";
        if (tile.type === "game") {
          const coverHtml = tile.coverUrl
            ? `<img class="tile-cover" src="${escapeHtml(tile.coverUrl)}" alt="${escapeHtml(tile.title)}" onerror="this.style.display='none'; this.nextElementSibling.style.display='flex';" />
               <div style="display:none;flex-direction:column;align-items:center;justify-content:center;padding:8px;">
                 <div class="tile-icon">💿</div>
                 <div class="tile-label">${escapeHtml(tile.title)}</div>
               </div>`
            : `<div class="tile-icon">💿</div><div class="tile-label">${escapeHtml(tile.title)}</div>`;
          return `
            <button class="tile${selected}" data-idx="${idx}" type="button">
              <span class="tile-badge">${escapeHtml(tile.platform)}</span>
              ${coverHtml}
            </button>
          `;
        }
        return `
          <button class="tile${selected}" data-idx="${idx}" type="button">
            <div class="tile-icon">${tile.icon}</div>
            <div class="tile-label">${escapeHtml(tile.label)}</div>
          </button>
        `;
      })
      .join("");

    container.querySelectorAll(".tile").forEach((btn) => {
      btn.addEventListener("click", () => {
        const idx = Number(btn.getAttribute("data-idx"));
        if (idx === state.selectedIndex) {
          activateSelectedTile();
        } else {
          state.selectedIndex = idx;
          renderCarousel();
          renderHero();
        }
      });
    });

    const activeEl = container.querySelector(".tile.selected");
    if (activeEl && activeEl.scrollIntoView) {
      activeEl.scrollIntoView({ behavior: "smooth", inline: "center", block: "nearest" });
    }
  }

  function renderHero() {
    const tile = state.tiles[state.selectedIndex];
    if (!tile) return;

    const backdrop = document.getElementById("hero-backdrop");
    const badgesEl = document.getElementById("hero-badges");
    const titleEl = document.getElementById("hero-title");
    const subEl = document.getElementById("hero-subtitle");
    const actionsEl = document.getElementById("hero-actions");
    const cardsEl = document.getElementById("hero-cards");

    if (tile.type === "game" && tile.coverUrl) {
      backdrop.style.backgroundImage = `url("${tile.coverUrl}")`;
      backdrop.classList.add("visible");
    } else {
      backdrop.classList.remove("visible");
    }

    const engineOk = !!(state.device.engine && state.device.engine.installed);
    const engineName = (state.device.engine && state.device.engine.name) || "PCS5 PS2 Embutido";

    if (tile.type === "game") {
      const sizeStr = formatSize(tile.sizeBytes);
      badgesEl.innerHTML = [
        `<span class="badge-chip accent">PlayStation 2</span>`,
        `<span class="badge-chip">${escapeHtml(tile.ext)}</span>`,
        tile.serial ? `<span class="badge-chip">${escapeHtml(tile.serial)}</span>` : "",
        sizeStr ? `<span class="badge-chip">${escapeHtml(sizeStr)}</span>` : ""
      ].join("");

      titleEl.textContent = tile.title;
      subEl.textContent = tile.fileName;
      actionsEl.innerHTML = `
        <button class="ps5-btn primary" id="hero-primary-btn">${escapeHtml(t("btnPlay"))}</button>
        <button class="ps5-btn secondary" id="hero-secondary-btn">${escapeHtml(t("btnRescan"))}</button>
      `;
      document.getElementById("hero-primary-btn").onclick = () => launchSelectedGame(tile);
      document.getElementById("hero-secondary-btn").onclick = () => rescanGames();
    } else if (tile.type === "add_folder") {
      badgesEl.innerHTML = `<span class="badge-chip accent">SAF • Storage / SD / USB</span>`;
      titleEl.textContent = tile.title;
      subEl.textContent = tile.subtitle;
      actionsEl.innerHTML = `
        <button class="ps5-btn primary" id="hero-primary-btn">${escapeHtml(t("btnAddFolder"))}</button>
        <button class="ps5-btn secondary" id="hero-secondary-btn">${escapeHtml(t("btnRescan"))}</button>
      `;
      document.getElementById("hero-primary-btn").onclick = () => pickFolder();
      document.getElementById("hero-secondary-btn").onclick = () => rescanGames();
    } else if (tile.type === "remote") {
      badgesEl.innerHTML = `<span class="badge-chip accent">PS2 & PS3 • 60 FPS</span><span class="badge-chip">Wi-Fi / Radmin VPN</span>`;
      titleEl.textContent = tile.title;
      subEl.textContent = tile.subtitle;
      actionsEl.innerHTML = `
        <button class="ps5-btn primary" id="hero-primary-btn">${escapeHtml(t("btnOpenRemote"))}</button>
      `;
      document.getElementById("hero-primary-btn").onclick = () => switchTab("remote");
    } else {
      badgesEl.innerHTML = `
        <span class="badge-chip accent">PCS5 v2.0.0</span>
        <span class="badge-chip">${state.device.isTv ? "📺 Android TV / TV Box" : "📱 Android Mobile"}</span>
        <span class="badge-chip">${escapeHtml(t("gamesCount")(state.games.length))}</span>
      `;
      titleEl.textContent = tile.title;
      subEl.textContent = tile.subtitle;
      const biosReady = !!(state.device.engine && state.device.engine.biosReady);
      actionsEl.innerHTML = `
        <button class="ps5-btn primary" id="hero-primary-btn">${escapeHtml(biosReady ? t("btnAddFolder") : t("btnImportBios"))}</button>
        <button class="ps5-btn secondary" id="hero-secondary-btn">${escapeHtml(biosReady ? t("btnImportBios") : t("btnAddFolder"))}</button>
      `;
      document.getElementById("hero-primary-btn").onclick = () => (biosReady ? pickFolder() : pickBios());
      document.getElementById("hero-secondary-btn").onclick = () => (biosReady ? pickBios() : pickFolder());
    }

    const biosOk = !!(state.device.engine && state.device.engine.biosReady);
    const biosName = (state.device.engine && state.device.engine.biosName) || "";
    cardsEl.innerHTML = `
      <div class="mini-card">
        <div class="mini-card-kicker">BIOS PS2 • PCSX2 ARM64</div>
        <div class="mini-card-val">${biosOk ? "✅ " + escapeHtml(biosName || t("biosReady")) : "⚠️ " + escapeHtml(t("biosMissing"))}</div>
        <div class="mini-card-sub">${engineOk ? escapeHtml(engineName) : escapeHtml(t("engineMissing"))}</div>
      </div>
      <div class="mini-card">
        <div class="mini-card-kicker">LIBRARY</div>
        <div class="mini-card-val">${escapeHtml(t("gamesCount")(state.games.length))}</div>
        <div class="mini-card-sub">${escapeHtml(t("foldersCount")((state.device.folders || []).length))}</div>
      </div>
    `;
  }

  function renderStatusPills() {
    const devPill = document.getElementById("device-pill");
    if (devPill) {
      devPill.textContent = state.device.isTv ? "📺 TV Box" : "📱 Android";
    }

    const engineOk = !!(state.device.engine && state.device.engine.installed);
    const biosOk = !!(state.device.engine && state.device.engine.biosReady);
    const engineName = (state.device.engine && state.device.engine.name) || "PCS5 PS2 (PCSX2 ARM64 • Vulkan)";
    const engPill = document.getElementById("engine-pill");
    if (engPill) {
      engPill.textContent = engineOk && biosOk ? "● PS2 Vulkan + BIOS" : (engineOk ? "● Falta BIOS PS2" : `● ${t("engineMissing")}`);
      engPill.classList.toggle("ok", engineOk && biosOk);
      engPill.classList.toggle("missing", !(engineOk && biosOk));
    }

    const setEngName = document.getElementById("settings-engine-name");
    if (setEngName) {
      setEngName.textContent = engineOk ? `✅ ${engineName} (${t("engineReady")})` : `⚠️ ${t("engineMissing")}`;
    }

    const setFolders = document.getElementById("settings-folders-count");
    if (setFolders) {
      setFolders.textContent = `${t("foldersCount")((state.device.folders || []).length)} • ${t("gamesCount")(state.games.length)}`;
    }

    const meta = document.getElementById("device-meta");
    if (meta) {
      meta.textContent = `PCS5 v${state.device.version} • ${state.device.manufacturer} ${state.device.model} • Android API ${state.device.sdkInt}`;
    }
  }

  function renderLangPills() {
    const wrap = document.getElementById("lang-pills");
    if (!wrap) return;
    wrap.innerHTML = Object.keys(LANG_LABELS)
      .map(
        (code) =>
          `<button class="lang-pill${code === state.lang ? " active" : ""}" data-lang="${code}" type="button">${LANG_LABELS[code]}</button>`
      )
      .join("");

    wrap.querySelectorAll(".lang-pill").forEach((btn) => {
      btn.addEventListener("click", () => {
        const code = btn.getAttribute("data-lang");
        if (!code || !I18N[code]) return;
        state.lang = code;
        if (BRIDGE && BRIDGE.saveLanguage) BRIDGE.saveLanguage(code);
        applyTranslations();
        renderAll();
      });
    });
  }

  function applyTranslations() {
    document.querySelectorAll("[data-i18n]").forEach((el) => {
      const key = el.getAttribute("data-i18n");
      const val = t(key);
      if (typeof val === "string") el.textContent = val;
    });
  }

  function renderAll() {
    buildTiles();
    renderStatusPills();
    renderCarousel();
    renderHero();
    renderLangPills();
  }

  function switchTab(tabName) {
    state.tab = tabName;
    document.querySelectorAll(".tab-btn").forEach((b) => {
      b.classList.toggle("active", b.getAttribute("data-tab") === tabName);
    });
    document.querySelectorAll(".view").forEach((v) => {
      v.classList.toggle("active", v.id === `view-${tabName}`);
    });
  }

  function pickBios() {
    if (BRIDGE && BRIDGE.pickBiosFile) {
      BRIDGE.pickBiosFile();
    } else {
      showToast("Importação de BIOS disponível no Android APK.");
    }
  }

  function pickFolder() {
    if (BRIDGE && BRIDGE.pickGamesFolder) {
      BRIDGE.pickGamesFolder();
    } else {
      showToast("SAF folder picker disponível no Android APK.");
    }
  }

  function rescanGames() {
    if (BRIDGE && BRIDGE.rescanGames) {
      BRIDGE.rescanGames();
    } else {
      showToast(t("toastScanned")(state.games.length));
    }
  }

  function launchSelectedGame(tile) {
    if (!tile || tile.type !== "game") return;
    if (!BRIDGE || !BRIDGE.launchGame) {
      showToast(`Iniciando ${tile.title}...`);
      return;
    }
    try {
      const res = JSON.parse(
        BRIDGE.launchGame(tile.uri, tile.title || "PlayStation 2", tile.fileName || "game.iso", tile.id || "default")
      );
      if (!res.ok) {
        showToast(res.message || "Erro ao iniciar jogo no motor PS2 embutido.");
        if (res.error === "BIOS_MISSING") {
          pickBios();
        }
      }
    } catch (err) {
      showToast("Erro ao comunicar com o motor PS2 embutido.");
    }
  }

  function activateSelectedTile() {
    const tile = state.tiles[state.selectedIndex];
    if (!tile) return;
    if (tile.type === "game") {
      launchSelectedGame(tile);
    } else if (tile.type === "add_folder" || tile.type === "welcome") {
      pickFolder();
    } else if (tile.type === "remote") {
      switchTab("remote");
    }
  }

  function connectRemotePlay() {
    const input = document.getElementById("remote-url-input");
    let raw = (input ? input.value : "").trim();
    if (!raw) {
      showToast(t("toastInvalidUrl"));
      return;
    }
    if (!/^https?:\/\//i.test(raw)) {
      raw = `http://${raw}`;
    }
    if (BRIDGE && BRIDGE.saveRemotePlayUrl) {
      BRIDGE.saveRemotePlayUrl(raw);
    }
    window.location.href = raw;
  }

  function handleNavKey(key) {
    const tabs = ["games", "remote", "settings"];
    if (key === "KeyQ") {
      const next = (tabs.indexOf(state.tab) + tabs.length - 1) % tabs.length;
      switchTab(tabs[next]);
      return;
    }
    if (key === "KeyE" || key === "Tab") {
      const next = (tabs.indexOf(state.tab) + 1) % tabs.length;
      switchTab(tabs[next]);
      return;
    }
    if (key === "Escape") {
      if (state.tab !== "games") {
        switchTab("games");
      }
      return;
    }

    if (state.tab === "games") {
      if (key === "ArrowLeft") {
        state.selectedIndex = Math.max(0, state.selectedIndex - 1);
        renderCarousel();
        renderHero();
      } else if (key === "ArrowRight") {
        state.selectedIndex = Math.min(state.tiles.length - 1, state.selectedIndex + 1);
        renderCarousel();
        renderHero();
      } else if (key === "Enter") {
        activateSelectedTile();
      }
    }
  }

  // Native callbacks from MainActivity.kt
  window.onPcs5NativeKey = function (key) {
    handleNavKey(key);
  };

  window.onPcs5BiosImported = function (name) {
    loadDeviceState();
    renderAll();
    if (name) {
      showToast(`✅ BIOS PS2 importada: ${name}`);
    } else {
      showToast("Arquivo de BIOS inválido (selecione um .bin de 4 MB).");
    }
  };

  window.onPcs5FolderPicked = function (uri) {
    if (!uri) return;
    loadDeviceState();
    renderStatusPills();
  };

  window.onPcs5GamesScanned = function (games) {
    if (Array.isArray(games)) {
      state.games = games;
    }
    loadDeviceState();
    renderAll();
    showToast(t("toastScanned")(state.games.length));
  };

  // Keyboard + Bluetooth Gamepad polling
  window.addEventListener("keydown", (e) => {
    const tag = (document.activeElement && document.activeElement.tagName) || "";
    if ((tag === "INPUT" || tag === "TEXTAREA") && e.key !== "Escape") return;
    if (["ArrowLeft", "ArrowRight", "ArrowUp", "ArrowDown", "Enter", "Escape", "Tab"].includes(e.key)) {
      e.preventDefault();
      handleNavKey(e.key);
    } else if (e.code === "KeyQ" || e.code === "KeyE") {
      handleNavKey(e.code);
    }
  });

  let lastPadTime = 0;
  function pollGamepad() {
    const pads = navigator.getGamepads ? navigator.getGamepads() : [];
    const now = performance.now();
    if (now - lastPadTime > 170) {
      for (const pad of pads) {
        if (!pad) continue;
        const axX = pad.axes[0] || 0;
        if (pad.buttons[14]?.pressed || axX < -0.55) {
          handleNavKey("ArrowLeft");
          lastPadTime = now;
          break;
        }
        if (pad.buttons[15]?.pressed || axX > 0.55) {
          handleNavKey("ArrowRight");
          lastPadTime = now;
          break;
        }
        if (pad.buttons[0]?.pressed) {
          handleNavKey("Enter");
          lastPadTime = now + 90;
          break;
        }
        if (pad.buttons[1]?.pressed) {
          handleNavKey("Escape");
          lastPadTime = now + 90;
          break;
        }
        if (pad.buttons[4]?.pressed) {
          handleNavKey("KeyQ");
          lastPadTime = now + 90;
          break;
        }
        if (pad.buttons[5]?.pressed) {
          handleNavKey("KeyE");
          lastPadTime = now + 90;
          break;
        }
      }
    }
    requestAnimationFrame(pollGamepad);
  }

  function wireEvents() {
    document.querySelectorAll(".tab-btn").forEach((btn) => {
      btn.addEventListener("click", () => switchTab(btn.getAttribute("data-tab")));
    });

    document.getElementById("btn-remote-connect").addEventListener("click", connectRemotePlay);
    document.getElementById("btn-pick-folder-settings").addEventListener("click", pickFolder);
    document.getElementById("btn-rescan-settings").addEventListener("click", rescanGames);
    document.getElementById("btn-clear-folders").addEventListener("click", () => {
      if (BRIDGE && BRIDGE.clearFolders) BRIDGE.clearFolders();
      state.games = [];
      state.device.folders = [];
      renderAll();
    });
    const btnBios = document.getElementById("btn-import-bios-settings");
    if (btnBios) {
      btnBios.addEventListener("click", pickBios);
    }
    const btnRecheck = document.getElementById("btn-recheck-engine");
    if (btnRecheck) {
      btnRecheck.addEventListener("click", () => {
        loadDeviceState();
        renderAll();
        showToast(
          state.device.engine?.installed ? `✅ ${state.device.engine.name}` : t("engineMissing")
        );
      });
    }
  }

  function boot() {
    loadDeviceState();
    applyTranslations();
    wireEvents();
    renderAll();
    updateClock();
    setInterval(updateClock, 15000);
    requestAnimationFrame(pollGamepad);

    // Refresh game list in background if folders exist
    if (BRIDGE && BRIDGE.rescanGames && (state.device.folders || []).length > 0) {
      BRIDGE.rescanGames();
    }
  }

  document.addEventListener("DOMContentLoaded", boot);
})();
