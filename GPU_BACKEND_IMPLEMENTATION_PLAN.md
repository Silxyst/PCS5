# GPU Backend Implementation Plan for PCS5

## Overview

Implement OpenGL/Vulkan backend for PS2 GS rendering using PCSX2 as clean-room technical reference.

## Target Platforms

| Renderer | Platform | Value | Status |
|----------|----------|-------|--------|
| Software (SW) | All | 13 | ✅ Already implemented |
| OpenGL (OGL) | All | 12 | 🔄 To implement |
| Vulkan (VK) | All | 14 | 🔄 To implement |
| Direct3D 11 | Windows | 3 | 🔄 Future |
| Direct3D 12 | Windows | 15 | 🔄 Future |
| Metal | Apple | 17 | 🔄 Future |

## Current Architecture

```
IOP (CPU) → EE (CPU) → VU0/VU1 → Bus → GS (Graphics Synthesizer)
                                      ↓
                              GsRenderer.cs (Software)
                                      ↓
                           System.Drawing.Bitmap → PNG/Export
```

### GsRenderer.cs Current Workflow (Software)

1. **GS Register Writes**: `WriteInternalRegister()` sets up state
2. **Primitive Assembly**: Vertices batched in `_vtxQueue`
3. **Software Rasterization**: 
   - `RasterPoint()`, `RasterLine()`, `RasterTriangle()`, `RasterSprite()`
   - Direct pixel writes via `PlotPixelUnlocked()`
4. **Texture Sampling**: `SampleTexture()`, `SampleClut()`
5. **Framebuffer**: Software RGBA buffer `_rgba`, depth buffer `_zbuf`

### PCSX2 Reference Enum Values (GSRendererType)

```cpp
Auto = -1
DX11 = 3          // Windows only
DX12 = 15         // Windows only  
OGL = 12          // All platforms
VK = 14           // All platforms
SW = 13           // Software (current PCS5)
Null = 11         // Null backend
Metal = 17        // Apple only
```

## Implementation Strategy

### Phase 1: OpenGL Backend (Recommended starting point)

**Reasoning**:
- Cross-platform (Windows/Linux/macOS)
- Mature C# bindings (OpenTK)
- Simpler than Vulkan (no command buffers, explicit sync)
- WebView2 supports OpenGL contexts

**Implementation Plan**:

#### 1. Add OpenTK Dependency
```xml
<!-- PCS5.Core.csproj -->
<PackageReference Include="OpenTK" Version="4.8.5" />
```

#### 2. Create OpenGLRenderer.cs
```csharp
// pcs5-core/Hardware/OpenGLRenderer.cs
namespace PCS5.Core.Hardware;

public class OpenGLRenderer : IGpuRenderer
{
    private int _framebufferTexture;
    private int _renderbuffer;
    private int _vao, _vbo;
    private int _shaderProgram;
    
    public void Initialize(int width, int height) { ... }
    public void RenderFrame(byte[] rgbaData) { ... }
    public IntPtr GetTexturePtr() => (IntPtr)_framebufferTexture;
    public void Dispose() { ... }
}
```

#### 3. OpenGL Shader Pipeline (GS-equivalent)

**Vertex Shader** (transforms PS2 coordinates to OpenGL):
```glsl
#version 330 core
layout(location = 0) in vec2 aPos;   // PS2 GS coordinates
layout(location = 1) in vec4 aColor; // RGBA
layout(location = 2) in vec2 aTexCoord; // Texture coords

uniform vec2 u_ScreenSize;  // Width, Height
uniform mat4 u_Transform;   // From PS2 to OpenGL coords

out vec4 v_Color;
out vec2 v_TexCoord;

void main() {
    // GS Y-flip: GS origin is top-left, OpenGL is bottom-left
    vec2 posGL = aPos / u_ScreenSize * 2.0 - 1.0;
    posGL.y = -posGL.y;  // Flip Y
    gl_Position = u_Transform * vec4(posGL, 0.0, 1.0);
    v_Color = aColor;
    v_TexCoord = aTexCoord;
}
```

