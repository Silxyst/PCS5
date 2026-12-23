// language: JavaScript, file: web-ps5-ui/public/i18n.js, target: PCS5 Console OS Full 7-Language Live i18n Engine (QA-Hardened)
(() => {
  const LANGS = {
    'pt-BR': '🇧🇷 Português (Brasil)',
    'en-US': '🇺🇸 English (US)',
    'es-ES': '🇪🇸 Español',
    'fr-FR': '🇫🇷 Français',
    'de-DE': '🇩🇪 Deutsch',
    'it-IT': '🇮🇹 Italiano',
    'ja-JP': '🇯🇵 日本語',
  };

  // Match ONLY real leading icon/emoji/symbol prefixes followed by whitespace (never strips (, ", ., —)
  const PREFIX_RE = /^([\p{Extended_Pictographic}\p{So}\u2600-\u27BF◆▶▸►●○◎★☆✦⚡⚠✓✕•+↻⬇⏳\uFE0F\u200D]+\s+)(.+)$/u;

  // Dynamic template translators for runtime strings with live numbers, IPs, versions, or titles
  const DYNAMIC_RULES = [
    { re: /^(\d+)%\s+Pronto$/i, tr: { 'en-US': '$1% Ready', 'es-ES': '$1% Listo', 'fr-FR': '$1% Prêt', 'de-DE': '$1% Bereit', 'it-IT': '$1% Pronto', 'ja-JP': '$1% 準備完了' } },
    { re: /^Total:\s*(\d+)$/i, tr: { 'en-US': 'Total: $1', 'es-ES': 'Total: $1', 'fr-FR': 'Total : $1', 'de-DE': 'Gesamt: $1', 'it-IT': 'Totale: $1', 'ja-JP': '合計: $1' } },
    { re: /^Válida\s*•\s*(.+)$/i, tr: { 'en-US': 'Valid • $1', 'es-ES': 'Válida • $1', 'fr-FR': 'Valide • $1', 'de-DE': 'Gültig • $1', 'it-IT': 'Valido • $1', 'ja-JP': '有効 • $1' } },
    { re: /^Conectado como\s+(.+)$/i, tr: { 'en-US': 'Signed in as $1', 'es-ES': 'Conectado como $1', 'fr-FR': 'Connecté en tant que $1', 'de-DE': 'Angemeldet als $1', 'it-IT': 'Connesso come $1', 'ja-JP': '$1 としてログイン中' } },
    { re: /^(\d+)\s+jogo\(s\)\s+prontos$/i, tr: { 'en-US': '$1 game(s) ready', 'es-ES': '$1 juego(s) listos', 'fr-FR': '$1 jeu(x) prêts', 'de-DE': '$1 Spiel(e) bereit', 'it-IT': '$1 gioco/i pronti', 'ja-JP': '$1 本のゲーム準備完了' } },
    { re: /^BIOS PS2 pronta\s*\((\d+)\)$/i, tr: { 'en-US': 'PS2 BIOS ready ($1)', 'es-ES': 'BIOS PS2 lista ($1)', 'fr-FR': 'BIOS PS2 prêt ($1)', 'de-DE': 'PS2-BIOS bereit ($1)', 'it-IT': 'BIOS PS2 pronto ($1)', 'ja-JP': 'PS2 BIOS 準備完了 ($1)' } },
    { re: /^LAN Radmin\s*\(([^)]+)\)$/i, tr: { 'en-US': 'Radmin LAN ($1)', 'es-ES': 'LAN Radmin ($1)', 'fr-FR': 'LAN Radmin ($1)', 'de-DE': 'Radmin-LAN ($1)', 'it-IT': 'LAN Radmin ($1)', 'ja-JP': 'Radmin LAN ($1)' } },
    { re: /^Radmin VPN Conectado\s*•\s*IP\s*(.+)$/i, tr: { 'en-US': 'Radmin VPN Connected • IP $1', 'es-ES': 'Radmin VPN Conectado • IP $1', 'fr-FR': 'Radmin VPN Connecté • IP $1', 'de-DE': 'Radmin VPN Verbunden • IP $1', 'it-IT': 'Radmin VPN Connesso • IP $1', 'ja-JP': 'Radmin VPN 接続済み • IP $1' } },
    { re: /^LAN Ativa\s*•\s*(.+)$/i, tr: { 'en-US': 'LAN Active • $1', 'es-ES': 'LAN Activa • $1', 'fr-FR': 'LAN Active • $1', 'de-DE': 'LAN Aktiv • $1', 'it-IT': 'LAN Attiva • $1', 'ja-JP': 'LAN 有効 • $1' } },
    { re: /^([\d,\.]+)\s+GB livres$/i, tr: { 'en-US': '$1 GB free', 'es-ES': '$1 GB libres', 'fr-FR': '$1 Go libres', 'de-DE': '$1 GB frei', 'it-IT': '$1 GB liberi', 'ja-JP': '空き容量 $1 GB' } },
    { re: /^Efeitos UI:\s*(ON|OFF)$/i, tr: { 'en-US': 'UI SFX: $1', 'es-ES': 'Efectos UI: $1', 'fr-FR': 'Effets UI : $1', 'de-DE': 'UI-Sound: $1', 'it-IT': 'Effetti UI: $1', 'ja-JP': 'UI効果音: $1' } },
    { re: /^Música Ambiente:\s*(ON|OFF)$/i, tr: { 'en-US': 'Ambient Music: $1', 'es-ES': 'Música Ambiente: $1', 'fr-FR': 'Musique Ambiante : $1', 'de-DE': 'Hintergrundmusik: $1', 'it-IT': 'Musica Ambiente: $1', 'ja-JP': 'BGM: $1' } },
    { re: /^Opções\s*•\s*(.+)$/i, tr: { 'en-US': 'Options • $1', 'es-ES': 'Opciones • $1', 'fr-FR': 'Options • $1', 'de-DE': 'Optionen • $1', 'it-IT': 'Opzioni • $1', 'ja-JP': '設定 • $1' } },
    { re: /^Troféus\s*•\s*(.+)$/i, tr: { 'en-US': 'Trophies • $1', 'es-ES': 'Trofeos • $1', 'fr-FR': 'Trophées • $1', 'de-DE': 'Trophäen • $1', 'it-IT': 'Trofei • $1', 'ja-JP': 'トロフィー • $1' } },
    { re: /^(\d+)\s+de\s+(\d+)\s+troféus desbloqueados$/i, tr: { 'en-US': '$1 of $2 trophies unlocked', 'es-ES': '$1 de $2 trofeos desbloqueados', 'fr-FR': '$1 sur $2 trophées débloqués', 'de-DE': '$1 von $2 Trophäen freigeschaltet', 'it-IT': '$1 di $2 trofei sbloccati', 'ja-JP': '$2個中 $1個のトロフィーを獲得' } },
    { re: /^(\d+)\s+controle\(s\)$/i, tr: { 'en-US': '$1 controller(s)', 'es-ES': '$1 mando(s)', 'fr-FR': '$1 manette(s)', 'de-DE': '$1 Controller', 'it-IT': '$1 controller', 'ja-JP': 'コントローラー $1台' } },
    { re: /^(\d+)\s+controle\(s\)\s+pronto\(s\):\s*(.+)$/i, tr: { 'en-US': '$1 controller(s) ready: $2', 'es-ES': '$1 mando(s) listos: $2', 'fr-FR': '$1 manette(s) prêtes : $2', 'de-DE': '$1 Controller bereit: $2', 'it-IT': '$1 controller pronti: $2', 'ja-JP': 'コントローラー $1台準備完了: $2' } },
    { re: /^Saves dentro de\s+(.+)$/i, tr: { 'en-US': 'Saves inside $1', 'es-ES': 'Partidas en $1', 'fr-FR': 'Sauvegardes dans $1', 'de-DE': 'Spielstände in $1', 'it-IT': 'Salvataggi in $1', 'ja-JP': '$1 内のセーブデータ' } },
    { re: /^Controle:\s*Teclado\s*\/\s*Mouse$/i, tr: { 'en-US': 'Input: Keyboard / Mouse', 'es-ES': 'Control: Teclado / Ratón', 'fr-FR': 'Entrée : Clavier / Souris', 'de-DE': 'Eingabe: Tastatur / Maus', 'it-IT': 'Input: Tastiera / Mouse', 'ja-JP': '入力: キーボード / マウス' } },
    { re: /^Controle:\s*(.+)$/i, tr: { 'en-US': 'Controller: $1', 'es-ES': 'Mando: $1', 'fr-FR': 'Manette : $1', 'de-DE': 'Controller: $1', 'it-IT': 'Controller: $1', 'ja-JP': 'コントローラー: $1' } },
    { re: /^Versão atual:\s*PCS5 v([^\s]+)\s*—.+$/i, tr: { 'en-US': 'Current version: PCS5 v$1 — automatically checks, downloads and installs updates.', 'es-ES': 'Versión actual: PCS5 v$1 — busca, descarga e instala actualizaciones automáticamente.', 'fr-FR': 'Version actuelle : PCS5 v$1 — vérifie, télécharge et installe automatiquement.', 'de-DE': 'Aktuelle Version: PCS5 v$1 — prüft, lädt und installiert Updates automatisch.', 'it-IT': 'Versione attuale: PCS5 v$1 — controlla, scarica e installa aggiornamenti in automatico.', 'ja-JP': '現在のバージョン: PCS5 v$1 — 更新を自動で検出・ダウンロード・インストールします。' } },
    { re: /^Software do Sistema atualizado \(PCS5 v([^)]+)\)\.?$/i, tr: { 'en-US': 'System Software up to date (PCS5 v$1).', 'es-ES': 'Software del Sistema actualizado (PCS5 v$1).', 'fr-FR': 'Logiciel Système à jour (PCS5 v$1).', 'de-DE': 'Systemsoftware aktuell (PCS5 v$1).', 'it-IT': 'Software di Sistema aggiornato (PCS5 v$1).', 'ja-JP': 'システムソフトウェアは最新です (PCS5 v$1)。' } },
    { re: /^Nova versão disponível:\s*PCS5 v([^\s]+)\s*\(atual:\s*v([^)]+)\)$/i, tr: { 'en-US': 'New version available: PCS5 v$1 (current: v$2)', 'es-ES': 'Nueva versión disponible: PCS5 v$1 (actual: v$2)', 'fr-FR': 'Nouvelle version disponible : PCS5 v$1 (actuelle : v$2)', 'de-DE': 'Neue Version verfügbar: PCS5 v$1 (aktuell: v$2)', 'it-IT': 'Nuova versione disponibile: PCS5 v$1 (attuale: v$2)', 'ja-JP': '新バージョン利用可能: PCS5 v$1（現在: v$2）' } },
    { re: /^PCS5 v([^\s]+)\s+baixado e pronto para instalar automaticamente!?$/i, tr: { 'en-US': 'PCS5 v$1 downloaded and ready for automatic install!', 'es-ES': '¡PCS5 v$1 descargado y listo para instalar automáticamente!', 'fr-FR': 'PCS5 v$1 téléchargé et prêt pour installation automatique !', 'de-DE': 'PCS5 v$1 heruntergeladen und bereit zur Installation!', 'it-IT': 'PCS5 v$1 scaricato e pronto per l\'installazione automatica!', 'ja-JP': 'PCS5 v$1 ダウンロード完了・自動インストール準備完了！' } },
    { re: /^PCS5 v([^\s]+)\s+pronto\s*•\s*Clique para atualizar$/i, tr: { 'en-US': 'PCS5 v$1 ready • Click to update', 'es-ES': 'PCS5 v$1 listo • Clic para actualizar', 'fr-FR': 'PCS5 v$1 prêt • Cliquez pour mettre à jour', 'de-DE': 'PCS5 v$1 bereit • Klicken zum Aktualisieren', 'it-IT': 'PCS5 v$1 pronto • Clicca per aggiornare', 'ja-JP': 'PCS5 v$1 準備完了 • クリックして更新' } },
    { re: /^PCS5 v([^\s]+)\s+Pronto para Instalar$/i, tr: { 'en-US': 'PCS5 v$1 Ready to Install', 'es-ES': 'PCS5 v$1 Listo para Instalar', 'fr-FR': 'PCS5 v$1 Prêt à Installer', 'de-DE': 'PCS5 v$1 Bereit zur Installation', 'it-IT': 'PCS5 v$1 Pronto per l\'Installazione', 'ja-JP': 'PCS5 v$1 インストール準備完了' } },
    { re: /^Baixando PCS5 v([^\s]+)\s*•\s*(\d+)%$/i, tr: { 'en-US': 'Downloading PCS5 v$1 • $2%', 'es-ES': 'Descargando PCS5 v$1 • $2%', 'fr-FR': 'Téléchargement PCS5 v$1 • $2%', 'de-DE': 'Lade PCS5 v$1 • $2%', 'it-IT': 'Download PCS5 v$1 • $2%', 'ja-JP': 'PCS5 v$1 ダウンロード中 • $2%' } },
    { re: /^Baixando Software do Sistema PCS5 v([^\s.]+(?:\.[^\s.]+)*)\.\.\.$/i, tr: { 'en-US': 'Downloading PCS5 System Software v$1...', 'es-ES': 'Descargando Software del Sistema PCS5 v$1...', 'fr-FR': 'Téléchargement du Système PCS5 v$1...', 'de-DE': 'Lade PCS5 Systemsoftware v$1...', 'it-IT': 'Download Software di Sistema PCS5 v$1...', 'ja-JP': 'PCS5 システムソフトウェア v$1 をダウンロード中...' } },
    { re: /^Verificando PCS5 v([^\s.]+(?:\.[^\s.]+)*)\.\.\.$/i, tr: { 'en-US': 'Verifying PCS5 v$1...', 'es-ES': 'Verificando PCS5 v$1...', 'fr-FR': 'Vérification de PCS5 v$1...', 'de-DE': 'Prüfe PCS5 v$1...', 'it-IT': 'Verifica PCS5 v$1...', 'ja-JP': 'PCS5 v$1 を検証中...' } },
    { re: /^Nova atualização:\s*PCS5 v(.+)$/i, tr: { 'en-US': 'New update: PCS5 v$1', 'es-ES': 'Nueva actualización: PCS5 v$1', 'fr-FR': 'Nouvelle mise à jour : PCS5 v$1', 'de-DE': 'Neues Update: PCS5 v$1', 'it-IT': 'Nuovo aggiornamento: PCS5 v$1', 'ja-JP': '新しいアップデート: PCS5 v$1' } },
    { re: /^Reiniciando o console para instalar(?: PCS5 v([^\s]+))? automaticamente em (\d+)s\.\.\.$/i, tr: { 'en-US': 'Restarting console to install automatically in $2s...', 'es-ES': 'Reiniciando la consola para instalar automáticamente en $2s...', 'fr-FR': 'Redémarrage automatique pour installation dans $2s...', 'de-DE': 'Automatischer Neustart zur Installation in $2s...', 'it-IT': 'Riavvio automatico per installare tra $2s...', 'ja-JP': '$2秒後に自動で再起動してインストールします...' } },
    { re: /^Baixar e Instalar v(.+)$/i, tr: { 'en-US': 'Download & Install v$1', 'es-ES': 'Descargar e Instalar v$1', 'fr-FR': 'Télécharger & Installer v$1', 'de-DE': 'Laden & Installieren v$1', 'it-IT': 'Scarica e Installa v$1', 'ja-JP': 'v$1 をダウンロード＆インストール' } },
    { re: /^Reiniciar e Instalar v(.+)$/i, tr: { 'en-US': 'Restart & Install v$1', 'es-ES': 'Reiniciar e Instalar v$1', 'fr-FR': 'Redémarrer & Installer v$1', 'de-DE': 'Neustarten & Installieren v$1', 'it-IT': 'Riavvia e Installa v$1', 'ja-JP': '再起動して v$1 をインストール' } },
    { re: /^PCS5 v([^\s]+)\s+Atualizado$/i, tr: { 'en-US': 'PCS5 v$1 Up to Date', 'es-ES': 'PCS5 v$1 Actualizado', 'fr-FR': 'PCS5 v$1 à Jour', 'de-DE': 'PCS5 v$1 Aktuell', 'it-IT': 'PCS5 v$1 Aggiornato', 'ja-JP': 'PCS5 v$1 最新バージョン' } },
    { re: /^Download verificado \((.+)\)\s*—\s*pronto para reiniciar$/i, tr: { 'en-US': 'Verified download ($1) — ready to restart', 'es-ES': 'Descarga verificada ($1) — listo para reiniciar', 'fr-FR': 'Téléchargement vérifié ($1) — prêt à redémarrer', 'de-DE': 'Download geprüft ($1) — bereit zum Neustart', 'it-IT': 'Download verificato ($1) — pronto al riavvio', 'ja-JP': '検証済みダウンロード ($1) — 再起動の準備完了' } },
    { re: /^Software do Sistema atualizado para PCS5 v(.+)!$/i, tr: { 'en-US': 'System Software updated to PCS5 v$1!', 'es-ES': '¡Software del Sistema actualizado a PCS5 v$1!', 'fr-FR': 'Logiciel Système mis à jour vers PCS5 v$1 !', 'de-DE': 'Systemsoftware auf PCS5 v$1 aktualisiert!', 'it-IT': 'Software di Sistema aggiornato a PCS5 v$1!', 'ja-JP': 'システムソフトウェアを PCS5 v$1 に更新しました！' } },
    { re: /^Papel de parede aplicado \((.+)\)(.*)$/i, tr: { 'en-US': 'Wallpaper applied ($1)$2', 'es-ES': 'Fondo aplicado ($1)$2', 'fr-FR': 'Fond d\'écran appliqué ($1)$2', 'de-DE': 'Hintergrund angewendet ($1)$2', 'it-IT': 'Sfondo applicato ($1)$2', 'ja-JP': '壁紙を適用しました ($1)$2' } },
  ];

  // Whole-block rich HTML translations for instruction paragraphs with inline <strong>/<code>/<br>
  // [en-US, es-ES, fr-FR, de-DE, it-IT, ja-JP]
  const HTML_BLOCKS = [
    ['#guide-pane-bios .setting-row:nth-child(1) small', [
      'Go to <strong>Settings (⚙️) → PS2 BIOS</strong> and pick your 4 MB <code>.bin</code> file. PCS5 automatically detects the region (USA, Europe, Japan) and shows its flag.',
      'Ve a <strong>Ajustes (⚙️) → BIOS PS2</strong> y selecciona tu archivo <code>.bin</code> (4 MB). PCS5 detecta la región y muestra su bandera automáticamente.',
      'Allez dans <strong>Paramètres (⚙️) → BIOS PS2</strong> et sélectionnez votre fichier <code>.bin</code> (4 Mo). La région et le drapeau s\'affichent automatiquement.',
      'Gehe zu <strong>Einstellungen (⚙️) → PS2-BIOS</strong> und wähle deine 4-MB-<code>.bin</code>-Datei. Region und Flagge werden automatisch erkannt.',
      'Vai in <strong>Impostazioni (⚙️) → BIOS PS2</strong> e seleziona il file <code>.bin</code> (4 MB). Regione e bandiera vengono rilevate automaticamente.',
      '<strong>設定 (⚙️) → PS2 BIOS</strong> から4MBの <code>.bin</code> ファイルを選択します。地域（日本・米国・欧州）と国旗が自動認識されます。',
    ]],
    ['#guide-pane-bios .setting-row:nth-child(2) small', [
      'Place your games inside <code>Games\\</code> or add any folder on your PC under <strong>Settings → Game List</strong>. 3D covers download automatically.',
      'Coloca tus juegos en <code>Games\\</code> o añade cualquier carpeta en <strong>Ajustes → Lista de Juegos</strong>. Las carátulas 3D se descargan solas.',
      'Placez vos jeux dans <code>Games\\</code> ou ajoutez un dossier dans <strong>Paramètres → Liste des Jeux</strong>. Les jaquettes 3D se téléchargent automatiquement.',
      'Lege deine Spiele in <code>Games\\</code> ab oder füge Ordner unter <strong>Einstellungen → Spieleliste</strong> hinzu. 3D-Cover laden automatisch.',
      'Metti i tuoi giochi in <code>Games\\</code> o aggiungi una cartella in <strong>Impostazioni → Lista Giochi</strong>. Le copertine 3D si scaricano da sole.',
      'ゲームを <code>Games\\</code> フォルダに入れるか、<strong>設定 → ゲームリスト</strong> からフォルダを追加します。3Dカバーは自動取得されます。',
    ]],
    ['#guide-pane-controls .setting-row:nth-child(1) small', [
      '<strong>DualSense (PS5)</strong>, <strong>Xbox One / Series</strong>, <strong>Switch Pro</strong> and USB/Bluetooth controllers work automatically in menus and games with dynamic button icons.',
      '<strong>DualSense (PS5)</strong>, <strong>Xbox One / Series</strong>, <strong>Switch Pro</strong> y mandos USB/Bluetooth funcionan automáticamente con iconos dinámicos.',
      '<strong>DualSense (PS5)</strong>, <strong>Xbox One / Series</strong>, <strong>Switch Pro</strong> et manettes USB/Bluetooth fonctionnent automatiquement avec icônes dynamiques.',
      '<strong>DualSense (PS5)</strong>, <strong>Xbox One / Series</strong>, <strong>Switch Pro</strong> und USB/Bluetooth-Controller funktionieren sofort mit dynamischen Symbolen.',
      '<strong>DualSense (PS5)</strong>, <strong>Xbox One / Series</strong>, <strong>Switch Pro</strong> e controller USB/Bluetooth funzionano subito con icone dinamiche.',
      '<strong>DualSense (PS5)</strong>、<strong>Xbox</strong>、<strong>Switch Pro</strong>、汎用USB/Bluetoothコントローラーが自動認識され、ボタンアイコンも自動で切り替わります。',
    ]],
    ['#guide-pane-controls .setting-row:nth-child(2) small', [
      '• <strong>Center Button (Guide / PS)</strong> or <strong>Esc / F9</strong>: opens Quick Menu over the game.<br/>• <strong>F8</strong>: saves a 30s <code>.mp4</code> video clip.<br/>• <strong>F6</strong>: Turbo • <strong>F4</strong>: Slow-Mo • <strong>F10</strong>: Restart • <strong>F11</strong>: Fullscreen / Windowed.',
      '• <strong>Botón Central (Guide / PS)</strong> o <strong>Esc / F9</strong>: abre el Menú Rápido sobre el juego.<br/>• <strong>F8</strong>: guarda clip <code>.mp4</code> de 30s.<br/>• <strong>F6</strong>: Turbo • <strong>F4</strong>: Cámara Lenta • <strong>F10</strong>: Reiniciar • <strong>F11</strong>: Pantalla Completa.',
      '• <strong>Bouton Central (Guide / PS)</strong> ou <strong>Esc / F9</strong> : ouvre le Menu Rapide.<br/>• <strong>F8</strong> : clip <code>.mp4</code> de 30s.<br/>• <strong>F6</strong> : Turbo • <strong>F4</strong> : Ralenti • <strong>F10</strong> : Redémarrer • <strong>F11</strong> : Plein Écran.',
      '• <strong>Mitteltaste (Guide / PS)</strong> oder <strong>Esc / F9</strong>: öffnet das Schnellmenü.<br/>• <strong>F8</strong>: 30s-<code>.mp4</code>-Clip.<br/>• <strong>F6</strong>: Turbo • <strong>F4</strong>: Zeitlupe • <strong>F10</strong>: Neustart • <strong>F11</strong>: Vollbild.',
      '• <strong>Tasto Centrale (Guide / PS)</strong> o <strong>Esc / F9</strong>: apre il Menu Rapido.<br/>• <strong>F8</strong>: salva clip <code>.mp4</code> 30s.<br/>• <strong>F6</strong>: Turbo • <strong>F4</strong>: Rallentatore • <strong>F10</strong>: Riavvia • <strong>F11</strong>: Schermo Intero.',
      '• <strong>中央ボタン (Guide / PS)</strong> または <strong>Esc / F9</strong>：ゲーム上にクイックメニューを表示。<br/>• <strong>F8</strong>：直前30秒の <code>.mp4</code> クリップ保存。<br/>• <strong>F6</strong>：ターボ • <strong>F4</strong>：スロー • <strong>F10</strong>：再起動 • <strong>F11</strong>：全画面切替。',
    ]],
    ['#guide-pane-gfx .setting-row:nth-child(1) small', [
      '• <strong>2x HD (720p):</strong> integrated GPUs (Intel UHD / Vega) or lightweight laptops.<br/>• <strong>3x PS5 Remaster (1080p ★):</strong> recommended for GTX 1050 Ti / GTX 1650 / RX 570 — locked 60 FPS with 16:9 Widescreen &amp; AMD CAS sharpness.<br/>• <strong>4x QHD / 6x 4K UHD:</strong> RTX 2060 / RTX 3060 / RX 6600 or better.',
      '• <strong>2x HD (720p):</strong> GPUs integradas (Intel UHD / Vega) o portátiles ligeros.<br/>• <strong>3x PS5 Remaster (1080p ★):</strong> recomendado para GTX 1050 Ti / GTX 1650 / RX 570 — 60 FPS fijos con 16:9 Widescreen y AMD CAS.<br/>• <strong>4x QHD / 6x 4K UHD:</strong> RTX 2060 / RTX 3060 / RX 6600 o superior.',
      '• <strong>2x HD (720p) :</strong> GPU intégrés (Intel UHD / Vega) ou PC portables légers.<br/>• <strong>3x PS5 Remaster (1080p ★) :</strong> recommandé pour GTX 1050 Ti / GTX 1650 / RX 570 — 60 FPS fluides avec 16:9 et AMD CAS.<br/>• <strong>4x QHD / 6x 4K UHD :</strong> RTX 2060 / RTX 3060 / RX 6600 ou supérieur.',
      '• <strong>2x HD (720p):</strong> integrierte GPUs (Intel UHD / Vega) oder leichte Laptops.<br/>• <strong>3x PS5 Remaster (1080p ★):</strong> empfohlen für GTX 1050 Ti / GTX 1650 / RX 570 — stabile 60 FPS mit 16:9 Widescreen &amp; AMD CAS.<br/>• <strong>4x QHD / 6x 4K UHD:</strong> RTX 2060 / RTX 3060 / RX 6600 oder besser.',
      '• <strong>2x HD (720p):</strong> GPU integrate (Intel UHD / Vega) o portatili leggeri.<br/>• <strong>3x PS5 Remaster (1080p ★):</strong> consigliato per GTX 1050 Ti / GTX 1650 / RX 570 — 60 FPS fissi con 16:9 Widescreen e AMD CAS.<br/>• <strong>4x QHD / 6x 4K UHD:</strong> RTX 2060 / RTX 3060 / RX 6600 o superiori.',
      '• <strong>2x HD (720p)：</strong>内蔵GPU (Intel UHD / Vega) や軽量ノートPC向け。<br/>• <strong>3x PS5 リマスター (1080p ★)：</strong>GTX 1050 Ti / GTX 1650 / RX 570 推奨 — 16:9ワイド＆AMD CAS鮮鋭化で60 FPS安定。<br/>• <strong>4x QHD / 6x 4K UHD：</strong>RTX 2060 / RTX 3060 / RX 6600 以上推奨。',
    ]],
    ['#guide-pane-mp .setting-row:nth-child(1) small', [
      '1. Join the same <strong>Radmin VPN</strong> room with your friends.<br/>2. Open <strong>🌐 Multiplayer → LAN (Radmin VPN)</strong> and click <strong>⚡ Enable &amp; Save LAN</strong> (for auto LAN discovery, install <strong>Npcap</strong> and use <code>PCAP Switched</code>).<br/>3. Host or join the LAN room inside the PS2 game!',
      '1. Entra con tus amigos en la misma sala de <strong>Radmin VPN</strong>.<br/>2. Abre <strong>🌐 Multijugador → LAN (Radmin VPN)</strong> y pulsa <strong>⚡ Activar y Guardar LAN</strong> (instala <strong>Npcap</strong> y usa <code>PCAP Switched</code> para búsqueda automática).<br/>3. ¡Crea o entra a la sala LAN dentro del juego PS2!',
      '1. Rejoignez la même salle <strong>Radmin VPN</strong> avec vos amis.<br/>2. Ouvrez <strong>🌐 Multijoueur → LAN (Radmin VPN)</strong> et cliquez sur <strong>⚡ Activer LAN</strong> (installez <strong>Npcap</strong> + <code>PCAP Switched</code>).<br/>3. Rejoignez la salle LAN dans le jeu PS2 !',
      '1. Tritt mit Freunden demselben <strong>Radmin VPN</strong>-Raum bei.<br/>2. Öffne <strong>🌐 Mehrspieler → LAN (Radmin VPN)</strong> und klicke <strong>⚡ LAN aktivieren</strong> (installiere <strong>Npcap</strong> + <code>PCAP Switched</code>).<br/>3. Starte den LAN-Modus im PS2-Spiel!',
      '1. Entra nella stessa stanza <strong>Radmin VPN</strong> con i tuoi amici.<br/>2. Apri <strong>🌐 Multigiocatore → LAN (Radmin VPN)</strong> e clicca <strong>⚡ Attiva LAN</strong> (installa <strong>Npcap</strong> + <code>PCAP Switched</code>).<br/>3. Crea o entra nella stanza LAN nel gioco PS2!',
      '1. フレンドと同じ <strong>Radmin VPN</strong> ルームに参加します。<br/>2. <strong>🌐 マルチプレイ → LAN (Radmin VPN)</strong> を開き、<strong>⚡ LANを有効化して保存</strong> をクリック（自動検出には <strong>Npcap</strong>＋<code>PCAP Switched</code> 推奨）。<br/>3. PS2ゲーム内のLANモードで対戦開始！',
    ]],
    ['#guide-pane-tips .setting-row:nth-child(1) small', [
      '• <strong>Game won\'t boot / asks for BIOS:</strong> import a valid 4 MB <code>.bin</code> in <em>Settings → PS2 BIOS</em>.<br/>• <strong>FPS below 60:</strong> lower resolution to <code>2x</code> or <code>3x</code> in <em>Graphics</em> and keep <strong>Vulkan</strong>.<br/>• <strong>LAN room not showing on Radmin VPN:</strong> install <strong>Npcap</strong> and select <code>PCAP Switched</code> with the Radmin adapter.<br/>• <strong>Save disk space:</strong> use <em>Game Options → Convert .ISO to .CHD</em> (up to 55% smaller).',
      '• <strong>El juego no abre / pide BIOS:</strong> importa un <code>.bin</code> válido de 4 MB en <em>Ajustes → BIOS PS2</em>.<br/>• <strong>FPS bajos:</strong> baja la escala a <code>2x</code> o <code>3x</code> en <em>Gráficos</em> con <strong>Vulkan</strong>.<br/>• <strong>Sala LAN no aparece:</strong> instala <strong>Npcap</strong> y usa <code>PCAP Switched</code> con Radmin.<br/>• <strong>Ahorrar espacio:</strong> usa <em>Opciones del Juego → Convertir .ISO a .CHD</em>.',
      '• <strong>Jeu ne démarre pas :</strong> importez un BIOS <code>.bin</code> de 4 Mo dans <em>Paramètres → BIOS PS2</em>.<br/>• <strong>FPS bas :</strong> réduisez à <code>2x</code> ou <code>3x</code> dans <em>Graphismes</em> avec <strong>Vulkan</strong>.<br/>• <strong>Salle LAN invisible :</strong> installez <strong>Npcap</strong> et choisissez <code>PCAP Switched</code>.<br/>• <strong>Gagner de l\'espace :</strong> utilisez <em>Convertir .ISO en .CHD</em>.',
      '• <strong>Spiel startet nicht / BIOS fehlt:</strong> importiere eine 4-MB-<code>.bin</code> unter <em>Einstellungen → PS2-BIOS</em>.<br/>• <strong>Unter 60 FPS:</strong> stelle <code>2x</code> oder <code>3x</code> mit <strong>Vulkan</strong> ein.<br/>• <strong>LAN-Raum unsichtbar:</strong> installiere <strong>Npcap</strong> und wähle <code>PCAP Switched</code>.<br/>• <strong>Speicher sparen:</strong> nutze <em>.ISO in .CHD konvertieren</em>.',
      '• <strong>Gioco non parte / manca BIOS:</strong> importa un <code>.bin</code> da 4 MB in <em>Impostazioni → BIOS PS2</em>.<br/>• <strong>FPS bassi:</strong> imposta <code>2x</code> o <code>3x</code> con <strong>Vulkan</strong>.<br/>• <strong>Stanza LAN non visibile:</strong> installa <strong>Npcap</strong> e scegli <code>PCAP Switched</code>.<br/>• <strong>Risparmia spazio:</strong> usa <em>Converti .ISO in .CHD</em>.',
      '• <strong>ゲームが起動しない／BIOSエラー：</strong><em>設定 → PS2 BIOS</em> で4MBの <code>.bin</code> を読み込んでください。<br/>• <strong>60 FPS未満：</strong><em>グラフィック</em> で解像度を <code>2x</code> / <code>3x</code> に下げ、<strong>Vulkan</strong> を使用。<br/>• <strong>LANルームが見えない：</strong><strong>Npcap</strong> を導入し <code>PCAP Switched</code> を選択。<br/>• <strong>容量節約：</strong><em>ゲーム設定 → .ISO を .CHD に変換</em> で最大55%削減。',
    ]],
    ['[data-subpanel="iface-integrations"] .setting-row:nth-of-type(2) small', [
      'Paste the Application ID created for free at <a href="https://discord.com/developers/applications" target="_blank" rel="noopener" style="color:#7dd3fc;">discord.com/developers/applications</a> (name the app <strong>PCS5</strong>).',
      'Pega el Application ID creado gratis en <a href="https://discord.com/developers/applications" target="_blank" rel="noopener" style="color:#7dd3fc;">discord.com/developers/applications</a> (nombra la app <strong>PCS5</strong>).',
      'Collez l\'Application ID créé gratuitement sur <a href="https://discord.com/developers/applications" target="_blank" rel="noopener" style="color:#7dd3fc;">discord.com/developers/applications</a> (nommez l\'app <strong>PCS5</strong>).',
      'Füge die kostenlos erstellte Application ID von <a href="https://discord.com/developers/applications" target="_blank" rel="noopener" style="color:#7dd3fc;">discord.com/developers/applications</a> ein (App-Name <strong>PCS5</strong>).',
      'Incolla l\'Application ID creato gratis su <a href="https://discord.com/developers/applications" target="_blank" rel="noopener" style="color:#7dd3fc;">discord.com/developers/applications</a> (chiama l\'app <strong>PCS5</strong>).',
      '<a href="https://discord.com/developers/applications" target="_blank" rel="noopener" style="color:#7dd3fc;">discord.com/developers/applications</a> で無料作成した Application ID を貼り付けます（アプリ名は <strong>PCS5</strong>）。',
    ]],
    ['#modal-system-update .upd-safe-note', [
      '🛡 <strong>Console-safe automatic update:</strong> all your games (<code>Games\\</code>), Memory Cards, Save States, captures, theme and profile are 100% preserved.',
      '🛡 <strong>Actualización segura estilo Consola:</strong> todos tus juegos (<code>Games\\</code>), Memory Cards, Save States, capturas, tema y perfil se conservan al 100%.',
      '🛡 <strong>Mise à jour sécurisée style Console :</strong> tous vos jeux (<code>Games\\</code>), cartes mémoire, sauvegardes, captures, thème et profil sont préservés à 100%.',
      '🛡 <strong>Sicheres Konsolen-Update:</strong> Alle Spiele (<code>Games\\</code>), Memory Cards, Spielstände, Aufnahmen, Theme und Profil bleiben zu 100% erhalten.',
      '🛡 <strong>Aggiornamento sicuro stile Console:</strong> tutti i tuoi giochi (<code>Games\\</code>), Memory Card, Save State, catture, tema e profilo restano preservati al 100%.',
      '🛡 <strong>安全なコンソール更新：</strong>ゲーム（<code>Games\\</code>）、メモリーカード、セーブステート、キャプチャ、テーマ、プロフィールは100%保護されます。',
    ]],
  ];
  const LANG_IDX = { 'en-US': 0, 'es-ES': 1, 'fr-FR': 2, 'de-DE': 3, 'it-IT': 4, 'ja-JP': 5 };

  function applyHtmlBlocks(lang) {
    const idx = LANG_IDX[lang];
    for (const [sel, arr] of HTML_BLOCKS) {
      const el = document.querySelector(sel);
      if (!el) continue;
      if (el.__pcs5PtHtml === undefined) el.__pcs5PtHtml = el.innerHTML;
      if (lang === 'pt-BR') {
        if (el.innerHTML !== el.__pcs5PtHtml) el.innerHTML = el.__pcs5PtHtml;
      } else if (idx !== undefined && arr[idx]) {
        if (el.innerHTML !== arr[idx]) el.innerHTML = arr[idx];
      }
    }
  }

  const packCache = {}; // lang -> { exact: Map, lower: Map }
  let currentLang = 'pt-BR';
  let observer = null;
  let pendingTimer = null;
  const pendingRoots = new Set();

  function norm(s) {
    return (s || '').replace(/\s+/g, ' ').trim();
  }

  async function loadPack(lang) {
    if (lang === 'pt-BR') return null;
    if (packCache[lang]) return packCache[lang];
    try {
      const res = await fetch(`/locales/${encodeURIComponent(lang)}.json`, { cache: 'no-cache' });
      if (!res.ok) return null;
      const obj = await res.json();
      const exact = new Map();
      const lower = new Map();
      for (const [k, v] of Object.entries(obj)) {
        if (!k || !v) continue;
        const nk = norm(k);
        const nv = norm(v);
        if (!nk || !nv || nk === nv) continue; // never let untranslated k===v shadow PREFIX_RE or DYNAMIC_RULES
        exact.set(nk, v);
        const lk = nk.toLowerCase();
        if (!lower.has(lk)) lower.set(lk, v);
      }
      packCache[lang] = { exact, lower };
      return packCache[lang];
    } catch {
      return null;
    }
  }

  function lookupInPack(text, pack) {
    if (!text || !pack) return null;
    const trimmed = norm(text);
    if (!trimmed) return null;
    const lead = text.match(/^\s*/)?.[0] || '';
    const trail = text.match(/\s*$/)?.[0] || '';

    let hit = pack.exact.get(trimmed) || pack.lower.get(trimmed.toLowerCase());
    if (hit) return lead + hit + trail;

    const pm = trimmed.match(PREFIX_RE);
    if (pm) {
      const prefix = pm[1];
      const core = pm[2].trim();
      hit = pack.exact.get(core) || pack.lower.get(core.toLowerCase());
      if (hit) return lead + prefix + hit + trail;
      for (const rule of DYNAMIC_RULES) {
        if (rule.re.test(core) && rule.tr[currentLang]) {
          return lead + prefix + core.replace(rule.re, rule.tr[currentLang]) + trail;
        }
      }
    }
    for (const rule of DYNAMIC_RULES) {
      if (rule.re.test(trimmed) && rule.tr[currentLang]) {
        return lead + trimmed.replace(rule.re, rule.tr[currentLang]) + trail;
      }
    }
    return null;
  }

  function translateSubtree(root, lang, pack) {
    if (!root) return;
    if (root.closest && (root.closest('#osd-overlay') || root.closest('#cfg-language'))) return;

    const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
    let node;
    while ((node = walker.nextNode())) {
      const parent = node.parentElement;
      if (!parent) continue;
      const tag = parent.tagName;
      if (tag === 'SCRIPT' || tag === 'STYLE' || tag === 'CODE' || tag === 'PRE') continue;
      if (parent.closest && (parent.closest('#cfg-language') || parent.closest('#osd-overlay'))) continue;

      if (lang === 'pt-BR') {
        if (node.__pcs5Pt !== undefined && node.nodeValue !== node.__pcs5Pt) {
          node.nodeValue = node.__pcs5Pt;
        }
        continue;
      }

      const raw = node.__pcs5Pt !== undefined ? node.__pcs5Pt : (node.nodeValue || '');
      const translated = lookupInPack(raw, pack);
      if (translated !== null) {
        if (node.__pcs5Pt === undefined) node.__pcs5Pt = raw;
        if (node.nodeValue !== translated) node.nodeValue = translated;
      } else if (node.__pcs5Pt !== undefined && node.nodeValue !== node.__pcs5Pt) {
        // Restore original PT so previous language never leaks when switching ja-JP -> es-ES
        node.nodeValue = node.__pcs5Pt;
      }
    }

    const elems = root.querySelectorAll ? root.querySelectorAll('[title], [placeholder]') : [];
    for (const el of elems) {
      if (el.closest && (el.closest('#cfg-language') || el.closest('#osd-overlay'))) continue;
      for (const attr of ['title', 'placeholder']) {
        if (!el.hasAttribute(attr)) continue;
        const prop = attr === 'title' ? '__pcs5PtTitle' : '__pcs5PtPh';
        if (lang === 'pt-BR') {
          if (el[prop] !== undefined && el.getAttribute(attr) !== el[prop]) {
            el.setAttribute(attr, el[prop]);
          }
          continue;
        }
        const raw = el[prop] !== undefined ? el[prop] : (el.getAttribute(attr) || '');
        const translated = lookupInPack(raw, pack);
        if (translated !== null) {
          if (el[prop] === undefined) el[prop] = raw;
          if (el.getAttribute(attr) !== translated) el.setAttribute(attr, translated);
        } else if (el[prop] !== undefined && el.getAttribute(attr) !== el[prop]) {
          el.setAttribute(attr, el[prop]);
        }
      }
    }
  }

  function runWithObserverPaused(fn) {
    if (observer) observer.disconnect();
    try {
      fn();
    } finally {
      if (observer && document.body) {
        observer.observe(document.body, { childList: true, subtree: true, characterData: true });
      }
    }
  }

  async function applyLanguage(lang) {
    if (!LANGS[lang]) lang = 'pt-BR';
    currentLang = lang;
    document.documentElement.lang = lang;
    try { localStorage.setItem('pcs5-lang', lang); } catch {}

    const pack = await loadPack(lang);
    if (currentLang !== lang) return;

    if (!observer && typeof MutationObserver !== 'undefined' && document.body) {
      observer = new MutationObserver((records) => {
        if (currentLang === 'pt-BR') return;
        const activePack = packCache[currentLang];
        if (!activePack) return;
        for (const rec of records) {
          const t = rec.target;
          if (!t) continue;
          if (rec.type === 'characterData') {
            if (t.__pcs5Pt !== undefined && t.nodeValue !== t.__pcs5Pt) t.__pcs5Pt = t.nodeValue;
          }
          const el = t.nodeType === 1 ? t : t.parentElement;
          if (!el || (el.closest && (el.closest('#osd-overlay') || el.closest('#cfg-language')))) continue;
          pendingRoots.add(el);
        }
        if (pendingRoots.size === 0) return;
        if (pendingTimer) clearTimeout(pendingTimer);
        pendingTimer = setTimeout(() => {
          const roots = [...pendingRoots];
          pendingRoots.clear();
          runWithObserverPaused(() => {
            for (const r of roots) {
              if (r && r.isConnected) translateSubtree(r, currentLang, activePack);
            }
          });
        }, 45);
      });
    }

    runWithObserverPaused(() => {
      applyHtmlBlocks(lang);
      translateSubtree(document.body, lang, pack);
      const sel = document.getElementById('cfg-language');
      if (sel && sel.value !== lang) sel.value = lang;
    });
  }

  function t(ptKey) {
    if (!ptKey || currentLang === 'pt-BR') return ptKey;
    const pack = packCache[currentLang];
    return lookupInPack(ptKey, pack) ?? ptKey;
  }

  window.pcs5I18n = {
    LANGS,
    get current() { return currentLang; },
    t,
    apply: applyLanguage,
  };
})();
