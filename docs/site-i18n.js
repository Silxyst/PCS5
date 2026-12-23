// language: JavaScript, file: docs/site-i18n.js, target: Official PCS5 Website Complete 7-Language Translator (100% Page Coverage)
(() => {
  const LANGS = ['en-US', 'es-ES', 'fr-FR', 'de-DE', 'it-IT', 'ja-JP'];
  const IDX = { 'en-US': 0, 'es-ES': 1, 'fr-FR': 2, 'de-DE': 3, 'it-IT': 4, 'ja-JP': 5 };

  // Selector-based whole-block translations (preserves formatting cleanly across rich HTML!)
  // Each entry: [selector, [en, es, fr, de, it, ja]]
  const BLOCKS = [
    // Navbar
    ['.nav-links a[href="#galeria"]', ['Gallery', 'Galería', 'Galerie', 'Galerie', 'Galleria', 'ギャラリー']],
    ['.nav-links a[href="#recursos"]', ['Features', 'Funciones', 'Fonctionnalités', 'Funktionen', 'Funzionalità', '機能']],
    ['.nav-links a[href="#graficos"]', ['4K Graphics', 'Gráficos 4K', 'Graphismes 4K', '4K-Grafik', 'Grafica 4K', '4Kグラフィック']],
    ['.nav-links a[href="#download"]', ['Download', 'Descargar', 'Télécharger', 'Download', 'Scarica', 'ダウンロード']],
    ['.nav-links a[href="#instalar"]', ['How to Install', 'Cómo Instalar', 'Installation', 'Installation', 'Installazione', '導入ガイド']],
    ['.nav-links a[href="#faq"]', ['FAQ', 'Preguntas', 'FAQ', 'FAQ', 'FAQ', 'FAQ']],
    ['.nav-actions .btn-primary', ['⬇ Download PCS5', '⬇ Descargar PCS5', '⬇ Télécharger PCS5', '⬇ PCS5 laden', '⬇ Scarica PCS5', '⬇ PCS5入手']],

    // Hero
    ['.hero h1', [
      'PlayStation 2 in <span class="grad-text">4K UHD</span>.<br />With the soul of <span class="grad-text-gold">PS5</span>.',
      'PlayStation 2 en <span class="grad-text">4K UHD</span>.<br />Con el alma de <span class="grad-text-gold">PS5</span>.',
      'PlayStation 2 en <span class="grad-text">4K UHD</span>.<br />Avec l\'âme de la <span class="grad-text-gold">PS5</span>.',
      'PlayStation 2 in <span class="grad-text">4K UHD</span>.<br />Mit der Seele der <span class="grad-text-gold">PS5</span>.',
      'PlayStation 2 in <span class="grad-text">4K UHD</span>.<br />Con l\'anima di <span class="grad-text-gold">PS5</span>.',
      'PlayStation 2を<span class="grad-text">4K UHD</span>で。<br /><span class="grad-text-gold">PS5</span>の魂を込めて。',
    ]],
    ['.hero-sub', [
      '<strong>PCS5</strong> turns your PS2 classics into a next-gen console experience on Windows: full PS5-style UI 100% controlled with DualSense/Xbox, borderless Vulkan 1.3 engine, RetroAchievements with live trophy pop-ups, 30s clip recording, and LAN Multiplayer.',
      '<strong>PCS5</strong> transforma tus clásicos de PS2 en una experiencia de consola de nueva generación en Windows: interfaz estilo PS5 100% controlable con DualSense/Xbox, motor Vulkan 1.3 sin bordes, RetroAchievements con trofeos, clips de 30s y Multijugador LAN.',
      '<strong>PCS5</strong> transforme vos classiques PS2 en une expérience console nouvelle génération sur Windows : interface style PS5 100% contrôlable à la manette, moteur Vulkan 1.3 sans bordures, RetroAchievements, clips 30s et Multijoueur LAN.',
      '<strong>PCS5</strong> verwandelt deine PS2-Klassiker in ein Next-Gen-Konsolenerlebnis auf Windows: komplette PS5-Oberfläche 100% per Controller steuerbar, randlose Vulkan-1.3-Engine, RetroAchievements, 30s-Clips und LAN-Mehrspieler.',
      '<strong>PCS5</strong> trasforma i tuoi classici PS2 in un\'esperienza console next-gen su Windows: interfaccia PS5 100% controllabile da controller, motore Vulkan 1.3 senza bordi, RetroAchievements, clip da 30s e Multigiocatore LAN.',
      '<strong>PCS5</strong> はPS2の名作をWindows上で次世代コンソール体験へと進化させます。コントローラー完全対応のPS5風UI、ボーダレスVulkan 1.3、RetroAchievementsトロフィー通知、30秒クリップ録画、LANマルチプレイを搭載。',
    ]],
    ['#hero-download-btn span', [
      '⬇ Download Windows Installer', '⬇ Descargar Instalador Windows', '⬇ Télécharger l\'Installateur Windows',
      '⬇ Windows-Installer laden', '⬇ Scarica Installer Windows', '⬇ Windowsインストーラーを入手',
    ]],
    ['.hero-cta .btn-ghost', [
      'Explore Features →', 'Explorar Funciones →', 'Découvrir les Fonctions →',
      'Funktionen entdecken →', 'Esplora Funzionalità →', '機能を見る →',
    ]],
    ['.hero-trust span:nth-child(1)', ['✓ Embedded .NET 10 Runtime', '✓ Runtime .NET 10 incluido', '✓ Runtime .NET 10 intégré', '✓ .NET 10 Runtime integriert', '✓ Runtime .NET 10 integrato', '✓ .NET 10 同梱']],
    ['.hero-trust span:nth-child(2)', ['✓ Zero Extra Dependencies', '✓ Sin dependencias extra', '✓ Zéro dépendance externe', '✓ Keine Zusatzabhängigkeiten', '✓ Zero dipendenze extra', '✓ 追加依存関係なし']],
    ['.hero-trust span:nth-child(3)', ['✓ Open Source on GitHub', '✓ Código Abierto en GitHub', '✓ Open Source sur GitHub', '✓ Open Source auf GitHub', '✓ Open Source su GitHub', '✓ GitHubオープンソース']],
    ['.hero-shot-caption', [
      'Click to enlarge the real PCS5 interface ↗', 'Haz clic para ampliar la interfaz real de PCS5 ↗', 'Cliquez pour agrandir la vraie interface PCS5 ↗',
      'Klicken zum Vergrößern der echten PCS5-UI ↗', 'Clicca per ingrandire la vera interfaccia PCS5 ↗', 'クリックして実際のPCS5画面を拡大 ↗',
    ]],

    // Gallery
    ['#galeria .eyebrow', ['INSIDE THE CONSOLE', 'POR DENTRO DE LA CONSOLA', 'AU CŒUR DE LA CONSOLE', 'IM INNEREN DER KONSOLE', 'DENTRO LA CONSOLE', 'コンソール内部']],
    ['#galeria h2', ['Official PCS5 Gallery', 'Galería Oficial de PCS5', 'Galerie Officielle PCS5', 'Offizielle PCS5-Galerie', 'Galleria Ufficiale PCS5', 'PCS5 公式ギャラリー']],
    ['#galeria .sec-head p', ['Click any screenshot to view full size.', 'Haz clic en cualquier pantalla para verla en tamaño completo.', 'Cliquez sur une capture pour l\'afficher en plein écran.', 'Klicke auf einen Screenshot für Vollbild.', 'Clicca su una schermata per vederla a schermo intero.', 'スクリーンショットをクリックして拡大表示。']],
    ['#galeria .gal-card:nth-child(1) figcaption strong', ['PS5 Home & Game Hub', 'Inicio PS5 y Game Hub', 'Accueil PS5 & Game Hub', 'PS5-Startseite & Game Hub', 'Home PS5 e Game Hub', 'PS5ホーム＆ゲームハブ']],
    ['#galeria .gal-card:nth-child(1) figcaption span', ['3D carousel, Quick Resume & real Activity Cards.', 'Carrusel 3D, Quick Resume y Tarjetas de Actividad.', 'Carrousel 3D, Quick Resume et Cartes d\'Activité.', '3D-Karussell, Quick Resume & echte Aktivitätskarten.', 'Carosello 3D, Quick Resume e Schede Attività.', '3Dカルーセル、クイックレジューム、アクティビティカード。']],
    ['#galeria .gal-card:nth-child(2) figcaption strong', ['Customizable Profile (Discord × PS5)', 'Perfil Personalizable (Discord × PS5)', 'Profil Personnalisable (Discord × PS5)', 'Anpassbares Profil (Discord × PS5)', 'Profilo Personalizzabile (Discord × PS5)', 'カスタムプロフィール (Discord × PS5)']],
    ['#galeria .gal-card:nth-child(2) figcaption span', ['Avatar frames, animated effects, bio & favorites.', 'Marcos de avatar, efectos animados y favoritos.', 'Cadres d\'avatar, effets animés et favoris.', 'Avatar-Rahmen, animierte Effekte & Favoriten.', 'Cornici avatar, effetti animati e preferiti.', 'アバター枠、アニメーション効果、お気に入り。']],
    ['#galeria .gal-card:nth-child(3) figcaption strong', ['Complete Settings Center', 'Centro de Ajustes Completo', 'Centre de Paramètres Complet', 'Komplettes Einstellungszentrum', 'Centro Impostazioni Completo', '完全な設定センター']],
    ['#galeria .gal-card:nth-child(3) figcaption span', ['Vulkan up to 8x (5K), 1-Click Presets, OSD & Memcards.', 'Vulkan hasta 8x (5K), Perfiles 1-Clic, OSD y Memcards.', 'Vulkan jusqu\'à 8x (5K), Préréglages, OSD & Cartes.', 'Vulkan bis 8x (5K), 1-Klick-Profile, OSD & Memcards.', 'Vulkan fino a 8x (5K), Profili 1-Clic, OSD e Memcard.', 'Vulkan最大8倍(5K)、1クリック設定、OSD・メモリーカード。']],
    ['#galeria .gal-card:nth-child(4) figcaption strong', ['PCS5 Catalog & Store', 'Catálogo y Tienda PCS5', 'Catalogue & Boutique PCS5', 'PCS5-Katalog & Store', 'Catalogo e Store PCS5', 'PCS5 カタログ＆ストア']],
    ['#galeria .gal-card:nth-child(4) figcaption span', ['3D covers, 60 FPS patches, HD packs & PS5 themes.', 'Carátulas 3D, parches 60 FPS, packs HD y temas PS5.', 'Jaquettes 3D, patchs 60 FPS, packs HD & thèmes PS5.', '3D-Cover, 60-FPS-Patches, HD-Pakete & PS5-Themes.', 'Copertine 3D, patch 60 FPS, pacchetti HD e temi PS5.', '3Dカバー、60FPSパッチ、HDパック、PS5テーマ。']],

    // Features
    ['#recursos .eyebrow', ['ALL-IN-ONE CONSOLE', 'TODO EN UNA SOLA CONSOLA', 'TOUT-EN-UN CONSOLE', 'ALLES IN EINER KONSOLE', 'TUTTO IN UNA CONSOLE', 'オールインワン・コンソール']],
    ['#recursos h2', ['Next-Gen Features for PS2 Classics', 'Funciones de Nueva Generación para Clásicos PS2', 'Fonctions Nouvelle Génération pour Classiques PS2', 'Next-Gen-Funktionen für PS2-Klassiker', 'Funzioni Next-Gen per i Classici PS2', 'PS2名作のための次世代機能']],
    ['#recursos .sec-head p', ['Built to run straight from your controller on TV or PC, without gray menus or complicated setup.', 'Diseñado para usarse con mando en TV o PC, sin menús grises ni configuraciones complicadas.', 'Conçu pour être utilisé à la manette sur TV ou PC, sans menus gris ni réglages complexes.', 'Entwickelt für Steuerung per Controller am TV oder PC, ohne graue Menüs.', 'Pensato per il controller su TV o PC, senza menu grigi o configurazioni complesse.', 'テレビでもPCでもコントローラーだけで快適に操作できるよう設計。']],

    ['#recursos .feat-card:nth-child(1) h3', ['Vulkan 1.3 & 1-Click Presets', 'Vulkan 1.3 y Perfiles 1-Clic', 'Vulkan 1.3 & Préréglages 1-Clic', 'Vulkan 1.3 & 1-Klick-Profile', 'Vulkan 1.3 e Profili 1-Clic', 'Vulkan 1.3 & 1クリック画質']],
    ['#recursos .feat-card:nth-child(1) p', ['Borderless graphics engine with ready presets (Original, 720p, 1080p PS5 Remaster, 1440p, 4K/5K), 16:9 Widescreen, 16x AF & AMD CAS.', 'Motor gráfico sin bordes con perfiles listos (Original, 720p, 1080p, 1440p y 4K/5K), Widescreen 16:9, 16x AF y AMD CAS.', 'Moteur graphique sans bordures avec préréglages (Original, 720p, 1080p, 1440p, 4K/5K), 16:9, 16x AF & AMD CAS.', 'Randlose Grafik-Engine mit Profilen (Original, 720p, 1080p, 1440p, 4K/5K), 16:9 Widescreen, 16x AF & AMD CAS.', 'Motore grafico senza bordi con profili pronti (Original, 720p, 1080p, 1440p, 4K/5K), 16:9, 16x AF e AMD CAS.', 'ボーダレスVulkanエンジンで4K/5K解像度、16:9ワイドスクリーン、16x異方性フィルタ、AMD CASを1クリックで適用。']],

    ['#recursos .feat-card:nth-child(2) h3', ['100% Controller + DualSense LED', '100% Mando + LED DualSense', '100% Manette + LED DualSense', '100% Controller + DualSense-LED', '100% Controller + LED DualSense', 'コントローラー完全対応 + DualSense LED']],
    ['#recursos .feat-card:nth-child(2) p', ['Navigate the Home, menus & settings with DualSense, Xbox or Switch controllers. Syncs DualSense RGB lightbar and flashes gold on trophies.', 'Navega por toda la interfaz con mandos DualSense, Xbox o Switch. Sincroniza la barra RGB del DualSense y brilla en dorado al ganar trofeos.', 'Naviguez partout à la manette DualSense, Xbox ou Switch. Synchronise la barre RGB DualSense et clignote en or pour les trophées.', 'Steuere Menüs komplett per DualSense, Xbox oder Switch. Synchronisiert die DualSense-RGB-Leiste und blinkt bei Trophäen golden.', 'Naviga in ogni menu con DualSense, Xbox o Switch. Sincronizza la barra RGB del DualSense e lampeggia oro per i trofei.', 'DualSense・Xbox・Switchコントローラーで全画面を操作。DualSenseのRGBライトを同期し、トロフィー獲得時に金色に光ります。']],

    ['#recursos .feat-card:nth-child(3) h3', ['Native RetroAchievements', 'RetroAchievements Nativo', 'RetroAchievements Natif', 'Natives RetroAchievements', 'RetroAchievements Nativo', 'RetroAchievements ネイティブ対応']],
    ['#recursos .feat-card:nth-child(3) p', ['Sign in directly in Settings, track achievements per game and get animated PS5-style trophy pop-ups with sound live in-game.', 'Inicia sesión en Ajustes, sigue tus logros por juego y recibe notificaciones animadas estilo PS5 con sonido en vivo.', 'Connectez-vous dans Paramètres, suivez vos succès par jeu et recevez des pop-ups de trophées PS5 animés avec son.', 'Melde dich direkt an, verfolge Erfolge pro Spiel und erhalte animierte PS5-Trophäen-Pop-ups mit Sound.', 'Accedi dalle Impostazioni, monitora gli obiettivi e ricevi pop-up animati stile PS5 con suono in tempo reale.', '設定から直接ログインし、ゲームごとの実績管理とPS5風のトロフィー通知ポップアップを楽しめます。']],

    ['#recursos .feat-card:nth-child(4) h3', ['30s Clips & Activity Cards', 'Clips 30s y Tarjetas de Actividad', 'Clips 30s & Cartes d\'Activité', '30s-Clips & Aktivitätskarten', 'Clip 30s e Schede Attività', '30秒クリップ & アクティビティ']],
    ['#recursos .feat-card:nth-child(4) p', ['Press <code>F8</code> to save the last 30 seconds as <code>.mp4</code> (native H.264) or pin favorite moments as PS5 Activity Cards.', 'Pulsa <code>F8</code> para guardar los últimos 30 segundos en <code>.mp4</code> (H.264) o guarda fases como Tarjetas de Actividad.', 'Appuyez sur <code>F8</code> pour enregistrer les 30 dernières secondes en <code>.mp4</code> ou épinglez vos moments favoris.', 'Drücke <code>F8</code> für 30-Sekunden-Clips in <code>.mp4</code> (H.264) oder speichere Lieblingsszenen als Aktivitätskarten.', 'Premi <code>F8</code> per salvare gli ultimi 30 secondi in <code>.mp4</code> o salva i momenti preferiti come Schede Attività.', '<code>F8</code>で直前30秒を<code>.mp4</code>保存。お気に入りの場面をPS5アクティビティカードとして登録可能。']],

    ['#recursos .feat-card:nth-child(5) h3', ['Built-in .ISO → .CHD Converter', 'Conversor .ISO → .CHD Integrado', 'Convertisseur .ISO → .CHD Intégré', 'Integrierter .ISO → .CHD Konverter', 'Convertitore .ISO → .CHD Integrato', '.ISO → .CHD 変換ツール内蔵']],
    ['#recursos .feat-card:nth-child(5) p', ['Compress 4.3 GB games down to ~1.8 GB straight from Game Options with zero quality or FPS loss, saving gigabytes on your SSD.', 'Comprime juegos de 4,3 GB a ~1,8 GB desde Opciones del Juego sin perder calidad ni FPS, ahorrando decenas de gigabytes.', 'Compressez vos jeux de 4,3 Go à ~1,8 Go depuis les Options sans perte de qualité ni de FPS.', 'Komprimiere 4,3-GB-Spiele direkt auf ~1,8 GB ohne Qualitäts- oder FPS-Verlust und spare Speicherplatz.', 'Comprimi giochi da 4,3 GB a ~1,8 GB dalle Opzioni di Gioco senza perdere qualità o FPS.', 'ゲーム設定から4.3GBのISOを約1.8GBのCHDへ無劣化圧縮。画質もFPSも落とさずSSD容量を節約。']],

    ['#recursos .feat-card:nth-child(6) h3', ['Memory Card Browser & Cloud', 'Explorador de Memory Cards y Nube', 'Explorateur Cartes Mémoire & Cloud', 'Memory-Card-Browser & Cloud', 'Browser Memory Card e Cloud', 'メモリーカード管理 & クラウド']],
    ['#recursos .feat-card:nth-child(6) p', ['Inspect real saves inside each <code>.ps2</code> card, back up in 1 click and auto-sync with Google Drive, OneDrive or Dropbox.', 'Inspecciona los guardados reales dentro de cada <code>.ps2</code>, haz backup en 1 clic y sincroniza con Google Drive, OneDrive o Dropbox.', 'Inspectez les sauvegardes dans chaque <code>.ps2</code>, sauvegardez en 1 clic et synchronisez avec Google Drive, OneDrive ou Dropbox.', 'Prüfe echte Spielstände in jeder <code>.ps2</code>-Karte, sichere mit 1 Klick und synchronisiere mit Drive, OneDrive oder Dropbox.', 'Ispeziona i salvataggi dentro ogni <code>.ps2</code>, fai backup in 1 clic e sincronizza con Google Drive, OneDrive o Dropbox.', '<code>.ps2</code>カード内のセーブを一覧表示。1クリックバックアップとGoogle Drive / OneDrive同期に対応。']],

    ['#recursos .feat-card:nth-child(7) h3', ['ON/OFF Cheats & HD Textures', 'Trucos ON/OFF y Texturas HD', 'Codes ON/OFF & Textures HD', 'Cheats AN/AUS & HD-Texturen', 'Trucchi ON/OFF e Texture HD', 'チート切替 & HDテクスチャ']],
    ['#recursos .feat-card:nth-child(7) p', ['Toggle 60 FPS patches and GameShark/Action Replay codes with individual switches — plus full HD Texture Pack support.', 'Activa parches 60 FPS y códigos GameShark/Action Replay con interruptores individuales, además de soporte para Texturas HD.', 'Activez les patchs 60 FPS et codes GameShark par interrupteur individuel, avec support complet des Packs HD.', 'Aktiviere 60-FPS-Patches und GameShark-Codes per Einzelschalter — inklusive voller HD-Texturpaket-Unterstützung.', 'Attiva patch 60 FPS e codici GameShark con interruttori singoli e supporto completo per Pacchetti Texture HD.', '60FPSパッチやチートコードをスイッチで個別ON/OFF。HDテクスチャパックにも対応。']],

    ['#recursos .feat-card:nth-child(8) h3', ['LAN Multiplayer (Radmin) & 2 Players', 'Multijugador LAN (Radmin) y 2 Jugadores', 'Multijoueur LAN (Radmin) & 2 Joueurs', 'LAN-Mehrspieler (Radmin) & 2 Spieler', 'Multigiocatore LAN (Radmin) e 2 Giocatori', 'LANマルチプレイ (Radmin) & 2人プレイ']],
    ['#recursos .feat-card:nth-child(8) p', ['Play LAN with friends over Radmin VPN at native 60 FPS (DEV9), or local split-screen with 2 controllers, Controller + Keyboard, or 4P Multitap.', 'Juega en LAN con amigos vía Radmin VPN a 60 FPS reales (DEV9), o pantalla dividida en el mismo PC con 2 mandos, Mando + Teclado o Multitap 4P.', 'Jouez en LAN avec vos amis via Radmin VPN à 60 FPS natifs (DEV9), ou en écran scindé avec 2 manettes, Manette + Clavier ou Multitap 4J.', 'Spiele LAN mit Freunden über Radmin VPN mit echten 60 FPS (DEV9) oder Splitscreen am PC mit 2 Controllern, Controller + Tastatur oder 4P-Multitap.', 'Gioca in LAN con amici via Radmin VPN a 60 FPS nativi (DEV9) o schermo diviso con 2 controller, Controller + Tastiera o Multitap 4P.', 'Radmin VPN経由のネイティブ60FPS LAN対戦、またはPC上での2人画面分割・4人マルチタップに対応。']],

    // Graphics Showcase
    ['#graficos .eyebrow', ['VISUAL QUALITY BEYOND ORIGINAL PS2', 'CALIDAD VISUAL SUPERIOR A LA PS2 ORIGINAL', 'QUALITÉ VISUELLE SUPÉRIEURE À LA PS2', 'GRAFIKQUALITÄT ÜBER ORIGINAL-PS2', 'QUALITÀ VISIVA SUPERIORE ALLA PS2', 'オリジナルPS2を超える映像美']],
    ['#graficos h2', ['Pick Your Resolution in 1 Click', 'Elige tu Resolución en 1 Clic', 'Choisissez votre Résolution en 1 Clic', 'Auflösung mit 1 Klick wählen', 'Scegli la Risoluzione in 1 Clic', '1クリックで解像度を選択']],
    ['#graficos .sec-head p', ['Compare native PCS5 graphics profiles and see what each level delivers on your GPU.', 'Compara los perfiles gráficos nativos de PCS5 y mira lo que ofrece cada nivel en tu GPU.', 'Comparez les profils graphiques natifs de PCS5 et voyez ce que chaque niveau offre.', 'Vergleiche native PCS5-Grafikprofile und sieh, was deine GPU leistet.', 'Confronta i profili grafici nativi di PCS5 e scopri cosa offre ogni livello.', 'PCS5のグラフィックプリセットを比較し、あなたのGPUに最適な設定を確認できます。']],
    ['#gfx-detail .gfx-stat:nth-child(1) span', ['Internal Resolution', 'Resolución Interna', 'Résolution Interne', 'Interne Auflösung', 'Risoluzione Interna', '内部解像度']],
    ['#gfx-detail .gfx-stat:nth-child(2) span', ['Active Filters', 'Filtros Activos', 'Filtres Actifs', 'Aktive Filter', 'Filtri Attivi', '適用フィルター']],
    ['#gfx-detail .gfx-stat:nth-child(3) span', ['Aspect & Patches', 'Proporción y Parches', 'Format & Patchs', 'Format & Patches', 'Formato e Patch', '画面比 & パッチ']],
    ['#gfx-detail .gfx-stat:nth-child(4) span', ['Recommended GPU', 'GPU Recomendada', 'GPU Recommandé', 'Empfohlene GPU', 'GPU Consigliata', '推奨GPU']],

    // Download Center
    ['#download .eyebrow', ['OFFICIAL DOWNLOAD', 'DESCARGA OFICIAL', 'TÉLÉCHARGEMENT OFFICIEL', 'OFFIZIELLER DOWNLOAD', 'DOWNLOAD UFFICIALE', '公式ダウンロード']],
    ['#download h2', ['Download PCS5 for Windows', 'Descarga PCS5 para Windows', 'Téléchargez PCS5 pour Windows', 'PCS5 für Windows herunterladen', 'Scarica PCS5 per Windows', 'Windows版 PCS5 をダウンロード']],
    ['#download .sec-head p', ['Modern single-file installer with everything bundled — just open, click Install and play.', 'Instalador moderno en un solo archivo con todo incluido — solo abre, haz clic en Instalar y juega.', 'Installateur moderne tout-en-un — ouvrez, cliquez sur Installer et jouez.', 'Moderner Ein-Datei-Installer mit allem an Bord — öffnen, installieren, spielen.', 'Installer moderno in un solo file con tutto incluso — apri, clicca Installa e gioca.', '必要なものをすべて同梱したモダンインストーラー。開いてインストールするだけですぐ遊べます。']],
    ['.dl-card-main .dl-badge', ['RECOMMENDED • WINDOWS 10 / 11 (64-BIT)', 'RECOMENDADO • WINDOWS 10 / 11 (64-BIT)', 'RECOMMANDÉ • WINDOWS 10 / 11 (64-BIT)', 'EMPFOHLEN • WINDOWS 10 / 11 (64-BIT)', 'CONSIGLIATO • WINDOWS 10 / 11 (64-BIT)', '推奨 • WINDOWS 10 / 11 (64-BIT)']],
    ['.dl-card-main h3', ['Modern PCS5 Installer', 'Instalador Moderno PCS5', 'Installateur Moderne PCS5', 'Moderner PCS5-Installer', 'Installer Moderno PCS5', 'モダン PCS5 インストーラー']],
    ['.dl-card-main .dl-desc', ['Includes PCS5 Console OS app, self-contained .NET 10 runtime, Vulkan 1.3 / DX12 engine, automatic shortcuts and built-in Auto-Updater.', 'Incluye la app PCS5 Console OS, runtime .NET 10 incluido, motor Vulkan 1.3 / DX12, accesos directos y Auto-Updater integrado.', 'Inclut PCS5 Console OS, runtime .NET 10 intégré, moteur Vulkan 1.3 / DX12, raccourcis et mise à jour automatique.', 'Enthält PCS5 Console OS, .NET 10 Runtime, Vulkan 1.3 / DX12 Engine, Verknüpfungen und Auto-Updater.', 'Include PCS5 Console OS, runtime .NET 10 integrato, motore Vulkan 1.3 / DX12, collegamenti e Auto-Updater.', 'PCS5本体、.NET 10ランタイム、Vulkan 1.3 / DX12エンジン、自動ショートカット、自動更新をすべて同梱。']],
    ['#main-download-btn', ['⬇ Download PCS5-Setup.exe', '⬇ Descargar PCS5-Setup.exe', '⬇ Télécharger PCS5-Setup.exe', '⬇ PCS5-Setup.exe laden', '⬇ Scarica PCS5-Setup.exe', '⬇ PCS5-Setup.exe をダウンロード']],
    ['.dl-card:not(.dl-card-main) .dl-badge', ['DEVELOPERS & RELEASES', 'DESARROLLADORES Y VERSIONES', 'DÉVELOPPEURS & VERSIONS', 'ENTWICKLER & RELEASES', 'SVILUPPATORI E RELEASE', '開発者・リリース履歴']],
    ['.dl-card:not(.dl-card-main) h3', ['Source Code & Releases', 'Código Fuente y Versiones', 'Code Source & Versions', 'Quellcode & Versionen', 'Codice Sorgente e Release', 'ソースコード＆リリース']],
    ['.dl-card:not(.dl-card-main) .dl-desc', ['Browse previous versions, release notes or build PCS5 directly from source with the .NET 10 SDK.', 'Accede a versiones anteriores, notas de lanzamiento o compila PCS5 desde el código fuente con .NET 10 SDK.', 'Consultez les anciennes versions, notes de mise à jour ou compilez PCS5 avec le SDK .NET 10.', 'Greife auf ältere Versionen zu oder kompiliere PCS5 direkt mit dem .NET 10 SDK.', 'Accedi alle versioni precedenti o compila PCS5 dal codice sorgente con .NET 10 SDK.', '過去のバージョンやリリースノートの確認、.NET 10 SDKでのソースビルドが可能。']],
    ['.dl-card:not(.dl-card-main) .btn-ghost', ['View All Releases on GitHub →', 'Ver Todas las Versiones en GitHub →', 'Voir toutes les versions sur GitHub →', 'Alle Releases auf GitHub ansehen →', 'Vedi tutte le Release su GitHub →', 'GitHubで全リリースを見る →']],
    ['.req-box div:nth-child(1)', [
      '<strong>Minimum Requirements:</strong> Windows 10 64-bit, 4-core CPU, Vulkan 1.2 / DX12 GPU, 4 GB RAM.',
      '<strong>Requisitos Mínimos:</strong> Windows 10 64-bit, CPU 4 núcleos, GPU Vulkan 1.2 / DX12, 4 GB RAM.',
      '<strong>Configuration Minimale :</strong> Windows 10 64-bit, CPU 4 cœurs, GPU Vulkan 1.2 / DX12, 4 Go RAM.',
      '<strong>Mindestanforderungen:</strong> Windows 10 64-Bit, 4-Kern-CPU, Vulkan 1.2 / DX12 GPU, 4 GB RAM.',
      '<strong>Requisiti Minimi:</strong> Windows 10 64-bit, CPU 4 core, GPU Vulkan 1.2 / DX12, 4 GB RAM.',
      '<strong>最小動作環境:</strong> Windows 10 64-bit、4コアCPU、Vulkan 1.2 / DX12 GPU、4 GB RAM。',
    ]],
    ['.req-box div:nth-child(2)', [
      '<strong>Recommended (1080p/4K 60 FPS):</strong> Windows 11 64-bit, GTX 1650 / RX 580 or better, 8 GB RAM, Xbox/DualSense controller.',
      '<strong>Recomendado (1080p/4K 60 FPS):</strong> Windows 11 64-bit, GTX 1650 / RX 580 o superior, 8 GB RAM, mando Xbox/DualSense.',
      '<strong>Recommandé (1080p/4K 60 FPS) :</strong> Windows 11 64-bit, GTX 1650 / RX 580 ou supérieur, 8 Go RAM, manette Xbox/DualSense.',
      '<strong>Empfohlen (1080p/4K 60 FPS):</strong> Windows 11 64-Bit, GTX 1650 / RX 580 oder besser, 8 GB RAM, Xbox/DualSense Controller.',
      '<strong>Consigliato (1080p/4K 60 FPS):</strong> Windows 11 64-bit, GTX 1650 / RX 580 o superiore, 8 GB RAM, controller Xbox/DualSense.',
      '<strong>推奨環境 (1080p/4K 60 FPS):</strong> Windows 11 64-bit、GTX 1650 / RX 580以上、8 GB RAM、Xbox/DualSenseコントローラー。',
    ]],

    // Tutorial Section
    ['#instalar .eyebrow', ['STEP-BY-STEP GUIDE • FROM ZERO TO 4K 60 FPS', 'GUÍA PASO A PASO • DE CERO A 4K 60 FPS', 'GUIDE ÉTAPE PAR ÉTAPE • DE ZÉRO À 4K 60 FPS', 'SCHRITT-FÜR-SCHRITT • VON NULL AUF 4K 60 FPS', 'GUIDA PASSO PASSO • DA ZERO A 4K 60 FPS', 'ステップガイド・導入から4K 60FPSまで']],
    ['#instalar h2', ['How to Install & Configure PCS5', 'Cómo Instalar y Configurar PCS5', 'Comment Installer et Configurer PCS5', 'So installierst & konfigurierst du PCS5', 'Come Installare e Configurare PCS5', 'PCS5 のインストールと設定方法']],
    ['#instalar .sec-head p', ['Pick a step below to follow the complete tutorial without getting stuck.', 'Elige una etapa abajo para seguir el tutorial completo sin trabarte.', 'Choisissez une étape ci-dessous pour suivre le guide complet.', 'Wähle unten einen Schritt für die komplette Anleitung.', 'Scegli un passaggio qui sotto per seguire la guida completa.', '下のタブから手順を選んで、迷わず導入を完了できます。']],
    ['.tut-pill[data-tut="install"]', ['1. Installation', '1. Instalación', '1. Installation', '1. Installation', '1. Installazione', '1. インストール']],
    ['.tut-pill[data-tut="bios"]', ['2. BIOS & Games', '2. BIOS y Juegos', '2. BIOS & Jeux', '2. BIOS & Spiele', '2. BIOS e Giochi', '2. BIOS・ゲーム']],
    ['.tut-pill[data-tut="controls"]', ['3. Controls & Graphics', '3. Mandos y Gráficos', '3. Manettes & Graphismes', '3. Controller & Grafik', '3. Controller e Grafica', '3. 操作・グラフィック']],
    ['.tut-pill[data-tut="multiplayer"]', ['4. LAN (Radmin) & 2 Players', '4. LAN (Radmin) y 2 Jugadores', '4. LAN (Radmin) & 2 Joueurs', '4. LAN (Radmin) & 2 Spieler', '4. LAN (Radmin) e 2 Giocatori', '4. LAN (Radmin)・2人プレイ']],

    // Tutorial Pane 1: Install
    ['.tut-pane[data-pane="install"] .step-card:nth-child(1) h3', ['Download PCS5-Setup.exe', 'Descarga PCS5-Setup.exe', 'Téléchargez PCS5-Setup.exe', 'PCS5-Setup.exe herunterladen', 'Scarica PCS5-Setup.exe', 'PCS5-Setup.exeを入手']],
    ['.tut-pane[data-pane="install"] .step-card:nth-child(1) p', ['Click <strong>Download PCS5-Setup.exe</strong> above. It already includes the emulator, <code>.NET 10</code> runtime and Vulkan 1.3 engine.', 'Haz clic en <strong>Descargar PCS5-Setup.exe</strong> arriba. Ya incluye el emulador, <code>.NET 10</code> y Vulkan 1.3.', 'Cliquez sur <strong>Télécharger PCS5-Setup.exe</strong>. Tout est inclus : émulateur, <code>.NET 10</code> et Vulkan 1.3.', 'Klicke oben auf <strong>PCS5-Setup.exe laden</strong>. Emulator, <code>.NET 10</code> und Vulkan 1.3 sind enthalten.', 'Clicca su <strong>Scarica PCS5-Setup.exe</strong>. Include emulatore, <code>.NET 10</code> e Vulkan 1.3.', '上のボタンからダウンロード。本体、<code>.NET 10</code>、Vulkan 1.3が同梱されています。']],
    ['.tut-pane[data-pane="install"] .step-card:nth-child(2) h3', ['Bypass Windows SmartScreen', 'Avanza Windows SmartScreen', 'Passer Windows SmartScreen', 'Windows SmartScreen bestätigen', 'Avanza su Windows SmartScreen', 'Windows SmartScreenを許可']],
    ['.tut-pane[data-pane="install"] .step-card:nth-child(2) p', ['Because PCS5 is a free indie open-source project, if Windows warns you, click <strong>More info → Run anyway</strong>.', 'Al ser un proyecto independiente gratuito, si Windows muestra aviso haz clic en <strong>Más información → Ejecutar de todas formas</strong>.', 'PCS5 étant un projet indépendant open-source, cliquez sur <strong>Informations complémentaires → Exécuter quand même</strong>.', 'Da PCS5 ein freies Indie-Projekt ist, klicke bei einer Windows-Warnung auf <strong>Weitere Informationen → Trotzdem ausführen</strong>.', 'Essendo un progetto open-source indipendente, clicca su <strong>Ulteriori informazioni → Esegui comunque</strong>.', '独立系オープンソースソフトのため警告が出た場合は、<strong>詳細情報 → 実行</strong>をクリックしてください。']],
    ['.tut-pane[data-pane="install"] .step-card:nth-child(3) h3', ['Install in 1 Click', 'Instala en 1 Clic', 'Installez en 1 Clic', 'Installation mit 1 Klick', 'Installa in 1 Clic', '1クリックでインストール']],
    ['.tut-pane[data-pane="install"] .step-card:nth-child(3) p', ['Choose your folder (default <code>%LocalAppData%\\PCS5</code>) and click <strong>Install Now</strong>. Updates automatically preserve your games and saves.', 'Elige la carpeta y haz clic en <strong>Instalar Ahora</strong>. Las actualizaciones preservan tus juegos y partidas.', 'Choisissez le dossier et cliquez sur <strong>Installer</strong>. Les mises à jour conservent vos jeux et sauvegardes.', 'Wähle den Ordner und klicke auf <strong>Jetzt installieren</strong>. Updates behalten Spiele und Spielstände.', 'Scegli la cartella e clicca <strong>Installa Ora</strong>. Gli aggiornamenti preservano giochi e salvataggi.', 'フォルダを選んで<strong>今すぐインストール</strong>をクリック。更新時もゲームとセーブは保護されます。']],

    // Tutorial Pane 2: BIOS & Games
    ['.tut-pane[data-pane="bios"] .step-card:nth-child(1) h3', ['Import Your PS2 BIOS', 'Importa tu BIOS de PS2', 'Importez votre BIOS PS2', 'PS2-BIOS importieren', 'Importa il tuo BIOS PS2', 'PS2 BIOSをインポート']],
    ['.tut-pane[data-pane="bios"] .step-card:nth-child(1) p', ['Open PCS5 → <strong>Settings (⚙️) → PS2 BIOS</strong> → click <strong>Import BIOS (.bin)</strong> and pick your 4 MB dump. Region flag is detected automatically.', 'Abre PCS5 → <strong>Ajustes (⚙️) → BIOS PS2</strong> → importa tu archivo <code>.bin</code> de 4 MB. La bandera de región aparece sola.', 'Ouvrez PCS5 → <strong>Paramètres (⚙️) → BIOS PS2</strong> → importez votre fichier <code>.bin</code> (4 Mo).', 'Öffne PCS5 → <strong>Einstellungen (⚙️) → PS2-BIOS</strong> → importiere deine 4-MB-<code>.bin</code>-Datei.', 'Apri PCS5 → <strong>Impostazioni (⚙️) → BIOS PS2</strong> → importa il file <code>.bin</code> da 4 MB.', 'PCS5の<strong>設定 → PS2 BIOS</strong>から4MBの<code>.bin</code>ファイルを選択します。']],
    ['.tut-pane[data-pane="bios"] .step-card:nth-child(2) h3', ['Add Your Games (.ISO / .CHD)', 'Añade tus Juegos (.ISO / .CHD)', 'Ajoutez vos Jeux (.ISO / .CHD)', 'Spiele hinzufügen (.ISO / .CHD)', 'Aggiungi i Giochi (.ISO / .CHD)', 'ゲームを追加 (.ISO / .CHD)']],
    ['.tut-pane[data-pane="bios"] .step-card:nth-child(2) p', ['Drop your games into <code>Games\\</code> or add any folder from your SSD/HDD under <strong>Settings → Game List</strong>.', 'Coloca tus juegos en <code>Games\\</code> o añade cualquier carpeta en <strong>Ajustes → Lista de Juegos</strong>.', 'Placez vos jeux dans <code>Games\\</code> ou ajoutez un dossier dans <strong>Paramètres → Liste des Jeux</strong>.', 'Lege Spiele in <code>Games\\</code> ab oder füge Ordner unter <strong>Einstellungen → Spieleliste</strong> hinzu.', 'Metti i giochi in <code>Games\\</code> o aggiungi una cartella in <strong>Impostazioni → Lista Giochi</strong>.', '<code>Games\\</code>フォルダに入れるか、<strong>設定 → ゲームリスト</strong>からフォルダを追加します。']],
    ['.tut-pane[data-pane="bios"] .step-card:nth-child(3) h3', ['3D Covers & CHD Compression', 'Carátulas 3D y Conversión CHD', 'Jaquettes 3D & Conversion CHD', '3D-Cover & CHD-Komprimierung', 'Copertine 3D e Conversione CHD', '3Dカバー & CHD圧縮']],
    ['.tut-pane[data-pane="bios"] .step-card:nth-child(3) p', ['3D covers download automatically. Save up to 55% disk space via <strong>Game Options → Convert .ISO → .CHD</strong>.', 'Las carátulas 3D se descargan solas. Ahorra hasta 55% de espacio con el conversor <code>.ISO → .CHD</code>.', 'Les jaquettes 3D se téléchargent seules. Gagnez jusqu\'à 55% d\'espace avec le convertisseur <code>.ISO → .CHD</code>.', '3D-Cover laden automatisch. Spare bis zu 55% Speicher mit dem <code>.ISO → .CHD</code> Konverter.', 'Le copertine 3D si scaricano da sole. Risparmia fino al 55% con il convertitore <code>.ISO → .CHD</code>.', '3Dカバーは自動取得。<strong>ゲーム設定 → .ISO → .CHD変換</strong>で容量を最大55%削減。']],

    // Tutorial Pane 3: Controls & Graphics
    ['.tut-pane[data-pane="controls"] .step-card:nth-child(1) h3', ['Plug In Your Controller', 'Conecta tu Mando', 'Branchez votre Manette', 'Controller verbinden', 'Collega il Controller', 'コントローラーを接続']],
    ['.tut-pane[data-pane="controls"] .step-card:nth-child(1) p', ['Connect <strong>DualSense (PS5)</strong>, <strong>Xbox</strong> or USB/Bluetooth pads. Works instantly — center button (<code>Guide / PS</code>) opens the Quick Menu.', 'Conecta tu <strong>DualSense</strong>, <strong>Xbox</strong> o USB/Bluetooth. El botón central (<code>Guide / PS</code>) abre el Menú Rápido.', 'Branchez <strong>DualSense</strong>, <strong>Xbox</strong> ou USB. Le bouton central (<code>Guide / PS</code>) ouvre le Menu Rapide.', 'Schließe <strong>DualSense</strong>, <strong>Xbox</strong> oder USB an. Die Mitteltaste (<code>Guide / PS</code>) öffnet das Schnellmenü.', 'Collega <strong>DualSense</strong>, <strong>Xbox</strong> o USB. Il tasto centrale (<code>Guide / PS</code>) apre il Menu Rapido.', '<strong>DualSense</strong>や<strong>Xbox</strong>を接続するだけで即動作。中央ボタンでクイックメニューが開きます。']],
    ['.tut-pane[data-pane="controls"] .step-card:nth-child(2) h3', ['Pick a Graphics Preset', 'Elige el Perfil Gráfico', 'Choisissez un Préréglage', 'Grafikprofil wählen', 'Scegli il Profilo Grafico', '画質プリセットを選択']],
    ['.tut-pane[data-pane="controls"] .step-card:nth-child(2) p', ['Go to <strong>Settings → Graphics</strong> and click <strong>3x PS5 Remaster (1080p)</strong> for GTX 1650/RX 570 or <strong>6x 4K UHD</strong> for stronger GPUs.', 'Ve a <strong>Ajustes → Gráficos</strong> y elige <strong>3x PS5 Remaster (1080p)</strong> o <strong>6x 4K UHD</strong> según tu GPU.', 'Allez dans <strong>Paramètres → Graphismes</strong> et choisissez <strong>3x (1080p)</strong> ou <strong>6x 4K UHD</strong>.', 'Wähle unter <strong>Einstellungen → Grafik</strong> <strong>3x (1080p)</strong> oder <strong>6x 4K UHD</strong>.', 'Vai in <strong>Impostazioni → Grafica</strong> e scegli <strong>3x (1080p)</strong> o <strong>6x 4K UHD</strong>.', '<strong>設定 → グラフィック</strong>から<strong>3x (1080p)</strong>または<strong>6x 4K UHD</strong>を選択。']],
    ['.tut-pane[data-pane="controls"] .step-card:nth-child(3) h3', ['In-Game Hotkeys', 'Atajos en el Juego', 'Raccourcis en Jeu', 'In-Game-Tastenkürzel', 'Scorciatoie in Gioco', 'ゲーム内ショートカット']],
    ['.tut-pane[data-pane="controls"] .step-card:nth-child(3) p', ['<code>Guide / PS</code> or <code>Esc</code> Quick Menu • <code>F8</code> 30s Clip • <code>F6</code> Turbo • <code>F4</code> Slow-Mo • <code>F11</code> Fullscreen.', '<code>Guide / PS</code> o <code>Esc</code> Menú Rápido • <code>F8</code> Clip 30s • <code>F6</code> Turbo • <code>F4</code> Cámara Lenta • <code>F11</code> Pantalla Completa.', '<code>Guide / PS</code> ou <code>Esc</code> Menu Rapide • <code>F8</code> Clip 30s • <code>F6</code> Turbo • <code>F4</code> Ralenti • <code>F11</code> Plein Écran.', '<code>Guide / PS</code> oder <code>Esc</code> Schnellmenü • <code>F8</code> 30s-Clip • <code>F6</code> Turbo • <code>F4</code> Zeitlupe • <code>F11</code> Vollbild.', '<code>Guide / PS</code> o <code>Esc</code> Menu Rapido • <code>F8</code> Clip 30s • <code>F6</code> Turbo • <code>F4</code> Rallentatore • <code>F11</code> Schermo Intero.', '<code>Guide / PS</code>・<code>Esc</code> クイックメニュー • <code>F8</code> 30秒録画 • <code>F6</code> ターボ • <code>F4</code> スロー • <code>F11</code> 全画面。']],

    // Tutorial Pane 4: Multiplayer
    ['.tut-pane[data-pane="multiplayer"] .step-card:nth-child(1) h3', ['LAN with Friends (Radmin VPN)', 'LAN con Amigos (Radmin VPN)', 'LAN avec Amis (Radmin VPN)', 'LAN mit Freunden (Radmin VPN)', 'LAN con Amici (Radmin VPN)', 'フレンドとLAN対戦 (Radmin VPN)']],
    ['.tut-pane[data-pane="multiplayer"] .step-card:nth-child(1) p', ['Join the same <strong>Radmin VPN</strong> network with friends. In PCS5 open <strong>🌐 Multiplayer → LAN (Radmin VPN)</strong> — your Radmin adapter is auto-detected.', 'Entra con tus amigos a la misma red de <strong>Radmin VPN</strong>. En PCS5 abre <strong>🌐 Multijugador → LAN (Radmin VPN)</strong>.', 'Rejoignez le même réseau <strong>Radmin VPN</strong>. Dans PCS5 ouvrez <strong>🌐 Multijoueur → LAN (Radmin VPN)</strong>.', 'Tritt demselben <strong>Radmin VPN</strong>-Netzwerk bei. Öffne in PCS5 <strong>🌐 Mehrspieler → LAN (Radmin VPN)</strong>.', 'Entra nella stessa rete <strong>Radmin VPN</strong>. In PCS5 apri <strong>🌐 Multigiocatore → LAN (Radmin VPN)</strong>.', 'フレンドと同じ<strong>Radmin VPN</strong>に参加し、PCS5の<strong>🌐 マルチプレイ → LAN</strong>を開きます。']],
    ['.tut-pane[data-pane="multiplayer"] .step-card:nth-child(2) h3', ['Enable LAN Adapter (DEV9)', 'Activa el Adaptador LAN (DEV9)', 'Activez l\'Adaptateur LAN (DEV9)', 'LAN-Adapter aktivieren (DEV9)', 'Attiva Adattatore LAN (DEV9)', 'LANアダプタ有効化 (DEV9)']],
    ['.tut-pane[data-pane="multiplayer"] .step-card:nth-child(2) p', ['Click <strong>⚡ Enable &amp; Save LAN</strong> (install <strong>Npcap</strong> and pick <code>PCAP Switched</code> for auto LAN discovery). Then host/join in-game!', 'Haz clic en <strong>⚡ Activar y Guardar LAN</strong> (instala <strong>Npcap</strong> y usa <code>PCAP Switched</code>). ¡Luego crea o entra a la sala en el juego!', 'Cliquez sur <strong>⚡ Activer LAN</strong> (installez <strong>Npcap</strong> et choisissez <code>PCAP Switched</code>). Rejoignez la salle dans le jeu !', 'Klicke auf <strong>⚡ LAN aktivieren</strong> (installiere <strong>Npcap</strong> für <code>PCAP Switched</code>) und starte im Spiel!', 'Clicca <strong>⚡ Attiva LAN</strong> (installa <strong>Npcap</strong> e usa <code>PCAP Switched</code>), poi entra in partita!', '<strong>⚡ LANを有効化して保存</strong>をクリック（自動検出には<strong>Npcap</strong>＋<code>PCAP Switched</code>推奨）。']],
    ['.tut-pane[data-pane="multiplayer"] .step-card:nth-child(3) h3', ['2 Players on One PC', '2 Jugadores en el Mismo PC', '2 Joueurs sur le Même PC', '2 Spieler an einem PC', '2 Giocatori sullo Stesso PC', 'PC1台で2人プレイ']],
    ['.tut-pane[data-pane="multiplayer"] .step-card:nth-child(3) p', ['Open the <strong>🎮 2 Players on PC</strong> tab and pick <strong>2 Controllers</strong>, <strong>Controller + Keyboard</strong>, or <strong>4P Multitap</strong> in 1 click.', 'En la pestaña <strong>🎮 2 Jugadores en PC</strong>, elige <strong>2 Mandos</strong>, <strong>Mando + Teclado</strong> o <strong>Multitap 4P</strong> en 1 clic.', 'Dans l\'onglet <strong>🎮 2 Joueurs sur PC</strong>, choisissez <strong>2 Manettes</strong>, <strong>Manette + Clavier</strong> ou <strong>Multitap 4J</strong>.', 'Wähle im Tab <strong>🎮 2 Spieler am PC</strong> mit 1 Klick <strong>2 Controller</strong>, <strong>Controller + Tastatur</strong> oder <strong>4P-Multitap</strong>.', 'Nella scheda <strong>🎮 2 Giocatori su PC</strong> scegli <strong>2 Controller</strong>, <strong>Controller + Tastiera</strong> o <strong>Multitap 4P</strong>.', '<strong>🎮 PCで2人プレイ</strong>タブで<strong>2コントローラー</strong>、<strong>コントローラー＋キーボード</strong>、<strong>4Pマルチタップ</strong>を1クリック設定。']],

    // FAQ
    ['#faq .eyebrow', ['FREQUENTLY ASKED QUESTIONS', 'PREGUNTAS FRECUENTES', 'QUESTIONS FRÉQUENTES', 'HÄUFIGE FRAGEN', 'DOMANDE FREQUENTI', 'よくある質問']],
    ['#faq h2', ['Common Questions', 'Preguntas Comunes', 'Questions Courantes', 'Häufige Fragen', 'Domande Comuni', 'よくある質問']],
    ['#faq .faq-item:nth-child(1) summary', ['Does PCS5 come with PlayStation 2 games or BIOS?', '¿PCS5 incluye juegos o BIOS de PlayStation 2?', 'PCS5 inclut-il des jeux ou un BIOS PlayStation 2 ?', 'Enthält PCS5 PlayStation-2-Spiele oder BIOS?', 'PCS5 include giochi o BIOS PlayStation 2?', 'PCS5にPS2ゲームやBIOSは含まれますか？']],
    ['#faq .faq-item:nth-child(1) p', ['No. For copyright reasons (just like PCSX2, DuckStation and RPCS3), you must provide your own PS2 BIOS dump and your own game files (<code>.iso</code> / <code>.chd</code>).', 'No. Por derechos de autor (como PCSX2, DuckStation y RPCS3), debes usar tu propia BIOS de PS2 y tus propios juegos (<code>.iso</code> / <code>.chd</code>).', 'Non. Pour des raisons de droits d\'auteur (comme PCSX2, DuckStation et RPCS3), vous devez utiliser votre propre BIOS PS2 et vos jeux (<code>.iso</code> / <code>.chd</code>).', 'Nein. Aus Urheberrechtsgründen (wie bei PCSX2, DuckStation und RPCS3) musst du dein eigenes PS2-BIOS und eigene Spiele (<code>.iso</code> / <code>.chd</code>) verwenden.', 'No. Per motivi di copyright (come PCSX2, DuckStation e RPCS3), devi usare il tuo BIOS PS2 e i tuoi giochi (<code>.iso</code> / <code>.chd</code>).', 'いいえ。著作権法上（PCSX2やDuckStationと同様）、ご自身のPS2実機から吸い出したBIOSとゲームデータ（<code>.iso</code> / <code>.chd</code>）をご用意ください。']],
    ['#faq .faq-item:nth-child(2) summary', ['Do I need to install .NET or extra drivers?', '¿Necesito instalar .NET o controladores extra?', 'Dois-je installer .NET ou des pilotes supplémentaires ?', 'Muss ich .NET oder zusätzliche Treiber installieren?', 'Devo installare .NET o driver aggiuntivi?', '.NETや追加ドライバのインストールは必要ですか？']],
    ['#faq .faq-item:nth-child(2) p', ['No! <code>PCS5-Setup.exe</code> is fully <em>self-contained</em> (bundles .NET 10) and uses Windows 10/11 native WebView2. Just keep your GPU driver updated for Vulkan 1.3.', '¡No! <code>PCS5-Setup.exe</code> ya incluye .NET 10 y usa WebView2 nativo de Windows 10/11. Solo ten actualizado el driver de tu GPU para Vulkan 1.3.', 'Non ! <code>PCS5-Setup.exe</code> inclut .NET 10 et utilise WebView2 natif de Windows 10/11. Gardez simplement votre pilote GPU à jour pour Vulkan 1.3.', 'Nein! <code>PCS5-Setup.exe</code> enthält .NET 10 und nutzt Windows WebView2. Halte nur deinen GPU-Treiber für Vulkan 1.3 aktuell.', 'No! <code>PCS5-Setup.exe</code> include .NET 10 e usa WebView2 nativo di Windows 10/11. Tieni aggiornato il driver GPU per Vulkan 1.3.', 'いいえ！<code>PCS5-Setup.exe</code>は.NET 10を同梱しており、Windows標準のWebView2を使用します。GPUドライバだけ最新にしてください。']],
    ['#faq .faq-item:nth-child(3) summary', ['Which controllers work best with PCS5?', '¿Qué mandos funcionan mejor en PCS5?', 'Quelles manettes fonctionnent le mieux avec PCS5 ?', 'Welche Controller funktionieren am besten?', 'Quali controller funzionano meglio con PCS5?', 'どのコントローラーに対応していますか？']],
    ['#faq .faq-item:nth-child(3) p', ['<strong>DualSense (PS5)</strong>, <strong>DualShock 4</strong>, <strong>Xbox One / Series</strong>, <strong>Switch Pro</strong> and generic USB pads work out of the box. The center button (Guide / PS) opens the Quick Menu anywhere.', '<strong>DualSense (PS5)</strong>, <strong>DualShock 4</strong>, <strong>Xbox One / Series</strong>, <strong>Switch Pro</strong> y mandos USB funcionan automáticamente. El botón central (Guide / PS) abre el Menú Rápido.', '<strong>DualSense (PS5)</strong>, <strong>DualShock 4</strong>, <strong>Xbox One / Series</strong>, <strong>Switch Pro</strong> et manettes USB fonctionnent immédiatement.', '<strong>DualSense (PS5)</strong>, <strong>DualShock 4</strong>, <strong>Xbox One / Series</strong>, <strong>Switch Pro</strong> und USB-Controller funktionieren sofort.', '<strong>DualSense (PS5)</strong>, <strong>DualShock 4</strong>, <strong>Xbox One / Series</strong>, <strong>Switch Pro</strong> e controller USB funzionano subito.', '<strong>DualSense (PS5)</strong>、<strong>DualShock 4</strong>、<strong>Xbox</strong>、<strong>Switch Pro</strong>および汎用USBコントローラーに即対応。']],
    ['#faq .faq-item:nth-child(4) summary', ['Will I lose my saves if I update or uninstall PCS5?', '¿Perderé mis partidas si actualizo o desinstalo PCS5?', 'Vais-je perdre mes sauvegardes lors d\'une mise à jour ?', 'Gehen meine Spielstände bei Updates verloren?', 'Perderò i salvataggi se aggiorno o disinstallo PCS5?', '更新やアンインストールでセーブデータは消えますか？']],
    ['#faq .faq-item:nth-child(4) p', ['No. Both the PCS5 updater and uninstaller completely preserve your <code>Games\\</code> and <code>data\\</code> folders (Memory Cards, Save States, covers, clips and profile).', 'No. Tanto el actualizador como el desinstalador preservan por completo tus carpetas <code>Games\\</code> y <code>data\\</code> (Memory Cards, Save States, clips y perfil).', 'Non. La mise à jour et la désinstallation conservent intégralement vos dossiers <code>Games\\</code> et <code>data\\</code>.', 'Nein. Sowohl Updater als auch Deinstaller behalten deine Ordner <code>Games\\</code> und <code>data\\</code> vollständig.', 'No. Sia l\'aggiornamento che la disinstallazione preservano integralmente le cartelle <code>Games\\</code> e <code>data\\</code>.', 'いいえ。アップデータもアンインストーラーも<code>Games\\</code>と<code>data\\</code>（セーブ・ステート・プロフィール）を完全に保護します。']],

    // Footer
    ['.footer .legal', [
      'PCS5 is not affiliated with Sony Interactive Entertainment Inc. PlayStation, PS2 and PS5 are registered trademarks of Sony. This software does not distribute copyrighted BIOS or games.',
      'PCS5 no está afiliado a Sony Interactive Entertainment Inc. PlayStation, PS2 y PS5 son marcas registradas de Sony. Este software no distribuye BIOS ni juegos.',
      'PCS5 n\'est pas affilié à Sony Interactive Entertainment Inc. PlayStation, PS2 et PS5 sont des marques déposées de Sony. Ce logiciel ne distribue ni BIOS ni jeux.',
      'PCS5 steht in keiner Verbindung zu Sony Interactive Entertainment Inc. PlayStation, PS2 und PS5 sind Marken von Sony. Diese Software verteilt weder BIOS noch Spiele.',
      'PCS5 non è affiliato a Sony Interactive Entertainment Inc. PlayStation, PS2 e PS5 sono marchi registrati di Sony. Questo software non distribuisce BIOS o giochi.',
      'PCS5はソニー・インタラクティブエンタテインメントとは無関係です。PlayStation、PS2、PS5は同社の登録商標です。本ソフトはBIOSやゲームを配布しません。',
    ]],
  ];

  function applySiteLang(lang) {
    if (lang !== 'pt-BR' && IDX[lang] === undefined) lang = 'pt-BR';
    document.documentElement.lang = lang;
    try { localStorage.setItem('pcs5-site-lang', lang); } catch {}
    const sel = document.getElementById('site-lang');
    if (sel && sel.value !== lang) sel.value = lang;

    const idx = IDX[lang];
    for (const [selector, translations] of BLOCKS) {
      const el = document.querySelector(selector);
      if (!el) continue;
      if (el.__pcs5PtHtml === undefined) el.__pcs5PtHtml = el.innerHTML;
      if (lang === 'pt-BR') {
        el.innerHTML = el.__pcs5PtHtml;
      } else if (idx !== undefined && translations[idx]) {
        el.innerHTML = translations[idx];
      }
    }
  }

  function detectInitialLang() {
    try {
      const saved = localStorage.getItem('pcs5-site-lang');
      if (saved && (saved === 'pt-BR' || LANGS.includes(saved))) return saved;
    } catch {}
    const nav = (navigator.language || 'pt-BR').toLowerCase();
    if (nav.startsWith('pt')) return 'pt-BR';
    if (nav.startsWith('es')) return 'es-ES';
    if (nav.startsWith('fr')) return 'fr-FR';
    if (nav.startsWith('de')) return 'de-DE';
    if (nav.startsWith('it')) return 'it-IT';
    if (nav.startsWith('ja')) return 'ja-JP';
    return 'en-US';
  }

  const sel = document.getElementById('site-lang');
  if (sel) sel.addEventListener('change', (e) => applySiteLang(e.target.value));
  applySiteLang(detectInitialLang());
})();
