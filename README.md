<div align="center">

<img src="docs/assets/pcs5-hero-banner.jpg" alt="PCS5 — Next-Gen PlayStation 2 Emulator" width="100%" />

<br /><br />

<img src="docs/assets/pcs5-icon.png" alt="PCS5 Icon" width="84" />

# PCS5 — PlayStation 2 & PlayStation 3 Emulator • Console OS

**Jogue clássicos de PlayStation 2 e PlayStation 3 em 1080p, 1440p e 4K UHD com a experiência completa de um console PlayStation 5 no Windows.**

<p>
  <a href="https://github.com/Silxyst/PCS5/releases/latest">
    <img src="https://img.shields.io/badge/RELEASE-v2.1.0-0070D1?style=for-the-badge&logo=playstation&logoColor=white" alt="Release v2.1.0" />
  </a>
  <img src="https://img.shields.io/badge/WINDOWS-10%20%7C%2011%20x64-0078D6?style=for-the-badge&logo=windows11&logoColor=white" alt="Windows 10/11 x64" />
  <img src="https://img.shields.io/badge/BACKEND-VULKAN%201.3%20%E2%80%A2%20DX12-AC162C?style=for-the-badge&logo=vulkan&logoColor=white" alt="Vulkan 1.3 & DX12" />
  <img src="https://img.shields.io/badge/.NET-10.0%20SELF--CONTAINED-512BD4?style=for-the-badge&logo=dotnet&logoColor=white" alt=".NET 10" />
  <img src="https://img.shields.io/badge/RETROACHIEVEMENTS-NATIVO-F5C451?style=for-the-badge&logo=trophy&logoColor=000000" alt="RetroAchievements Nativo" />
  <a href="LICENSE">
    <img src="https://img.shields.io/badge/LICENSE-MIT-22C55E?style=for-the-badge" alt="MIT License" />
  </a>
</p>

<p>
  <a href="https://silxyst.github.io/PCS5/">
    <img src="https://img.shields.io/badge/%F0%9F%8C%90%20SITE%20OFICIAL%20PCS5-0070D1?style=for-the-badge" alt="Site Oficial PCS5" />
  </a>
  <a href="https://github.com/Silxyst/PCS5/releases/latest/download/PCS5-Setup.exe">
    <img src="https://img.shields.io/badge/%E2%AC%87%20BAIXAR%20PCS5--SETUP.EXE%20(WINDOWS)-00A8E8?style=for-the-badge" alt="Baixar PCS5-Setup.exe" />
  </a>
  <a href="https://github.com/Silxyst/PCS5/releases/latest/download/PCS5-RemotePlay.apk">
    <img src="https://img.shields.io/badge/%F0%9F%93%B1%20PCS5%20REMOTE%20PLAY%20APK%20(ANDROID%20%26%20TV%20BOX)-2EE59D?style=for-the-badge&logo=android&logoColor=000000" alt="Baixar PCS5-RemotePlay.apk" />
  </a>
</p>

<p>
  <a href="#-galeria-visual">Galeria</a> •
  <a href="#-recursos-principais">Recursos</a> •
  <a href="#-ps2-original-vs-pcs5-remaster">Comparativo 4K</a> •
  <a href="#-instala%C3%A7%C3%A3o-r%C3%A1pida">Instalação</a> •
  <a href="#-estrutura-de-pastas">Pastas</a> •
  <a href="#-arquitetura-do-sistema">Arquitetura</a> •
  <a href="#-solu%C3%A7%C3%A3o-de-problemas">Troubleshooting</a> •
  <a href="#-roadmap">Roadmap</a>
</p>

</div>

---

> [!IMPORTANT]
> O **PCS5** é um emulador focado em **experiência real de console na TV ou no monitor**, controlado 100% pelo controle **DualSense**, **Xbox** ou **Switch Pro**, com instalador moderno próprio (`PCS5-Setup.exe`) em arquivo único que já inclui o `.NET 10` e o motor gráfico **Vulkan 1.3 / DirectX 12**.

