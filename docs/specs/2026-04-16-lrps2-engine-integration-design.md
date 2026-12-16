# PCS5 — Integração do motor LRPS2 (PCSX2) como engine interna

**Data:** 2026-04-16  
**Status:** Implemented (2026-04-16, branch pcs5/lrps2-engine; real ISO boot not yet proven - see docs/LRPS2_INTEGRATION.md)
**Escolha do usuário:** Opção 1 — "Motor PCSX2 embutido dentro do PCS5" (mais rápido), para focar em melhorar o emulador.  
**Restrição do usuário (obrigatória):** "o objetivo e montar um emulador novo para o PS2... n quero fazer com que o nosso emulador so seja uma porta para outro emulador, mas sim que rode tudo nele. ja que eu tentei ja fazer esse projeto e fico ruim pq a interface so servia pra abri outro emulador."  
**Decisão:** nenhum app externo (nada de abrir RetroArch/PCSX2). O motor roda **dentro do processo do PCS5**; a UI PS5 continua sendo a nossa.

## Objetivo

Fazer o PCS5 rodar jogos de PS2 de verdade dentro do próprio PCS5, usando o núcleo do PCSX2 no formato libretro (**LRPS2**, `pcsx2_libretro.dll`) como motor interno. Isso entrega compatibilidade real agora e libera tempo para melhorar o emulador (UI, recursos, UX, integrações).

## Não-objetivos (agora)

- Não abrir RetroArch nem PCSX2 como processo separado.
- Não portar o PCSX2 inteiro para C# nesta etapa.
- Não remover o núcleo C# atual (`PS2System`) — ele permanece (demo/fallback/experimentos).
- Não implementar streaming de áudio web completo nesta primeira entrega (áudio capturado no backend; reprodução web fica como etapa seguinte).

## Contexto (estado atual)

- `pcs5-core/PS2System.cs`: emulador C# próprio (EE/IOP/VU/GS/SPU2/DVD/SIF/kernel HLE). Funciona para demo/ELF simples; não roda jogos comerciais de forma confiável.
- `windows-app-shell/PCS5Server.cs`: servidor HTTP + ponte com a UI web. Expõe `/api/launch`, `/api/emu/frame` (RGBA bruto de `Gs.SnapshotFramebuffer()`), `/api/emu/input`, pause/resume/reset/stop, savestates, screenshot.
- `windows-app-shell/PCS5Storage.cs` / `PCS5Config.cs`: config em `data/pcs5-config.json` (`BiosDir`, `BiosFile`, `SavestatesDir`, etc.).
- BIOS disponível (informada pelo usuário): `C:\Users\fabya\Downloads\BIOS PS2` (contém `ps2-0200a-20040614-100909.bin` 4MB + .nvm + .mec).
- Build do core disponível: `https://buildbot.libretro.com/nightly/windows/x86_64/latest/pcsx2_libretro.dll.zip` (DLL pré-compilada, Windows x64). Licença do core: GPLv3 (PCSX2).

## Abordagem escolhida (Opção 1)

Embutir o LRPS2 como biblioteca nativa carregada **in-process** pelo PCS5:

```text
UI PS5 (web, nossa)  <->  PCS5Server (C#)  <->  Lrps2Engine (C# host libretro)  <->  pcsx2_libretro.dll
                                              ->  PS2System (C# nativo, demo/fallback)
```

- Um único executável/app PCS5.
- O core LRPS2 é tratado como "motor interno" do PCS5.
- Frames chegam como buffer de vídeo do core -> convertidos para RGBA -> servidos no mesmo `/api/emu/frame`.

## Design

### 1. Distribuição do motor nativo
- Pasta: `pcs5-core/native/win-x64/pcsx2_libretro.dll` (copiada para output em build/publish).
- Um script/comando de setup baixa e extrai o zip do buildbot se a DLL não existir (`scripts/fetch-lrps2.ps1`).
- `.gitignore` ignora a DLL binária; o README documenta o passo de fetch.

### 2. Host libretro em C# (novo)
Arquivos novos em `pcs5-core/Libretro/`:
- `LibretroNative.cs`: P/Invoke (`DllImport`) para a API libretro (`retro_init`, `retro_set_*_callback`, `retro_load_game`, `retro_run`, `retro_get_system_av_info`, `retro_serialize_size/serialize/unserialize`, `retro_unload_game`, `retro_deinit`, etc.) + structs (`retro_game_info`, `retro_system_info`, `retro_system_av_info`, `retro_game_geometry`) + constantes (RETRO_ENVIRONMENT_*, RETRO_DEVICE_JOYPAD, RETRO_PIXEL_FORMAT_XRGB8888).
- `LibretroCore.cs`: carrega a DLL, registra callbacks (delegates mantidos vivos para não serem coletados pelo GC), implementa:
  - `video_refresh(void* data, uint width, uint height, size_t pitch)` -> copia/converte XRGB8888 para buffer RGBA compartilhado.
  - `audio_sample_batch` -> acumula em buffer (para uso futuro).
  - `input_poll` / `input_state` -> lê estado do pad atual.
  - `environment` -> responde `GET_SYSTEM_DIRECTORY`, `GET_SAVE_DIRECTORY`, `SET_PIXEL_FORMAT` (=XRGB8888), `GET_LOG_INTERFACE` (opcional), `GET_CAN_DUPE`.
- `Lrps2Engine.cs`: fachada de alto nível usada pelo servidor. Responsável por thread de emulação, ciclo `retro_run()`, pausa, reset, stop, savestate (serialize/unserialize), snapshot de frame RGBA, telemetria (fps/frame count), e resolução de BIOS/system dir.

