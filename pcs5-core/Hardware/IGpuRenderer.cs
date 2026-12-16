// language: C#, file: pcs5-core/Hardware/IGpuRenderer.cs, target: PCS5 Clean-Room PS2 Emulator GPU Backend
using System;

namespace PCS5.Core.Hardware;

/// <summary>
/// GPU Renderer interface for PS2 GS rendering backends.
/// Clean-room implementation using PCSX2 as technical reference.
/// </summary>
public interface IGpuRenderer : IDisposable
{
    /// <summary>
    /// Gets the current framebuffer width in pixels.
    /// </summary>
    int Width { get; }
    
    /// <summary>
    /// Gets the current framebuffer height in pixels.
    /// </summary>
    int Height { get; }
    
    /// <summary>
    /// Gets the upscale factor (1x, 2x, 3x, etc.).
    /// </summary>
    int UpscaleFactor { get; }
    
    /// <summary>
    /// Initializes the renderer with specified dimensions.
    /// </summary>
    /// <param name="width">Base framebuffer width (640 for PS2).</param>
    /// <param name="height">Base framebuffer height (448 for PS2).</param>
    /// <param name="upscale">Upscale factor (1-6).</param>
    void Initialize(int width, int height, int upscale = 1);
    
    /// <summary>
    /// Clears the framebuffer with specified color.
    /// </summary>
    void Clear(byte r, byte g, byte b, byte a);
    
    /// <summary>
    /// Sets the viewport for rendering.
    /// </summary>
    void SetViewport(int x, int y, int width, int height);
    
    /// <summary>
    /// Resets the renderer state.
    /// </summary>
    void Reset();
    
    /// <summary>
    /// Returns the current framebuffer as RGBA bytes for snapshot/export.
    /// The returned array is in RGBA format (4 bytes per pixel).
    /// </summary>
    byte[] GetFramebufferBytes();
    
    /// <summary>
    /// Gets the width of the current framebuffer.
    /// </summary>
    int GetFramebufferWidth();
    
    /// <summary>
    /// Gets the height of the current framebuffer.
    /// </summary>
    int GetFramebufferHeight();
    
    /// <summary>
    /// Exports the framebuffer as PNG bytes.
    /// </summary>
    byte[] ExportPng();
    
    /// <summary>
    /// Returns the name of this renderer (e.g., "OpenGL", "Vulkan", "Software").
    /// </summary>
    string Name { get; }
}