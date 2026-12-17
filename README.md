# PCS5 — Emulador de PlayStation 2 com Interface Console PS5

> **PlayStation 2 em 1080p / 1440p / 4K UHD com experiência completa de console PlayStation 5 no Windows.**

O **PCS5** combina uma interface completa inspirada no sistema operacional do **PlayStation 5** (navegável 100% pelo controle DualSense, Xbox, Switch ou teclado) com um backend nativo em **C# (.NET 10)** que integra o motor gráfico **Vulkan 1.3 / DirectX 12** sem bordas, trazendo recursos modernos de console de nova geração para os clássicos do PS2.

---

## Principais Recursos

### Interface & Experiência de Console PS5
- **Tela Inicial PS5 completa:** carrossel dinâmico de jogos com capas 3D, **Game Hub** por jogo (música tema + vídeo de fundo em loop), aba de Boas-vindas com widgets e intro de inicialização estilo console.
- **Navegação 100% pelo Controle:** suporte completo a **DualSense**, **Xbox**, **Switch Pro** e controles USB (ícones dinâmicos automáticos na tela + botão central/Guide abrindo o Centro de Controle).
- **Menu Rápido (Centro de Controle PS5):** abre por cima do jogo pausado no frame exato (sem fechar ou minimizar), com Save/Load States (Slots 1–5), Câmera Lenta (`F4`), Turbo (`F6`), Reiniciar (`F10`), Captura de Tela, Clipe de 30s (`F8`) e criação de Cartões de Atividade.
- **Perfil Personalizável (estilo Discord × PS5):** banner, avatar, decorações animadas, 6 estilos de nome, tema em 2 cores, efeitos em canvas, jogo favorito com tags e mural de atividades.
- **Múltiplos Usuários ("Quem está jogando?"):** cada perfil com avatar, favoritos, histórico e Memory Card separados.

### Gráficos & Desempenho (Superior ao PS2 Original)
- **Motor Vulkan 1.3 / DirectX 12 / OpenGL 4.6** embutido sem bordas na janela do PCS5.
- **Perfis Gráficos 1-Clique:** `PS2 Original (1x)`, `HD Fluido (2x 720p)`, `PS5 Remaster 1080p (3x ★)`, `Ultra QHD (4x 1440p)` e `4K UHD Máximo (6x)` — com suporte até **8x (5K)**.
- **Recursos Remaster:** Widescreen 16:9 automático, Patches de Não-Entrelaçamento, Filtragem Anisotrópica 16x, FXAA, **AMD FidelityFX CAS** (nitidez), Anti-Blur, Pré-Carregamento Completo de Texturas e suporte nativo a **Pacotes de Texturas HD**.
- **Perfis Individuais por Jogo (Per-Game Profiles):** defina resolução, renderizador, Widescreen, No-Interlacing e Cheats exclusivos para cada título.

### Recursos Avançados de Nova Geração
- **RetroAchievements Nativo + Pop-up de Troféus PS5:** login integrado, sincronização de conquistas por jogo e notificação animada estilo PS5 com som de troféu (Bronze, Prata, Ouro e Platina).
- **LED RGB do DualSense:** sincroniza a barra de luz do DualSense (via USB HID nativo) com a cor do tema PS5 e pisca dourado ao desbloquear troféus.
- **Gravação de Clipes dos Últimos 30s (Botão Create / `F8`):** grava `.mp4` (H.264 via Windows Media Foundation, zero dependências externas) e exibe na Galeria de Mídia.
- **Cartões de Atividade PS5 Reais:** salve momentos/fases favoritos com miniatura e pule direto do Game Hub para aquele segundo exato do jogo.
- **Biblioteca de Cheats ON/OFF:** gerenciador visual de `.pnach` (60 FPS, GameShark, Action Replay) com switches por jogo.
- **Conversor Embutido `.ISO` → `.CHD`:** compacta imagens de PS2 direto pelas Opções do Jogo economizando **40%–60% de espaço** sem perda de qualidade ou FPS.
- **Navegador Visual de Memory Cards (`.ps2`):** leitor binário do sistema de arquivos do PS2 que lista os saves dentro de `Mcd001.ps2` / `Mcd002.ps2` e cria backups com 1 clique.
- **Multiplayer Online / Co-op (Netplay):** hospede uma sala LAN/Radmin VPN/ZeroTier e convide um amigo como Jogador 2 direto pelo navegador.
- **Cloud Sync de Saves & Memory Cards:** sincronização bidirecional automática com Google Drive, OneDrive, Dropbox ou pasta local.
- **Discord Rich Presence:** exibe no Discord o jogo atual, renderizador, escala e tempo de sessão.
- **Loja / Catálogo Integrado:** download de capas 3D, patches 60 FPS (`PCSX2/pcsx2_patches`), temas PS5 e pacotes da comunidade.
- **Auto-Updater & Instalador Moderno (`PCS5-Setup.exe`):** instalador gráfico próprio estilo PS5 em arquivo único self-contained.

