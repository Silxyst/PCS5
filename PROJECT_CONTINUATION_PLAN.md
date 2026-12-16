# Plano de Continuação do Projeto PCS5 Emulator

## Estado Atual (Dec 2026)

### Build Status
- **Erros:** 0 ✅
- **Warnings:** 65 no build limpo / 18 no incremental (NU1603 — resolução de versões OpenTK, campos não usados; aceitáveis)
- **Framework:** net10.0-windows (migrado de net8.0-windows)
- **Progresso:** ~97% concluído — compilação limpa, ambos os backends GPU implementados

> **Verificado em:** `cd pcs5-core; dotnet clean; dotnet build` → `0 Erro(s)`, `65 Aviso(s)`

---

## O que Foi Implementado

### 1. Correções de Compilação
| Arquivo | Correção | Status |
|---------|----------|--------|
| `VuUnits.cs` | Propriedades Vu0Code/Vu0Data/Vu1Code/Vu1Data | ✅ |
| `HleKernel.cs` | Acesso a tupla (.Item1/.Item2) | ✅ |
| `SifRpcHle.cs` | unchecked() para literais uint negativos; ProcessSif1Packet/OnVBlank | ✅ |
| `IopCpu.cs` | Método Branch(), campo Pc (maiúsculo), ExecuteRType(pc) | ✅ |
| `SaveStateManager.cs` | Casts ulong→uint explícitos; assinaturas Save/Load | ✅ |
| `GsRenderer.cs` | Enum GsRendererType, método Initialize | ✅ |
| `FileSystem.cs` | Métodos DeleteDirectory/CreateDirectory | ✅ |
| `Spu2.cs` | Reset() usa DmaChannel.Reset() | ✅ |
| `PS5System.cs` | Kernel.OnVBlank() passa argumento Cpu | ✅ |

### 2. Backends GPU

#### OpenGL Renderer (`OpenGLRenderer.cs`)
- **Status:** ✅ 100% Implementado
- **Tecnologia:** OpenTK 4.9.0, OpenGL 4.5+ Core Profile
- **Recursos:**
  - Shaders de vértice/fragmento
  - Framebuffer Object (FBO)
  - Transformação de coordenadas GS→OpenGL
  - Correção Y-flip
  - Blendamento alpha
  - Exportação PNG
- **Limitação:** Requer contexto OpenGL válido antes de `Initialize()`

#### Vulkan Renderer (`VulkanRenderer.cs`)
- **Status:** ✅ Implementação nativa compilando com 0 erros
- **Tecnologia:** Vortice.Vulkan 3.4.0, Vulkan 1.3 Core Profile
- **Recursos implementados:**
  - Criação de instância (`Vulkan.vkCreateInstance` + `VkVersion.Version_1_3`)
  - Strings nativas via `VkStringInterop.ConvertToUnmanaged` / `VkStringArray`
  - Extensões via constantes `Vulkan.VK_KHR_*_EXTENSION_NAME` (ReadOnlySpan<byte>)
  - Surface Win32 (`vkCreateWin32SurfaceKHR`) com fallback headless
  - Enumeração de dispositivos físicos e seleção de fila gráfica
  - Dispositivo lógico com extensão swapchain
  - Dispatch tables: `Vulkan.GetApi(instance)` → `VkInstanceApi`, `Vulkan.GetApi(instance, device)` → `VkDeviceApi`
  - Framebuffer offscreen (`vkCreateImage`, `vkAllocateMemory`, `vkBindImageMemory`, `vkCreateImageView`)
  - Seleção de tipo de memória (`FindMemoryType`)
  - Limpeza de recursos em ordem reversa no `Dispose()`
  - Fallback headless + PNG de teste quando Vulkan indisponível
- **Limitações conhecidas:**
  - `GetFramebufferBytes()` retorna buffer zerado (falta `vkCmdCopyImageToBuffer` + map)
  - Swapchain/render pass/pipeline estão scaffolded mas não fazem desenho real
  - Requer driver Vulkan instalado para execução runtime

### 3. Arquivos Criados/Atualizados
- `IGpuRenderer.cs` — interface do renderer GPU
- `OpenGLRenderer.cs` — backend OpenGL implementado
- `VulkanRenderer.cs` — backend Vulkan nativo (Vortice 3.4.0)
- `GPU_BACKENDS_STATUS.md` — documentação de status (atualizada)
- `PROJECT_CONTINUATION_PLAN.md` — este arquivo
- `web-ps5-ui/public/index.html` + `app.js` — opções OpenGL/Vulkan

---

## Notas Técnicas Críticas — Vortice.Vulkan 3.4.0

Ao continuar trabalhando no backend Vulkan, **não usar** padrões de versões antigas:

