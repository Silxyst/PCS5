# Graphics Backend Architecture Report

## Summary Executivo

O projeto PCS5 tem uma **lacuna crítica de arquitetura**: a interface web exibia opções de renderizadores GPU (Vulkan, Direct3D 12, Direct3D 11, OpenGL) que **não existiam no núcleo do emulador C#**. O núcleo apenas implementa rasterização por software via `System.Drawing`.

**CORRIGIDO**: Interface web atualizada para mostrar apenas o renderizador funcional, removendo opções enganosas.

## Status da Compilação ✅

| Componente | Status |
|------------|--------|
| `pcs5-core` | ✅ 0 erros, 0 avisos |
| `windows-app-shell` | ✅ 0 erros, 1 aviso (conflito de versão do WindowsBase) |

## A Lacuna: O que Existe vs. O que Foi Prometido

### O que o Núcleo C# Realmente Possui

**Arquivo: `pcs5-core/Hardware/GsRenderer.cs`**
- Rasterizador por software puro usando `System.Drawing`
- Emula registros do GS (Graphics Synthesizer)
- Métodos: `SnapshotFramebuffer()`, `ExportPng()`, `Reset()`, `SetInternalResolution()`
- **NENHUM backend Vulkan/DirectX/OpenGL**

### O que era prometido (antes da correção)

```html
<select id="cfg-renderer">
  <option value="Automático">Automático</option>
  <option value="Vulkan">Vulkan</option>
  <option value="Direct3D 12">Direct3D 12</option>
  <option value="Direct3D 11">Direct3D 11</option>
  <option value="OpenGL">OpenGL</option>
  <option value="Software">Software (CPU Preciso)</option>
</select>
```

## Referência PCSX2 (Clean-Room)

A pasta `cpp-imgui-ps5/` contém código C++ GPL-3.0+ derivado do PCSX2 mostrando:

### Valores do Enum GSRendererType (do PCSX2)
```cpp
Auto = -1
DX11 = 3
DX12 = 15
OGL = 12
VK = 14
SW = 13
Null = 11
```

### Opções de Backend GPU no PCSX2
- **Direct3D 11/12**: Windows-only, usa API Direct3D 11/12
- **OpenGL**: Cross-platform, usa OpenGL 3.x+
- **Vulkan**: Cross-platform, usa Vulkan API
- **Software (SW)**: Rasterização CPU (implementação atual PCS5)

## Alterações Aplicadas

### UI Fixes (web-ps5-ui/public/index.html)

1. **Página de Configurações de Gráficos**: Agora mostra apenas renderizador Software com label de status em desenvolvimento
2. **Chip do Hero**: Alterado de "3x 1080p Vulkan" para "3x Upscale (Software)"
3. **Opções de Perfil de Jogo**: Alterado de "6x Vulkan"/"3x 1080p Vulkan" para "6x Upscale"/"3x 1080p"
4. **Renderizador Específico por Jogo**: Agora mostra apenas Software com label de status em desenvolvimento

### Correções de Código

1. **app.js** (linha 373): Chip do hero mostra "Software Renderer" em vez de `${c.renderer || 'Vulkan'}`
2. **app.js** (linha 382): Seletor de renderizador da config padrão para 'Software'
3. **PCS5Config.cs** (linha 70): Valor padrão do `Renderer` alterado de "Software GS (Nativo)" para "Software"

## Estratégia de Implementação GPU (Próximos Passos)

### Opção A: WebGL Backend (Recomendado para Web UI)
- Usar WebGL 2.0 para renderizar o framebuffer
- `Bitmap` do System.Drawing pode ser lido como Uint8Array
- Enviar para GPU como textura, renderizar com quad full-screen

### Opção B: Backend Nativo via P/Invoke (para app Windows)
- Criar DLL nativa C++/C# usando SharpDX/Vortice.DirectX3D11/12
- Ou usar OpenTK/Veldian para OpenGL/Vulkan

### Abordagem Clean-Room

1. Estudar renderizadores GS do PCSX2 - entender pipeline GS, formatos de textura, shaders
2. Projetar abstração C# - interface `IGpuRenderer`
3. Implementar WebGL renderer - aproveita GPU do navegador via WebView2
4. Opcional: backends nativos para cenários críticos

## Conclusão

O projeto PCS5 agora compila corretamente com a interface alinhada com a realidade (apenas software). A lacuna de arquitetura (nenhum backend GPU) foi documentada, e o caminho forward está claro: implementar WebGL ou backends nativos GPU usando PCSX2 como referência técnica para os algoritmos de renderização GS.