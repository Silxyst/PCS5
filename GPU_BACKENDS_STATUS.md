# GPU Backend Implementation Status

## Build Status
- **Errors: 0**
- **Warnings: 65 on clean build / 18 on incremental** (NU1603 OpenTK dependency version resolution, unused fields, nullable refs — all acceptable)
- **Last verified**: clean `dotnet build` on net10.0-windows succeeded with 0 errors

## Target Framework
- **net10.0-windows** (migrated from net8.0-windows)
- `AllowUnsafeBlocks=true` (required for Vortice.Vulkan native interop)
- `UseWindowsForms=true` (for native window handle integration)

## GPU Renderers Implemented

### 1. OpenGL Renderer (`OpenGLRenderer.cs`)
- **Status**: ✅ Fully implemented
- **Technology**: OpenTK 4.9.0, OpenGL 4.5+ Core Profile
- **Features**:
  - Shader-based rendering pipeline
  - Framebuffer Object (FBO) support
  - Proper vertex/fragment shaders with GS coordinate transformation
  - Y-flip correction for GS to OpenGL coordinate system
  - Alpha blending support
  - PNG export via System.Drawing
  - Proper resource disposal

### 2. Vulkan Renderer (`VulkanRenderer.cs`)
- **Status**: ✅ Native Vulkan implementation (compiles cleanly)
- **Technology**: Vortice.Vulkan 3.4.0, Vulkan 1.3 Core Profile
- **Features**:
  - Vulkan instance creation via `Vulkan.vkCreateInstance` with `VkVersion.Version_1_3`
  - Native Win32 surface creation (`vkCreateWin32SurfaceKHR`) with headless fallback
  - Physical device enumeration and queue family selection (graphics queue)
  - Logical device creation with swapchain extension
  - Dispatch tables via `Vulkan.GetApi(instance)` → `VkInstanceApi` / `VkDeviceApi`
  - Offscreen framebuffer image creation (`vkCreateImage`, `vkAllocateMemory`, `vkBindImageMemory`)
  - Image view creation (`vkCreateImageView`)
  - Memory type selection via `vkGetPhysicalDeviceMemoryProperties`
  - Proper resource cleanup in reverse creation order via `VkDeviceApi`/`VkInstanceApi`
  - Test-pattern PNG export fallback via System.Drawing
- **Vortice 3.4.0 API notes**:
  - No `VkApiVersion` type or `Version13` constant — uses `VkVersion.Version_1_3`
  - Strings via `VkStringInterop.ConvertToUnmanaged` and `VkStringArray`
  - Extension names are `ReadOnlySpan<byte>` properties on static class `Vulkan`
  - All device functions on `VkDeviceApi`; instance functions on `VkInstanceApi`
  - Handle comparisons use `.Handle != 0` (not `IntPtr.Zero` — ambiguous with ulong)
  - Enum members: `VkQueueFlags.Graphics`, `VkImageType.Image2D`, `VkSampleCountFlags.Count1`
- **Known limitations**:
  - GPU readback (`GetFramebufferBytes`) currently returns a zeroed buffer — full `vkCmdCopyImageToBuffer` + map path is future work
  - Full swapchain, render pass, and pipeline objects are scaffolded but not yet wired for actual drawing
  - Falls back to headless mode when Vulkan is unavailable (no SDK/driver)

## Architecture

### GsRenderer.cs Integration
```csharp
public enum GsRendererType
{
    Auto = -1,
    DX11 = 3,    // Future implementation
    DX12 = 15,   // Future implementation
    OGL = 12,    // OpenGL - ✅ Implemented
    VK = 14,     // Vulkan - ✅ Native implementation (compiles)
    SW = 13,     // Software (CPU) fallback
    Null = 11    // Null device (headless)
}
```

### IGpuRenderer Interface
- `Name` property (renderer label)
- `Width` / `Height` / `UpscaleFactor` properties
- `IsInitialized` / `IsHeadless` properties
- `Initialize(width, height, upscale)` method
- `Clear(r, g, b, a)` method
- `SetViewport(x, y, width, height)` method
- `Reset()` method
- `GetFramebufferBytes()` method
- `GetFramebufferWidth()` / `GetFramebufferHeight()` methods
- `ExportPng()` method
- `IDisposable` implementation

## Web UI Updates
- Updated `index.html` to show OpenGL and Vulkan options
- Vulkan option labeled as "Em desenvolvimento" (in development)
- Default renderer changed to OpenGL in `app.js`
- Performance profile label updated to reflect Vulkan's development status

## Dependencies
```xml
<PackageReference Include="OpenTK" Version="4.9.0" />
<PackageReference Include="Vortice.Vulkan" Version="3.4.0" />
```

## Notes
- OpenGL backend requires a valid OpenGL context before initialization
- Vulkan backend requires:
  1. Vulkan SDK / runtime installed (for actual GPU execution)
  2. Vortice.Vulkan 3.4.0 NuGet package (✅ added)
  3. Native windowing integration (Win32 surface via `GetConsoleWindow`/`GetModuleHandle`; headless fallback when no window)
- The Vulkan renderer compiles cleanly; runtime Vulkan execution depends on driver availability

## PCSX2 Reference
All implementations are clean-room based on public PCSX2 documentation:
- GS register behavior (Frame1, Frame2, Tex0, Clamp, Alpha, Test, etc.)
- Primitive rasterization (Point, Line, Triangle, Sprite)
- Texture sampling modes
- Blending equations
- Z-buffer handling
- GS renderer pipeline architecture (Vertex → Primitive Assembly → Fragment → Color Write)

## Next Steps
1. Wire up swapchain, render pass, and graphics pipeline for actual Vulkan drawing
2. Implement GPU readback for framebuffer extraction (`vkCmdCopyImageToBuffer`)
3. Integrate Vulkan renderer with GS register state for real PS2 rendering
4. Add runtime Vulkan tests (requires GPU/driver)
5. Consider validation layers for debugging Vulkan API usage