> [!TIP]
> **🆕 Novidades da v2.1.0 (PCS5 REMOTE PLAY PRO — ANDROID & TV BOX):** Novo aplicativo oficial **`PCS5-RemotePlay.apk`** (`2.8 MB`, universal para Celular Android 7–15 e qualquer TV Box) + servidor **Remote Play embutido no `PCS5.exe`** com descoberta automática na rede Wi-Fi e suporte a **Radmin VPN** • Jogue toda sua biblioteca de **PS2 e PS3 do PC** ao vivo no celular ou TV Box (até 60 FPS) com **DualSense virtual completo (2 analógicos 360°, 3 layouts, opacidade e vibração)**, **Gamepad Bluetooth/USB** (DualSense, Xbox, Gamesir, Ipega), **Menu Rápido PS5 (F9)**, **5 Slots de Save State**, **Rewind 6s**, **Câmera Lenta**, **5 Temas PS5** e **Favoritos**! Tudo isso somado ao suporte nativo **PS2 + PS3 4K**, **Modo Fácil & Pro**, **Troféus Reais com Platina** e **Multi-Perfil estilo Netflix**.

---

## 🖼️ Galeria Visual

<table>
  <tr>
    <td align="center" width="50%">
      <img src="docs/assets/screenshots/pcs5-home.png" alt="Tela Inicial PS5 & Cartões de Atividade" width="100%" />
      <br />
      <sub><b>Tela Inicial PS5 & Game Hub</b> — Carrossel de jogos PS2, progresso de troféus, pop-up dourado ao vivo e navegação 100% pelo controle.</sub>
    </td>
    <td align="center" width="50%">
      <img src="docs/assets/screenshots/pcs5-profile.png" alt="Perfil Personalizável Discord x PS5" width="100%" />
      <br />
      <sub><b>Perfil Personalizável (Discord × PS5)</b> — Estúdio em 3 colunas com molduras de avatar, estilos de nome, paleta de cores, jogo favorito e atividade recente.</sub>
    </td>
  </tr>
  <tr>
    <td align="center" width="50%">
      <img src="docs/assets/screenshots/pcs5-settings.png" alt="Central de Configurações Nativas PS5" width="100%" />
      <br />
      <sub><b>Central de Configurações Completa</b> — Gráficos Vulkan até 8x (5K), OSD, BIOS com bandeiras de região, Memory Cards e controles.</sub>
    </td>
    <td align="center" width="50%">
      <img src="docs/assets/screenshots/pcs5-store.png" alt="Catálogo & Loja Integrada" width="100%" />
      <br />
      <sub><b>Catálogo & Loja Integrada</b> — Capas 3D automáticas, patches 60 FPS oficiais, pacotes de texturas HD, temas e mídia do Game Hub.</sub>
    </td>
  </tr>
</table>

---

## ✨ Recursos Principais