**Fragment Shader** (replicates GS blending):
```glsl
#version 330 core
in vec4 v_Color;
in vec2 v_TexCoord;

out vec4 FragColor;

uniform sampler2D u_Tex;
uniform bool u_TextureEnabled;
uniform int u_BlendMode; // 0=none, 1=normal, 2-add, 3=subtract

void main() {
    vec4 texColor = u_TextureEnabled ? texture(u_Tex, v_TexCoord) : vec4(1.0);
    vec4 srcColor = v_Color;
    
    // GS blending modes
    if (u_BlendMode == 0) {
        FragColor = srcColor * texColor;
    } else if (u_BlendMode == 1) {
        FragColor = srcColor * texColor; // Normal alpha
    }
    // Add other blend modes...
}
```

#### 4. Data Structures for GPU

```csharp
// Vertex data for GPU rendering
struct GsVertexForGpu
{
    public Vector2 Position;  // PS2 GS coords (0-1024, 0-512 scaled)
    public uint ColorARGB;    // Packed ARGB (GS packing)
    public Vector2 TexCoord;  // UV coords
    public float Q;           // Perspective Q
}

// Texture cache (CLUT palettes)
class GsTexture
{
    public int GLOpenGLHandle;
    public int Width, Height;
    public int Format; // PSM format enum
}
```

### Phase 2: Vulkan Backend (Future)

**Reasoning**:
- Better performance (less driver overhead)
- Explicit control (like PS2 GS)
- Required for high-resolution upscaling

**Implementation requires**:
1. `Vortice.Vulkan` or `SharpVulkan` packages
2. `VkRenderer.cs` with full Vulkan lifecycle
3. Command buffer recording for every draw call
4. Descriptor sets for textures

### Phase 3: Integration Points

#### 3.1 GsRenderer Modifications
```csharp
public enum GsRendererType
{
    Auto = -1,
    DX11 = 3,
    DX12 = 15,
    OGL = 12,
    VK = 14,
    SW = 13,
    Null = 11
}

public sealed class GsRenderer
{
    public GsRendererType Type { get; set; } = GsRendererType.SW;
    private IGpuRenderer? _gpuRenderer;
    
    public void Initialize(GsRendererType type, int width, int height)
    {
        Type = type;
        if (type == GsRendererType.OGL)
            _gpuRenderer = new OpenGLRenderer();
        else if (type == GsRendererType.SW)
            _gpu = null; // Use software
        
        _gpuRenderer?.Initialize(width, height);
    }
}
```

#### 3.2 PS2System Integration
```csharp
// pcs5-core/PS2System.cs
public void Configure(string saveStatesDir, int upscale = 1, bool frameLimiter = true, 
    double speedMultiplier = 1.0, string renderer = "Software")
{
    _saveStatesDir = saveStatesDir;
    
    // Parse renderer type
    var gsType = renderer switch
    {
        "OpenGL" => GsRendererType.OGL,
        "Vulkan" => GsRendererType.VK,
        "Software" => GsRendererType.SW,
        _ => GsRendererType.SW
    };
    
    Gs.Initialize(gsType, 640, 448, upscale); // Pass renderer type
    _frameLimiter = frameLimiter;
    _speedMultiplier = Math.Clamp(speedMultiplier, 0.25, 4.0);
}
```

#### 3.3 Snapshot for WebView2
```csharp
public (int Width, int Height, byte[] Rgba) SnapshotFramebuffer()
{
    if (_gpuRenderer != null && _gpuRenderer is OpenGLRenderer gl)
    {
        // Read pixels from GPU framebuffer to CPU
        int texId = gl.GetFramebufferTextureId();
        // Use glReadPixels or PBO for async
        return ReadPixelsFromGL(texId);
    }
    else
    {
        // Software path (existing)
        lock (_fbLock)
        {
            byte[] copy = new byte[_rgba.Length];
            Buffer.BlockCopy(_rgba, 0, copy, 0, _rgba.Length);
            return (_fbWidth, _fbHeight, copy);
        }
    }
}
```

## Key PS2 GS Concepts for GPU Implementation

### Coordinate System Conversion
- PS2 GS: X: 0-1023, Y: 0-511 (top-left origin)
- OpenGL: NDC: -1 to 1 (bottom-left origin)
- Need Y-flip transform