---

## Arquitetura do Projeto

| Pasta / Arquivo | Descrição |
|---|---|
| `windows-app-shell/` | Aplicativo principal Windows (`.NET 10` WinForms + WebView2 + servidor HTTP local `PCS5Server.cs`, `Pcsx2Engine.cs`, `ClipRecorderService.cs`, `ChdConverterService.cs`, `Ps2MemcardInspector.cs`, `DualSenseLedService.cs`, `NetplayService.cs`, `CloudSyncService.cs`, `DiscordRpcService.cs`, `TrophyPollerService.cs`, `SystemUpdateService.cs`). |
| `pcs5-core/` | Núcleo próprio de emulação PS2 em C# (CPU MIPS R5900, IOP, DMAC, GIF, VIF, VU, GS Rasterizer, SPU2, HLE Kernel, IsoElfLoader e Tech Demo embutida). |
| `web-ps5-ui/public/` | Interface completa do Console OS PS5 (`index.html`, `styles.css`, `app.js`, `pcs5-settings.js`, `audio.js`). |
| `installer-app/` | Instalador moderno sem bordas estilo PS5 (`PCS5-Setup.csproj` + `Program.cs`) com partículas 60 FPS, extração em tempo real, atalhos e desinstalador. |
| `scripts/` | Scripts PowerShell de automação (`build-installer.ps1`, `fetch-pcsx2.ps1`, etc.). |

---

## Como Instalar e Usar (Usuário Final)

1. Baixe o **`PCS5-Setup.exe`** na aba **Releases** deste repositório.
2. Execute `PCS5-Setup.exe` e clique em **Instalar Agora** (não exige administrador e já inclui o `.NET 10` + motor Vulkan).
3. Abra o **PCS5** pelo atalho na Área de Trabalho.
4. **Adicione sua BIOS de PS2:** coloque seu arquivo `.bin` de 4 MB em `data\bios\` (ou importe em *Configurações → BIOS PS2*, com detecção automática de região e bandeira).
5. **Adicione seus jogos:** coloque seus `.iso` / `.chd` na pasta `Games\` (ou adicione qualquer pasta em *Configurações → Lista de Jogos*).

---

## Como Compilar do Código-Fonte (Desenvolvedores)

### Pré-requisitos
- **Windows 10 / 11 (64-bit)**
- **.NET 10 SDK** (`dotnet --version`)
- **WebView2 Runtime** (já incluso no Windows 10/11)

### Passo a passo
```powershell
# 1. Clone o repositório
git clone https://github.com/Silxyst/PCS5.git
cd PCS5

# 2. Baixe o motor portátil Vulkan/DX12 (runtime/pcsx2)
powershell -ExecutionPolicy Bypass -File scripts\fetch-pcsx2.ps1

# 3. Compile e publique o PCS5.exe
dotnet publish windows-app-shell\PCS5.csproj -c Release -o PCS5-App

# 4. Execute o autoteste do núcleo
.\PCS5-App\PCS5.exe --selftest

# 5. (Opcional) Gere o instalador moderno single-file dist\PCS5-Setup.exe
powershell -ExecutionPolicy Bypass -File scripts\build-installer.ps1
```

---

## Atalhos & Controles

| Ação | Controle | Teclado |
|---|---|---|
| Abrir / Fechar Menu Rápido (Centro de Controle) | Botão Central (Guide / PS) ou `Select` (no menu) | `F9` ou `Shift + Tab` (`Esc` durante o jogo) |
| Alternar Tela Cheia / Modo Janela | Menu Rápido | `F11` |
| Salvar Clipe dos últimos 30s (`.mp4`) | Menu Rápido | `F8` |
| Modo Turbo | Menu Rápido | `F6` |
| Câmera Lenta | Menu Rápido | `F4` |
| Reiniciar Jogo | Menu Rápido | `F10` |
| Voltar no Tempo (Rewind, quando ativado) | `L2 + Select` | Menu Rápido |
| Aumentar / Diminuir Escala ao Vivo | Menu Rápido | `PageUp` / `PageDown` |

---

## Aviso Legal

Este projeto **não inclui** arquivos de BIOS do PlayStation 2 nem imagens de jogos (`.iso` / `.chd`). Você deve utilizar sua própria BIOS extraída legalmente do seu console PlayStation 2 e cópias dos seus próprios jogos. PlayStation, PS2 e PS5 são marcas registradas da Sony Interactive Entertainment Inc.