<table>
  <tr>
    <td width="50%" valign="top">
      <h3>🎮 Interface & Console OS PS5</h3>
      <ul>
        <li><b>Tela Inicial & Game Hub:</b> carrossel de capas 3D, música tema por jogo, vídeo de fundo em loop e intro de inicialização estilo console.</li>
        <li><b>Papel de Parede Personalizado (Live Wallpapers):</b> use qualquer imagem, GIF animado ou vídeo em loop (<code>.mp4</code>, <code>.webm</code>, <code>.mkv</code>, <code>.mov</code>) — ou aplique prints e clipes de 30s com 1 clique direto da Galeria de Mídia.</li>
        <li><b>100% Navegável por Controle:</b> DualSense, Xbox, Switch e USB com ícones dinâmicos e botão central (Guide / PS) abrindo o Menu Rápido.</li>
        <li><b>Menu Rápido por Cima do Jogo:</b> pausa nativa no frame exato sem fechar a janela, Save/Load States (Slots 1–5), Câmera Lenta (<code>F4</code>), Turbo (<code>F6</code>) e Reiniciar (<code>F10</code>).</li>
        <li><b>7 Idiomas Offline &amp; Bandeja do Windows:</b> PT-BR, English, Español, Français, Deutsch, Italiano e 日本語 + ícone oficial nos ícones ocultos do Windows com menu escuro PS5.</li>
        <li><b>Multi-Perfil no Boot (Estilo Netflix / Crunchyroll) &amp; Estúdio Nitro:</b> tela <em>"Quem está jogando?"</em> com perfis independentes (Memory Card Slot 1 próprio, idioma, tema, papel de parede, gráficos, favoritos e RetroAchievements) + Estúdio de Perfil Discord Nitro × PS5 (10 decorações de avatar, 6 nameplates, 9 estilos de nome, banner GIF/vídeo e links sociais).</li>
        <li><b>LED RGB DualSense Nativo:</b> sincronização da barra de luz RGB do controle PS5 com o tema do console e flash dourado ao conquistar troféus.</li>
      </ul>
    </td>
    <td width="50%" valign="top">
      <h3>⚡ Gráficos & Desempenho (Vulkan 1.3)</h3>
      <ul>
        <li><b>Perfis Gráficos 1-Clique:</b> <code>Original 1x</code>, <code>HD 2x</code>, <code>PS5 Remaster 3x (1080p ★)</code>, <code>Ultra QHD 4x</code> e <code>4K UHD 6x</code> (até <b>8x / 5K</b>).</li>
        <li><b>Qualidade Remaster:</b> Widescreen 16:9, No-Interlacing, Anisotrópico 16x, FXAA, <b>AMD FidelityFX CAS</b>, Anti-Blur e pré-carregamento completo de texturas.</li>
        <li><b>Perfis Individuais por Jogo:</b> defina resolução, renderizador, Widescreen, No-Interlacing e Cheats exclusivos para cada título.</li>
        <li><b>Pacotes de Texturas HD:</b> instalação automática via <code>.zip</code> direto em <code>textures/&lt;SERIAL&gt;/replacements</code>.</li>
        <li><b>GameDB Automático:</b> correções oficiais por jogo para mais de 2.600 títulos (GTA San Andreas, God of War, NFSU2, Shadow of the Colossus).</li>
      </ul>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <h3>🏆 Online, Mídia & Comunidade</h3>
      <ul>
        <li><b>RetroAchievements Nativo:</b> login integrado, painel de conquistas por jogo e <b>Pop-up animado estilo PS5</b> com som de troféu (Bronze, Prata, Ouro, Platina).</li>
        <li><b>Gravação de Clipes 30s (Botão Create / <code>F8</code>):</b> grava vídeo <code>.mp4</code> (H.264 via Windows Media Foundation) direto para a Galeria de Mídia.</li>
        <li><b>Cartões de Atividade PS5 Reais:</b> salve fases/momentos favoritos com miniatura e pule direto do Game Hub para aquele segundo exato.</li>
        <li><b>Multiplayer LAN (Radmin VPN) &amp; 2 Jogadores no PC:</b> adaptador de rede PS2 (DEV9) nativo a 60 FPS sem lag com detecção automática do Radmin VPN, além de modo Tela Dividida (2 Controles, Controle + Teclado e Multitap 4P).</li>
        <li><b>Discord Rich Presence Oficial PCS5:</b> exibe o nome PCS5, capa 3D real do jogo PS2, ícone oficial, resolução Vulkan, timer e botões clicáveis no Discord.</li>
        <li><b>Compatibilidade OBS Studio (60 FPS):</b> janela única limpa na barra de tarefas + modo dedicado de Captura de Jogo Vulkan nativa para lives e gravações.</li>
      </ul>
    </td>
    <td width="50%" valign="top">
      <h3>🛠️ Ferramentas Profissionais Embutidas</h3>
      <ul>
        <li><b>Conversor <code>.ISO → .CHD</code>:</b> compacta jogos de 4,3 GB para ~1,8 GB (economia de 40%–60%) direto pelas Opções do Jogo sem perda de FPS.</li>
        <li><b>Navegador Visual de Memory Cards (<code>.ps2</code>):</b> leitor binário real que lista os saves dentro de <code>Mcd001.ps2</code> e cria backups em 1 clique.</li>
        <li><b>Biblioteca de Cheats ON/OFF:</b> ligue e desligue patches 60 FPS e códigos GameShark / Action Replay por switch sem editar <code>.pnach</code> na mão.</li>
        <li><b>Cloud Sync de Saves:</b> sincronização bidirecional automática com Google Drive, OneDrive ou Dropbox.</li>
        <li><b>Auto-Updater & Instalador Moderno:</b> atualize o PCS5 em 1 clique com proteção total de jogos e saves.</li>
      </ul>
    </td>
  </tr>