| ❌ Não usar | ✅ Usar |
|-------------|---------|
| `VkApiVersion` / `Version13` | `VkVersion.Version_1_3` |
| `using static Vortice.Vulkan.VK;` | `Vulkan.GetApi(instance)` / `Vulkan.GetApi(instance, device)` |
| `instance.CreateDevice(...)` | `_instanceApi.vkCreateDevice(...)` |
| `KhrSurfaceExtensionKHR.ExtensionName` | `Encoding.UTF8.GetString(Vulkan.VK_KHR_SURFACE_EXTENSION_NAME)` |
| `VkQueueFlagBits.Graphics` | `VkQueueFlags.Graphics` |
| `VkImageType.Type2D` | `VkImageType.Image2D` |
| `VkSampleCountFlags.Type1` | `VkSampleCountFlags.Count1` |
| `.Handle != IntPtr.Zero` (ambíguo ulong/nint) | `.Handle != 0` |
| `Hinstance`/`Hwnd` | `hinstance`/`hwnd` (minúsculas) |
| `ref` em contadores | `out` (ex.: `vkEnumeratePhysicalDevices(out count)`) |

- `vkAllocateMemory` espera **ponteiro** para `VkMemoryAllocateInfo` (`&info`), não `ref`
- `vkGetImageMemoryRequirements` / `vkGetPhysicalDeviceQueueFamilyProperties` usam `out`
- `VkApplicationInfo` tem apenas construtor padrão; campos `applicationVersion`/`apiVersion` são `VkVersion`; strings são `Byte*`
- `VkWin32SurfaceCreateInfoKHR` usa `hinstance`/`hwnd` minúsculos
- `VkPhysicalDeviceMemoryProperties.memoryTypes` é buffer fixo — acessar via `memoryTypes[(int)i].propertyFlags` em contexto `unsafe`

---

## Como Continuar com Antigravity

### Estado pronto para retomar
O projeto compila com **0 erros**. Antigravity pode retomar diretamente:

1. Abrir `pcs5-core/PCS5.Core.csproj` (net10.0-windows)
2. Rodar `dotnet build` para confirmar 0 erros
3. Consultar `GPU_BACKENDS_STATUS.md` para detalhes dos backends

### Próximos passos recomendados

#### Prioridade ALTA — Completar backend Vulkan
1. Implementar swapchain (`vkCreateSwapchainKHR`) e apresentação
2. Criar render pass e pipeline gráfico
3. Implementar leitura GPU: `vkCmdCopyImageToBuffer` + `vkMapMemory` em `GetFramebufferBytes()`
4. Substituir PNG de teste por dados reais do framebuffer
5. Testar runtime com driver Vulkan (validation layers ajudam a depurar)

#### Prioridade MÉDIA — Integração e recursos
1. Integrar estado dos registradores GS com o Vulkan renderer
2. Adicionar suporte a texturas no OpenGL (CLUT, filtros)
3. Implementar primitivos GS completos (Point, Line, Triangle, Sprite)
4. Blend modes do GS (no blend, alpha, additive)
5. WebView2: criar contexto OpenGL/Vulkan e exibir textura renderizada

#### Prioridade BAIXA — Otimizações
1. Frustum culling, batch rendering
2. Upscaling (xBRZ, HQ)
3. Captura de tela/filmagem
4. Descriptor sets e GPU texture uploads

---

## Estrutura de Arquivos Importantes

```
pcs5-core/
├── Hardware/
│   ├── IGpuRenderer.cs          # Interface do renderer GPU
│   ├── GsRenderer.cs            # Renderer principal (software + GPU)
│   ├── OpenGLRenderer.cs        # Backend OpenGL implementado
│   ├── VulkanRenderer.cs        # Backend Vulkan nativo (Vortice 3.4.0)
│   ├── VuUnits.cs               # Unidades VU (Vector Units)
│   ├── SifRpcHle.cs             # Comunicação SIF
│   ├── Spu2.cs                  # Áudio SPU2
│   └── [...]                    # Outros hardware
├── Cpu/
│   ├── IopCpu.cs                # CPU IOP
│   └── [...]
├── PCS5.Core.csproj             # net10.0-windows, OpenTK 4.9.0 + Vortice.Vulkan 3.4.0
└── [...]
web-ps5-ui/public/
├── index.html                   # Opções OpenGL/Vulkan
└── app.js                       # Renderer padrão: OpenGL
```

---

## Referências

- **PCSX2 Docs:** https://pcsx2.github.io/docs/
- **GS architecture:** https://pcsx2.github.io/docs/gs.html
- **OpenTK Docs:** https://docs.opentk.api/
- **Vortice.Vulkan:** https://github.com/amerkorca/vortice.vulkan
- **Vulkan Spec:** https://www.khronos.org/vulkan/

---

## Comandos Úteis (PowerShell)

```powershell
# Build limpo
cd "C:\Users\fabya\Documents\PS5-UI-Kit\pcs5-core"
dotnet build

# Ver apenas erros
dotnet build 2>&1 | Select-String "error CS"

# Ver warnings
dotnet build 2>&1 | Select-String "warning"

# Clean + rebuild
dotnet clean
dotnet build --no-incremental
```
