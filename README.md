<div align="center">

<img src="docs/assets/pcs5-hero-banner.jpg" alt="PCS5 — Next-Gen PlayStation 2 Emulator" width="100%" />

<br /><br />

<img src="docs/assets/pcs5-icon.png" alt="PCS5 Icon" width="84" />

# PCS5 — PlayStation 2 Emulator • Console OS

**Jogue clássicos de PlayStation 2 em 1080p, 1440p e 4K UHD com a experiência completa de um console PlayStation 5 no Windows.**

<p>
  <a href="https://github.com/Silxyst/PCS5/releases/latest">
    <img src="https://img.shields.io/badge/RELEASE-v1.0.0-0070D1?style=for-the-badge&logo=playstation&logoColor=white" alt="Release v1.0.0" />
  </a>
  <img src="https://img.shields.io/badge/WINDOWS-10%20%7C%2011%20x64-0078D6?style=for-the-badge&logo=windows11&logoColor=white" alt="Windows 10/11 x64" />
  <img src="https://img.shields.io/badge/BACKEND-VULKAN%201.3%20%E2%80%A2%20DX12-AC162C?style=for-the-badge&logo=vulkan&logoColor=white" alt="Vulkan 1.3 & DX12" />
  <img src="https://img.shields.io/badge/.NET-10.0%20SELF--CONTAINED-512BD4?style=for-the-badge&logo=dotnet&logoColor=white" alt=".NET 10" />
  <img src="https://img.shields.io/badge/RETROACHIEVEMENTS-NATIVO-F5C451?style=for-the-badge&logo=trophy&logoColor=000000" alt="RetroAchievements Nativo" />
</p>

<p>
  <a href="https://github.com/Silxyst/PCS5/releases/latest/download/PCS5-Setup.exe">
    <img src="https://img.shields.io/badge/%E2%AC%87%20BAIXAR%20PCS5--SETUP.EXE%20(WINDOWS)-00A8E8?style=for-the-badge" alt="Baixar PCS5-Setup.exe" />
  </a>
</p>

<p>
  <a href="#-galeria-visual">Galeria</a> •
  <a href="#-recursos-principais">Recursos</a> •
  <a href="#-ps2-original-vs-pcs5-remaster">Comparativo 4K</a> •
  <a href="#-instala%C3%A7%C3%A3o-r%C3%A1pida">Instalação</a> •
  <a href="#-arquitetura-do-sistema">Arquitetura</a> •
  <a href="#-compilar-do-c%C3%B3digo-fonte">Compilar</a> •
  <a href="#-roadmap">Roadmap</a>
</p>

</div>

---

> [!IMPORTANT]
> O **PCS5** é um emulador focado em **experiência real de console na TV ou no monitor**, controlado 100% pelo controle **DualSense**, **Xbox** ou **Switch Pro**, com instalador moderno próprio (`PCS5-Setup.exe`) em arquivo único que já inclui o `.NET 10` e o motor gráfico **Vulkan 1.3 / DirectX 12**.

---

## 🖼️ Galeria Visual

<table>
  <tr>
    <td align="center" width="50%">
      <img src="docs/assets/screenshots/pcs5-settings.jpg" alt="Configurações Nativas PS5" width="100%" />
      <br />
      <sub><b>Central de Configurações Completa</b> — Todas as opções gráficas, OSD, BIOS com bandeiras, áudio e controles em interface PS5.</sub>
    </td>
    <td align="center" width="50%">
      <img src="docs/assets/screenshots/pcs5-profile.jpg" alt="Perfil Personalizável" width="100%" />
      <br />
      <sub><b>Perfil Personalizável (Discord × PS5)</b> — Banner, decorações animadas, estilos de nome, mural de atividades e jogo favorito.</sub>
    </td>
  </tr>
  <tr>
    <td align="center" width="50%">
      <img src="docs/assets/screenshots/pcs5-store.png" alt="Catálogo & Loja Integrada" width="100%" />
      <br />
      <sub><b>Catálogo & Loja PCS5</b> — Capas 3D automáticas, patches 60 FPS oficiais, pacotes HD, temas e mídia do Game Hub.</sub>
    </td>
    <td align="center" width="50%">
      <img src="docs/assets/pcs5-hero-banner.jpg" alt="Experiência 4K Vulkan & Troféus" width="100%" />
      <br />
      <sub><b>Experiência 4K 60 FPS + Troféus PS5</b> — Pop-ups ao vivo do RetroAchievements, LED RGB no DualSense e Cartões de Atividade.</sub>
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
        <li><b>100% Navegável por Controle:</b> DualSense, Xbox, Switch e USB com ícones dinâmicos e botão central (Guide / PS) abrindo o Menu Rápido.</li>
        <li><b>Menu Rápido por Cima do Jogo:</b> pausa nativa no frame exato sem fechar a janela, Save/Load States (Slots 1–5), Câmera Lenta (<code>F4</code>), Turbo (<code>F6</code>) e Reiniciar (<code>F10</code>).</li>
        <li><b>Múltiplos Usuários ("Quem está jogando?"):</b> perfis independentes com avatar, favoritos e Memory Card exclusivos.</li>
        <li><b>LED RGB do DualSense:</b> sincroniza a barra de luz via HID nativo com o tema PS5 e pisca dourado ao ganhar Troféus.</li>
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
        <li><b>Multiplayer Online Co-op (Netplay):</b> hospede sala LAN / Radmin VPN / ZeroTier e convide um amigo como Jogador 2 direto pelo navegador.</li>
        <li><b>Discord Rich Presence:</b> mostra no Discord o jogo atual, renderizador, resolução e tempo de sessão.</li>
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

---

## 🚀 Instalação Rápida

> [!TIP]
> **Não precisa instalar .NET, drivers extras nem configurar nada manualmente.** O instalador `PCS5-Setup.exe` já inclui tudo pronto para Windows 10 e Windows 11 (64-bit).

1. Baixe o **`PCS5-Setup.exe`** na aba **[Releases](https://github.com/Silxyst/PCS5/releases/latest)**.
2. Execute o instalador moderno estilo PS5 e clique em **Instalar Agora** (instala em `%LocalAppData%\PCS5` sem exigir administrador e cria atalho na Área de Trabalho).
3. Abra o **PCS5** e importe sua própria **BIOS de PS2** (`.bin` de 4 MB) em *Configurações → BIOS PS2* (com detecção automática de região e bandeira).
4. Coloque seus jogos (`.iso` ou `.chd`) na pasta `Games\` ou adicione qualquer pasta em *Configurações → Lista de Jogos*.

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
- [x] Biblioteca de Cheats ON/OFF, Perfis Individuais por Jogo, Netplay Co-op, Cloud Sync e Discord RPC
- [x] Instalador Moderno próprio estilo PS5 (`PCS5-Setup.exe`) + Auto-Updater + Site Oficial (`docs/`)
- [ ] Publicação oficial no GitHub Pages (`silxyst.github.io/PCS5`)
- [ ] Gatilhos adaptativos (Adaptive Triggers) por perfil no DualSense
- [ ] Exportação/importação individual de saves `.psu` dentro do Navegador de Memory Cards

---

## ⚖️ Aviso Legal

Este projeto **não inclui** arquivos de BIOS do PlayStation 2 nem imagens de jogos (`.iso` / `.chd`). Utilize sua própria BIOS extraída legalmente do seu console PlayStation 2 e cópias dos seus próprios jogos. *PlayStation, PS2, PS5 e DualSense são marcas registradas da Sony Interactive Entertainment Inc. Este projeto não possui afiliação com a Sony.*