</table>

---

## 📊 PS2 Original vs PCS5 Remaster

| Característica | PlayStation 2 Original (2000) | PCS5 Console OS (Vulkan 1.3) |
| :--- | :---: | :---: |
| **Resolução Interna** | 480i / 480p (1x) | **Até 8x (2880p 5K) • Padrão 1080p / 4K** |
| **Proporção de Tela** | 4:3 com bordas pretas | **16:9 Widescreen nativo via patches** |
| **Nitidez & Texturas** | Entrelaçado com blur e serrilhado | **Anisotrópico 16x + AMD CAS + Anti-Blur + Texturas HD** |
| **Troféus & Conquistas** | Não possui | **RetroAchievements + Pop-up animado PS5 + LED DualSense** |
| **Clipes & Capturas** | Não possui | **Clipes 30s em `.mp4` (`F8`) + Galeria de Mídia** |
| **Save States & Fases** | Apenas Memory Card 8 MB | **Memory Card + Save States + Cartões de Atividade + Cloud Sync** |
| **Tamanho das Imagens** | ~4,3 GB por `.ISO` | **Conversor `.ISO → .CHD` embutido (~1,8 GB)** |
| **Personalização &amp; Idiomas** | Menu fixo padrão | **Live Wallpapers (Foto/GIF/Vídeo) + 7 Idiomas + Bandeja do Windows** |
| **Contas &amp; Perfis** | Não possui | **Multi-Perfil estilo Netflix ("Quem está jogando?") + Estúdio Discord Nitro × PS5** |
| **Streaming &amp; Discord** | Não possui | **OBS Studio Vulkan 60 FPS + Discord Rich Presence Oficial (Capas 3D)** |

---

## 🚀 Tutorial Passo a Passo — Instalação & Configuração

> [!TIP]
> **Não precisa instalar .NET nem configurar nada manualmente.** O instalador `PCS5-Setup.exe` já inclui o aplicativo, o runtime `.NET 10` e o motor gráfico **Vulkan 1.3 / DX12** prontos para Windows 10 e Windows 11 (64-bit).