### PS2 Texture Formats (PSM)
| PSM | Format | Description |
|-----|--------|-------------|
| 0 | PSMCT32 | 32-bit RGBA |
| 1 | PSMCT24 | 24-bit RGB |
| 2 | PSMCT16 | 16-bit RGBA555 |
| 3 | PSMCT16S | 16-bit RGB565 |
| 4 | PSMTCT32 | 32-bit palette index |
| 19 | PSMT8 | 8-bit palette index |
| 20 | PSMT4 | 4-bit palette index |

### GS Blending Modes
- **ABE (Alpha BLEND Enable)**
- **FG/DST**: Source/Destination blend factors
- **ALPHA**: Alpha value source (register vs vertex)

### CLUT (Color LookUp Table)
- Textures with PSMT8/PSMT4 use 4-bit/8-bit indices
- CLUT stored in VRAM at CBP (Color Base Pointer)
- Need GPU texture cache for CLUT lookups

## Clean-Room Development Approach

### Step 1: Study PCSX2 Open Source
1. Read `GSRenderer.cpp` - understand the abstraction layer
2. Read `GSRendererHW.cpp` - OpenGL/Vulkan backends
3. Read `GSDraw.cpp` - primitive drawing
4. Study `PixelMapper.h` - PS2 to host conversion

### Step 2: Design C# Interfaces
```csharp
public interface IGpuRenderer : IDisposable
{
    void Initialize(int width, int height);
    void Clear(byte r, byte g, byte b, byte a);
    void SetViewport(int x, int y, int width, int height);
    void DrawPrimitives(GsVertex[] vertices, int count, GsPrimitiveType type);
    void SetTexture(int unit, GsTexture texture);
    void SetBlendMode(GsBlendState state);
    (int Width, int Height, byte[] Rgba) SnapshotFramebuffer();
}
```

### Step 3: Implement OpenGL First
- Start with basic triangle rendering
- Add texture mapping
- Implement GS blending modes
- Add CLUT support

### Step 4: Profile and Optimize
- Measure CPU vs GPU performance
- Implement vertex buffers
- Use instancing for sprites
- Consider compute shaders for post-processing

## Files to Create/Modify

| File | Action | Purpose |
|------|--------|---------|
| `GsRendererType.cs` | Create | Enum for renderer types |
| `IGpuRenderer.cs` | Create | GPU renderer interface |
| `OpenGLRenderer.cs` | Create | OpenGL backend |
| `VulkanRenderer.cs` | Create | Vulkan backend (Phase 2) |
| `GsRenderer.cs` | Modify | Add GPU path, initialize choice |
| `PS2System.cs` | Modify | Accept renderer parameter |
| `PCS5Config.cs` | Modify | Add renderer options |
| `PCS5Server.cs` | Modify | Pass renderer to Configure |

## Dependencies to Add

```xml
<!-- OpenTK for OpenGL -->
<PackageReference Include="OpenTK" Version="4.8.5" />

<!-- Or for Vulkan -->
<PackageReference Include="Vortice.Direct3D12" Version="5.0.0" />
<PackageReference Include="Vortice.Vulkan" Version="5.0.0" />
```

## Risk Assessment

| Risk | Mitigation |
|------|------------|
| OpenGL context in WebView2 | Test with CreateWebGLContext |
| Y-flip coordinate issues | Verify with simple quad |
| PS2 packed vertex formats | Implement bit extraction tests |
| CLUT palette handling | Implement 8-bit/4-bit lookup |
| Performance (still software for complex cases) | Hybrid: simple primitives GPU, complex software |

## Next Steps

1. **Add OpenTK package** to PCS5.Core.csproj
2. **Create IGpuRenderer interface**
3. **Create OpenGLRenderer skeleton** with basic setup
4. **Modify GsRenderer** to optionally use GPU path
5. **Test with simple primitive** in emulator core
6. **Implement full pipeline** iteratively

## References

- PCSX2 Source: `cpp-imgui-ps5/` contains clean-room derived C++ code
- PCSX2 Documentation: https://pcsx2.dev/docs/
- OpenTK Documentation: https://docs.opentk.api/
- OpenGL 3.3 Core Profile: Modern shader-based rendering