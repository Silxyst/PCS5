# PCS5 — Emulador de PlayStation 2 Criado do Zero com Interface PS5

O **PCS5** é um emulador de PlayStation 2 **100% próprio, escrito do zero em C# (.NET 10)** — sem nenhum binário, arquivo `.ini` ou dependência do PCSX2 — integrado diretamente a uma interface moderna estilo **PlayStation 5 Console OS** em tela cheia.

## Como Iniciar

- Dê dois cliques em **`Iniciar-PCS5.bat`** (ou abra **`PCS5-App\PCS5.exe`**).
- Não requer Node.js nem programas externos: o núcleo emulador (`PCS5.Core`), o servidor HTTP/framebuffer embutido e a interface WebView2 rodam dentro de `PCS5.exe`.

## Arquitetura do Núcleo Próprio (`pcs5-core/`)

- **EE CPU (`R5900Cpu` + `R5900Cop0`):** interpretador MIPS R5900 64/128-bit próprio (32 GPRs, `HI/LO/HI1/LO1`, branch delay slots, `COP0`, `COP1` FPU IEEE-754, subconjunto `MMI` e `COP2`/VU0).
- **Barramento & Memória (`PS2Bus`):** 32 MB Main RAM, 16 KB Scratchpad, 4 MB BIOS ROM, registradores de hardware EE/GS e saída serial `stdout` (`0x1000F180`).
- **DMAC + GIF + GS (`Dmac`, `Gif`, `GsRenderer`):** controlador DMA de 10 canais (Normal e Source Chain), parser de GIFtag (`PACKED`/`REGLIST`/`IMAGE`), 4 MB de VRAM GS e rasterizador software (pontos, linhas, triângulos/strips/fans, sprites, Gouraud shading, Z-buffer, alpha blend, texturas PSMCT32/16 e escala interna `1x`–`4x`).
- **Kernel HLE & Loaders (`HleKernel`, `IsoElfLoader`):** carregador de arquivos `.ELF` MIPS32, parser ISO9660 (`SYSTEM.CNF` / `BOOT2` + extração automática de serial), carregador de BIOS PS2 (`.bin`/`.rom`) e syscalls HLE do kernel PS2.
- **Save States Próprios (`SaveStateManager`):** formato nativo `.pcs5s` (compactado em GZip com snapshot completo de CPU, RAM, Scratchpad, VRAM GS, DMAC e Timers).
- **Tech Demo MIPS R5900 Embutida (`BuiltinDemoRom`):** executável `.ELF` PS2 real montado em código de máquina MIPS R5900 para testar o hardware emulado imediatamente ao abrir o PCS5.

## Onde Colocar Jogos e BIOS

- **Tech Demo pronta para jogar:** selecione **`PCS5 Tech Demo (MIPS R5900)`** na tela inicial e aperte **`Enter`** / **Jogar** — controla-se com setas / D-Pad e anima triângulos Gouraud via DMAC + GIF + GS em tempo real.
- **Jogos / Homebrews (`.iso`, `.elf`, `.bin`):** coloque na pasta **`Games\`** ou adicione outra pasta em *Configurações > Lista de Jogos*.
- **BIOS PS2 (opcional com Kernel HLE):** coloque em **`data\bios\`** ou clique em **`+ Importar BIOS (.bin)`** no cartão *BIOS PS2*.

## Compatibilidade Atual (Honesta)

- O **PCS5.Core v1.0** é um emulador **clean-room construído do zero**: executa a Tech Demo MIPS R5900 nativa, homebrews `.ELF` que utilizem os registradores GS/GIF/DMAC e syscalls HLE padrão, e extrai `BOOT2` de imagens `.ISO`. Jogos comerciais completos do PS2 exigem evolução contínua de IOP/CDVD/SPU2/EE completo e jogos pesados com microcódigo VU1 customizado ainda estão fora do escopo desta v1.0.

## Atalhos durante a Emulação e no Console OS

| Tecla | Ação |
|---|---|
| `Tab` / `F9` / `Shift+Tab` | Abrir / fechar Centro de Controle PS5 **flutuando sobre o jogo** |
| `F8` | Capturar screenshot PNG direto do framebuffer do GS para a Galeria |
| `Espaço` | Pausar / Retomar emulação |
| `Setas` / `Z` `X` `A` `S` / `Enter` | Controle DualShock 2 (ou qualquer controle DualSense / Xbox / Switch conectado) |
| `F5` | Abrir Galeria de Mídia |
| `F11` | Alternar Tela Cheia / Janela |