Detalhes importantes:
- `retro_*` roda numa thread dedicada (como já faz o `PS2System`). Sem chamadas concorrentes ao core.
- Callbacks são `delegate` estáticos/fields para evitar GC.
- Pixel format: requisitar `XRGB8888` (valor 1). Converter para RGBA (nosso formato atual) no callback de vídeo.
- System directory: `<data>/libretro/system` (o core procura `pcsx2/bios/<bios>`). Save directory: `<data>/libretro/saves`.

### 3. Abstração de engine para o servidor
- Introduzir interface pequena `IEmulatorEngine` (ou `IPlayableEngine`) com a superfície que `PCS5Server` já usa: `Configure`, `BootIso/BootElf/BootBios/BootBuiltinDemo`, `Pause/Resume/Reset/Stop`, `GetTelemetrySnapshot`, `SnapshotFramebuffer()`, `ExportPng()`, `SetPadState(...)`, `SaveState/LoadState`, `ActiveTitle/Serial/Path/IsRunning/IsPaused`.
- `PS2System` implementa essa interface (mantendo comportamento atual).
- `Lrps2Engine` implementa essa interface para o motor LRPS2.
- `PCS5Server` passa a receber/selecionar o engine:
  - Demo builtin -> `PS2System` (nativo, mantém a demo MIPS R5900 nossa).
  - ISO/ELF/BIOS -> `Lrps2Engine` quando a DLL estiver disponível; se não estiver, retorna erro claro com instrução de fetch (ou fallback nativo para ELF quando aplicável).

Isso mantém o produto como **um emulador (PCS5)** com motor interno plugável — não um lançador externo.

### 4. BIOS
- Fonte informada pelo usuário: `C:\Users\fabya\Downloads\BIOS PS2`.
- Na primeira execução / ao lançar com LRPS2:
  - resolver BIOS: `cfg.BiosFile` em `cfg.BiosDir`; se vazio, usar o primeiro `.bin` válido.
  - garantir `<data>/libretro/system/pcsx2/bios/` existe.
  - copiar a BIOS (e sidecars `.nvm/.mec` se existirem ao lado) para lá se ausente.
- O usuário pode continuar importando BIOS pela UI (fluxo atual); o engine LRPS2 usa o mesmo config.

### 5. Frame / input / status
- `SnapshotFramebuffer()`: retorna o último frame RGBA produzido pelo callback de vídeo (lock curto). Se nenhum frame ainda, retorna frame preto do tamanho reportado por `retro_get_system_av_info`.
- `ExportPng()`: reutiliza o caminho atual (codifica o RGBA em PNG) — pode ficar em helper compartilhado.
- `SetPadState(mask,lx,ly,rx,ry)`: mapeia a máscara atual (DualShock) para `RETRO_DEVICE_ID_JOYPAD_*`.
- Telemetria: preencher `Fps`, `FrameCount`, `Running/Paused`, `Title/Serial/Path/Mode`, `Width/Height`. Campos específicos do core C# (MIPS, PC, ciclos EE) ficam 0/n-a quando em modo LRPS2 (honesto, sem mentir).

### 6. Savestates
- LRPS2: usar `retro_serialize_size/serialize/unserialize` e gravar em arquivo `.pcs5s` (ou `.lrps2s`) no `SavestatesDir` atual, mantendo slots 0-9.
- Nativo: mantém formato atual.

### 7. Config / UI
- `PCS5ConfigData`: adicionar `EmulatorEngine` (default `"LRPS2"` quando disponível; `"Native"` como fallback) — opcional na primeira entrega; pode ser automático.
- Status do sistema (`BuildSystemStatus`): reportar presença do motor LRPS2 (`pcsx2_libretro.dll` encontrado) e BIOS pronta.
- README: atualizar para refletir que o PCS5 usa PCSX2/LRPS2 (GPLv3) como motor interno embarcado, mantendo a UI/experiência PCS5 própria.

## Riscos e mitigação

- **Marshalling P/Invoke / callbacks:** risco de crash se assinatura errada. Mitigar com tipos simples (`IntPtr`, delegates `UnmanagedFunctionPointer(Cdecl)`), testar carregamento + `retro_get_system_info` antes de rodar jogo.
- **Thread safety:** core libretro não é thread-safe. Mitigar com uma única thread de emulação e locks só no swap do framebuffer.
- **BIOS ausente/inválida:** retornar erro claro (já existe esse padrão).
- **DLL ausente:** erro claro + instrução (script de fetch).
- **Licença GPLv3:** aceitar e documentar (usuário já concordou em usar código PCSX2).

## Critérios de aceite (primeira entrega)

1. `dotnet build` passa.
2. Com `pcsx2_libretro.dll` presente e BIOS configurada, lançar uma ISO por `/api/launch` inicia o jogo dentro do PCS5 (sem abrir app externo).
3. `/api/emu/frame` entrega frames do jogo (não tela preta estática após boot).
4. Input do controle chega ao jogo.
5. Pause/resume/stop funcionam.
6. Demo builtin continua funcionando pelo motor nativo.
7. Sem BIOS/DLL, erro é claro e não crasha.

## Fora de escopo imediato (próximos passos)

- Áudio no pipeline web.
- Mapeamento completo de opções do core LRPS2 na UI.
- Troca de disco, cheats, shaders.
- Substituição progressiva de subsistemas por C# (evolução futura do "emulador novo").
