# PCS5 - Emulador de PlayStation 2 com Interface PS5

O **PCS5** é um emulador de PlayStation 2 com interface moderna estilo **PlayStation 5 Console OS** em tela cheia. O núcleo nativo (`PCS5.Core`, C#/.NET 10) é próprio e continua sendo usado para demo/ELF e experimentos; para jogos PS2 reais o PCS5 embute o motor **LRPS2 / pcsx2_libretro** (derivado do PCSX2, **GPLv3**) como engine interna **in-process** (sem abrir RetroArch, PCSX2 ou qualquer app externo).

## Como Iniciar

- Dê dois cliques em **`Iniciar-PCS5.bat`** (ou abra **`PCS5-App\PCS5.exe`**).
- Não requer Node.js nem programas externos: o núcleo emulador (`PCS5.Core`), o servidor HTTP/framebuffer embutido e a interface WebView2 rodam dentro de `PCS5.exe`.

## Motor LRPS2 (PCSX2) embutido

- **O que é:** `pcsx2_libretro.dll` (LRPS2) carregada dentro do processo do PCS5 via ABI libretro.
- **Fetch da DLL (Windows x64):** execute `powershell -ExecutionPolicy Bypass -File scripts/fetch-lrps2.ps1`. O arquivo esperado é `pcs5-core/native/win-x64/pcsx2_libretro.dll` (copiado para o output em build).
- **BIOS PS2:** coloque os arquivos `.bin` em `data/bios/` (ou importe pela UI). Ao iniciar um jogo por LRPS2, o PCS5 copia a BIOS para `data/libretro/system/pcsx2/bios/` (formato esperado pelo core).
- **Licença:** LRPS2/PCSX2 é **GPLv3**. A integração do PCS5 usa apenas a ABI libretro pública (sem copiar código-fonte do PCSX2); a DLL é baixada separadamente. Ao redistribuir a DLL, respeite a GPLv3 (código-fonte/licença correspondente).
- **Status honesto:** a integração in-process e a demo nativa foram validadas; o boot de ISO comercial real via LRPS2 ainda depende de validação no ambiente alvo (veja `docs/LRPS2_INTEGRATION.md`).

## Arquitetura do Núcleo Próprio (`pcs5-core/`)

- **EE CPU (`R5900Cpu` + `R5900Cop0`):** interpretador MIPS R5900 64/128-bit próprio (32 GPRs, `HI/LO/HI1/LO1`, branch delay slots, `COP0`, `COP1` FPU IEEE-754, subconjunto `MMI` e `COP2`/VU0).
- **Barramento & Memória (`PS2Bus`):** 32 MB Main RAM, 16 KB Scratchpad, 4 MB BIOS ROM, registradores de hardware EE/GS e saída serial `stdout` (`0x1000F180`).
- **DMAC + GIF + GS (`Dmac`, `Gif`, `GsRenderer`):** controlador DMA de 10 canais (Normal e Source Chain), parser de GIFtag (`PACKED`/`REGLIST`/`IMAGE`), 4 MB de VRAM GS e rasterizador software (pontos, linhas, triângulos/strips/fans, sprites, Gouraud shading, Z-buffer, alpha blend, texturas PSMCT32/16 e escala interna `1x`-`4x`).
- **Kernel HLE & Loaders (`HleKernel`, `IsoElfLoader`):** carregador de arquivos `.ELF` MIPS32, parser ISO9660 (`SYSTEM.CNF` / `BOOT2` + extração automática de serial), carregador de BIOS PS2 (`.bin`/`.rom`) e syscalls HLE do kernel PS2.
- **Save States Próprios (`SaveStateManager`):** formato nativo `.pcs5s` (compactado em GZip com snapshot completo de CPU, RAM, Scratchpad, VRAM GS, DMAC e Timers). O motor LRPS2 também salva/carrega slots `.pcs5s` via `retro_serialize/unserialize`.
- **Tech Demo MIPS R5900 Embutida (`BuiltinDemoRom`):** executável `.ELF` PS2 real montado em código de máquina MIPS R5900 para testar o hardware emulado imediatamente ao abrir o PCS5.

## Onde Colocar Jogos e BIOS

- **Tech Demo pronta para jogar:** selecione **`PCS5 Tech Demo (MIPS R5900)`** na tela inicial e aperte **`Enter`** / **Jogar** — controla-se com setas / D-Pad e anima triângulos Gouraud via DMAC + GIF + GS em tempo real.
- **Jogos / Homebrews (`.iso`, `.elf`, `.bin`):** coloque na pasta **`Games\`** ou adicione outra pasta em *Configurações > Lista de Jogos*.
- **BIOS PS2 (opcional com Kernel HLE):** coloque em **`data\bios\`** ou clique em **`+ Importar BIOS (.bin)`** no cartão *BIOS PS2*.

## Compatibilidade Atual (Honesta)

- O **PCS5.Core** é um emulador clean-room construído do zero: executa a Tech Demo MIPS R5900 nativa, homebrews `.ELF` que utilizem os registradores GS/GIF/DMAC e syscalls HLE padrão, e extrai `BOOT2` de imagens `.ISO`.
- Jogos comerciais completos do PS2 são roteados para o motor **LRPS2** embutido quando `pcsx2_libretro.dll` está presente e a BIOS está pronta. A compatibilidade real de jogos comerciais depende do core LRPS2/BIOS/jogo e deve ser validada por evidência (frames/input/savestate).
- Jogos pesados com microcódigo VU1 customizado e casos não cobertos pelo LRPS2 continuam fora do escopo garantido.

## Atalhos durante a Emulação e no Console OS

| Tecla | Ação |
|---|---|
| `Tab` / `F9` / `Shift+Tab` | Abrir / fechar Centro de Controle PS5 **flutuando sobre o jogo** |
| `F8` | Capturar screenshot PNG direto do framebuffer do GS para a Galeria |
| `Espaço` | Pausar / Retomar emulação |
| `Setas` / `Z` `X` `A` `S` / `Enter` | Controle DualShock 2 (ou qualquer controle DualSense / Xbox / Switch conectado) |
| `F5` | Abrir Galeria de Mídia |
| `F11` | Alternar Tela Cheia / Janela |