### 1️⃣ Instalação no Windows
1. Baixe o **`PCS5-Setup.exe`** na aba **[Releases](https://github.com/Silxyst/PCS5/releases/latest)** ou no **[Site Oficial](https://silxyst.github.io/PCS5/)**.
2. Execute o instalador. *(Se o Windows SmartScreen exibir aviso por ser um projeto independente, clique em **Mais informações → Executar assim mesmo**.)*
3. Clique em **Instalar Agora** — o PCS5 instala em `%LocalAppData%\PCS5` sem exigir administrador e cria o atalho na Área de Trabalho. Atualizações futuras preservam seus jogos (`Games\`) e saves (`data\`).

### 2️⃣ Configurando BIOS e Jogos (`.ISO` / `.CHD`)
1. Abra o **PCS5**, clique em **Configurações (⚙️) → BIOS PS2** e importe sua própria **BIOS de PS2** (`.bin` de 4 MB). A região e a bandeira são detectadas automaticamente.
2. Coloque seus jogos (`.iso` ou `.chd`) na pasta `Games\` (ou adicione qualquer pasta do seu HD/SSD em **Configurações → Lista de Jogos**).
3. As capas 3D são baixadas automaticamente. Para economizar até **55% de espaço em disco**, use o conversor **`.ISO → .CHD`** embutido em *Opções do Jogo*.

### 3️⃣ Controles e Gráficos 1080p / 4K
1. Conecte seu controle **DualSense (PS5)**, **Xbox** ou USB/Bluetooth — ele funciona automaticamente nos menus e nos jogos.
2. Vá em **Configurações → Gráficos** e escolha um preset em 1 clique: **3x PS5 Remaster (1080p ★)** para GPUs intermediárias (GTX 1650 / RX 570) ou **6x 4K UHD** para placas mais fortes.
3. Durante o jogo, aperte o **botão central do controle (`Guide` / `PS`)** ou **`Esc` / `F9`** para abrir o **Menu Rápido** por cima do jogo sem fechar a partida.

### 4️⃣ Multiplayer LAN (Radmin VPN) & 2 Jogadores no Mesmo PC
- **LAN com Amigos (Radmin VPN):** entre na mesma sala do **[Radmin VPN](https://www.radmin-vpn.com/)** → no PCS5 abra **🌐 Multiplayer → LAN (Radmin VPN)** → sua placa Radmin é detectada automaticamente → clique em **⚡ Ativar & Salvar LAN** *(instale o **[Npcap](https://npcap.com/#download)** e selecione `PCAP Switched` para busca automática de salas LAN)*.
- **2 Jogadores no Mesmo PC (Tela Dividida):** abra **🌐 Multiplayer → 🎮 2 Jogadores no PC** e escolha em 1 clique **2 Controles (Xbox/PS5)**, **Controle 1 + Teclado** ou **Multitap 4 Jogadores**.

---

## 🏗️ Arquitetura do Sistema

```mermaid
flowchart LR
    UI["PS5 Console OS UI\n(WebView2 • HTML5/CSS3/JS)"] <-->|HTTP REST + WebMessage| SRV["PCS5Server\n(.NET 10 Local Bridge)"]
    SRV <-->|PINE IPC + Win32 Embed| VK["Motor Vulkan 1.3 / DX12\n(Viewport Sem Bordas)"]
    SRV <--> CORE["PCS5.Core\n(MIPS R5900 • GS • SPU2 • ISO/ELF)"]
    SRV --> SVC["Serviços Nativos\n• ClipRecorder (MF H.264)\n• ChdConverter (.ISO→.CHD)\n• Ps2MemcardInspector (.ps2)\n• DualSenseLed (HID RGB)\n• TrophyPoller (RA)\n• Netplay Co-op • CloudSync\n• DiscordRPC • AutoUpdater"]
```

| Diretório | Responsabilidade |
| :--- | :--- |
| `windows-app-shell/` | Host Windows `.NET 10` WinForms + WebView2, servidor HTTP/PINE (`PCS5Server.cs`), controle do motor (`Pcsx2Engine.cs`) e todos os serviços nativos. |
| `pcs5-core/` | Núcleo próprio em C# (CPU MIPS R5900, IOP, DMAC, GIF, VIF, VU, GS, SPU2, HLE Kernel, `IsoElfLoader` e Tech Demo embutida). |
| `web-ps5-ui/public/` | Frontend completo do PS5 Console OS (`index.html`, `styles.css`, `app.js`, `pcs5-settings.js`, `audio.js`). |
| `installer-app/` | Instalador moderno sem bordas estilo PS5 (`PCS5-Setup.exe`) com partículas 60 FPS, progresso ao vivo, atalhos e desinstalador seguro. |
| `docs/` | Portal oficial do projeto pronto para **GitHub Pages** (`index.html`, `site.css`, `site.js`, assets). |
| `scripts/` | Automação de build e empacotamento (`build-installer.ps1`, `fetch-pcsx2.ps1`). |

---

## 💻 Compilar do Código-Fonte

<details>
<summary><b>Clique para expandir o passo a passo de compilação (.NET 10 SDK)</b></summary>

### Pré-requisitos
- **Windows 10 / 11 (64-bit)**
- **[.NET 10 SDK](https://dotnet.microsoft.com/)**
- **WebView2 Runtime** (já incluso no Windows 10/11)

```powershell
# 1. Clonar o repositório
git clone https://github.com/Silxyst/PCS5.git
cd PCS5

# 2. Baixar o motor gráfico portátil (runtime/pcsx2)
powershell -ExecutionPolicy Bypass -File scripts\fetch-pcsx2.ps1

# 3. Compilar e publicar o executável
dotnet publish windows-app-shell\PCS5.csproj -c Release -o PCS5-App

# 4. Rodar o autoteste de integridade do núcleo
.\PCS5-App\PCS5.exe --selftest

# 5. Gerar o instalador moderno single-file (dist\PCS5-Setup.exe)
powershell -ExecutionPolicy Bypass -File scripts\build-installer.ps1
```

</details>

<details>
<summary><b>🎮 Controles & Atalhos de Teclado</b></summary>

| Ação | Controle (DualSense / Xbox / Switch) | Teclado |
| :--- | :--- | :--- |
| **Menu Rápido (Centro de Controle)** | Botão Central (`Guide` / `PS`) ou `Select` (no menu) | `F9` / `Shift + Tab` (`Esc` no jogo) |
| **Tela Cheia / Modo Janela** | Menu Rápido | `F11` |
| **Salvar Clipe dos últimos 30s (`.mp4`)** | Menu Rápido | `F8` |
| **Modo Turbo** | Menu Rápido | `F6` |
| **Câmera Lenta** | Menu Rápido | `F4` |
| **Reiniciar Jogo** | Menu Rápido | `F10` |
| **Voltar no Tempo (Rewind, opcional)** | `L2 + Select` | Menu Rápido |
| **Aumentar / Diminuir Escala ao Vivo** | Menu Rápido | `PageUp` / `PageDown` |

</details>

<details>
<summary><b>🖥️ Requisitos do Sistema</b></summary>

- **Mínimo (720p):** Windows 10 64-bit, CPU 4 núcleos, GPU compatível com Vulkan 1.2 / DirectX 12, 4 GB RAM.
- **Recomendado (1080p / 4K 60 FPS):** Windows 11 64-bit, GTX 1650 / RX 580 ou superior, 8 GB RAM, SSD, controle DualSense ou Xbox.

</details>

---

## 🗺️ Roadmap

- [x] Interface completa PS5 Console OS com navegação 100% por controle
- [x] Motor Vulkan 1.3 / DirectX 12 embutido sem bordas + Perfis Gráficos 1-Clique até 8x (5K)
- [x] RetroAchievements nativo + Pop-up de Troféus PS5 + LED RGB do DualSense
- [x] Gravação de Clipes 30s (`.mp4`), Cartões de Atividade, Conversor `.ISO → .CHD` e Navegador de Memory Cards `.ps2`
- [x] Biblioteca de Cheats ON/OFF, Perfis Individuais por Jogo, LAN Radmin VPN + 2 Jogadores, Cloud Sync e Discord Rich Presence Oficial
- [x] Suporte Multi-Idioma completo offline (PT-BR, EN, ES, FR, DE, IT, JA) no Emulador e no Site Oficial
- [x] Live Wallpapers (Foto, GIF &amp; Vídeo + 1-Clique da Galeria), Bandeja do Windows (System Tray) e Compatibilidade OBS Studio Vulkan 60 FPS
- [x] Instalador Moderno próprio estilo PS5 (`PCS5-Setup.exe`) + Auto-Updater + Site Oficial ([silxyst.github.io/PCS5](https://silxyst.github.io/PCS5/))
- [ ] Gatilhos adaptativos (Adaptive Triggers) por perfil no DualSense
- [ ] Exportação/importação individual de saves `.psu` dentro do Navegador de Memory Cards

---

## 📁 Estrutura de Pastas

Após instalar via `PCS5-Setup.exe` (padrão: `%LocalAppData%\PCS5`), sua instalação fica organizada de forma limpa e portátil:

```text
PCS5/
├── PCS5.exe                 # Executável principal (Console OS PS5)
├── Games/                   # Coloque seus jogos .ISO / .CHD / .ELF aqui
├── data/
│   ├── bios/                # Coloque sua BIOS de PS2 (.bin 4 MB) aqui
│   ├── covers/              # Capas 3D baixadas automaticamente
│   ├── sstates/             # Save States (Slots 1–5)
│   ├── snaps/               # Capturas de tela e miniaturas de Cartões de Atividade
│   ├── videos/              # Clipes .MP4 de 30 segundos (F8)
│   ├── media/<SERIAL>/      # Música tema (.mp3) e vídeo de fundo (.mp4) por jogo
│   ├── logs/                # Logs de diagnóstico (crash.log)
│   └── pcs5-config.json     # Configurações, perfis e preferências
├── runtime/pcsx2/           # Motor gráfico Vulkan 1.3 / DX12 portátil
└── web-ps5-ui/public/       # Interface completa do Console OS PS5
```

---

## 🛠️ Solução de Problemas

<details>
<summary><b>O botão central do controle Xbox abre a Game Bar do Windows em vez do Menu do PCS5</b></summary>

Vá em **Configurações do Windows → Jogos → Game Bar** e desative **"Permitir que o controle abra a Game Bar"**. Depois disso, o botão central do Xbox passa a abrir e fechar o Centro de Controle do PCS5 instantaneamente tanto na Home quanto dentro dos jogos.

</details>

<details>
<summary><b>Como capturar o PCS5 no OBS Studio sem tela preta?</b></summary>

1. **Captura de Janela (padrão):** no OBS adicione **Captura de Janela** → selecione `[PCS5.exe]` → em *Método de Captura* escolha **Windows 10 (1903 e superior)**.
2. **Captura de Jogo Vulkan 60 FPS:** em **Configurações → Interface** ative **🎥 Compatibilidade OBS Studio (Captura de Jogo Vulkan)**, reinicie o jogo e use **Captura de Jogo → Capturar janela específica → `[pcsx2-qt.exe]`** no OBS.

</details>

<details>
<summary><b>Onde encontro os logs se algum jogo ou recurso apresentar erro?</b></summary>

Qualquer exceção inesperada do PCS5 é registrada automaticamente em `data\logs\crash.log`. Você pode anexar esse log ao abrir uma [Issue de Bug](https://github.com/Silxyst/PCS5/issues/new?template=bug_report.md).

</details>

<details>
<summary><b>Como instalar Pacotes de Texturas HD ou Patches 60 FPS?</b></summary>

1. Na Home do PCS5, abra **Opções do Jogo** no título desejado.
2. Clique em **📦 Instalar Pack HD (.zip)** para extrair automaticamente para `runtime\pcsx2\textures\<SERIAL>\replacements\`.
3. Clique em **⚡ Baixar & Ativar 60 FPS** ou use os switches em **Biblioteca de Cheats** para ligar/desligar códigos sem editar `.pnach` manualmente.

</details>

---

## 🤝 Como Contribuir & Tecnologias

Contribuições, reportes de bugs e sugestões de recursos são bem-vindos! Use os templates oficiais em **[Issues](https://github.com/Silxyst/PCS5/issues)** ou envie um **Pull Request** seguindo a estrutura limpa do projeto.

<p align="center">
  <img src="https://img.shields.io/badge/C%23-13-239120?style=flat-square&logo=csharp&logoColor=white" />
  <img src="https://img.shields.io/badge/.NET-10.0-512BD4?style=flat-square&logo=dotnet&logoColor=white" />
  <img src="https://img.shields.io/badge/WebView2-Edge%20Chromium-0078D7?style=flat-square&logo=microsoftedge&logoColor=white" />
  <img src="https://img.shields.io/badge/Vulkan-1.3-AC162C?style=flat-square&logo=vulkan&logoColor=white" />
  <img src="https://img.shields.io/badge/DirectX-12-107C10?style=flat-square&logo=xbox&logoColor=white" />
  <img src="https://img.shields.io/badge/SDL2-Gamepads-17365D?style=flat-square" />
  <img src="https://img.shields.io/badge/Windows%20Media%20Foundation-H.264%20MP4-0078D6?style=flat-square" />
</p>

---

## ⚖️ Licença & Aviso Legal

Distribuído sob a licença **[MIT](LICENSE)**.

Este projeto **não inclui** arquivos de BIOS do PlayStation 2 nem imagens de jogos (`.iso` / `.chd`). Utilize sua própria BIOS extraída legalmente do seu console PlayStation 2 e cópias dos seus próprios jogos. *PlayStation, PS2, PS5 e DualSense são marcas registradas da Sony Interactive Entertainment Inc. Este projeto não possui afiliação com a Sony.*
