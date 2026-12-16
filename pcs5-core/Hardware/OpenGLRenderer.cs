// language: C#, file: pcs5-core/Hardware/OpenGLRenderer.cs, target: PCS5 Clean-Room PS2 Emulator OpenGL Backend
using System;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace PCS5.Core.Hardware;

/// <summary>
/// OpenGL backend for PS2 GS rendering.
/// Clean-room implementation using PCSX2 as technical reference.
/// Target: OpenGL 4.5+ Core Profile
/// 
/// NOTE: Requires a valid OpenGL context to be current before calling Initialize().
/// This is typically created by the host application (WebView2 or native window).
/// </summary>
public class OpenGLRenderer : IGpuRenderer
{
    private int _width;
    private int _height;
    private int _upscale;
    
    // OpenGL objects
    private int _framebufferObject;
    private int _framebufferTexture;
    private int _depthRenderbuffer;
    
    // Shaders - GS-equivalent
    private readonly int _shaderProgram;
    private int _uniformScreenSize;
    private int _uniformTransform;
    
    public string Name => "OpenGL";
    public int Width => _width;
    public int Height => _height;
    public int UpscaleFactor => _upscale;

    public OpenGLRenderer()
    {
        // Compile shaders during construction (context must be current later)
        int vertShader = CreateShader(ShaderType.VertexShader, VertexShaderSource);
        int fragShader = CreateShader(ShaderType.FragmentShader, FragmentShaderSource);
        
        _shaderProgram = GL.CreateProgram();
        GL.AttachShader(_shaderProgram, vertShader);
        GL.AttachShader(_shaderProgram, fragShader);
        GL.LinkProgram(_shaderProgram);
        
        GL.GetProgram(_shaderProgram, GetProgramParameterName.LinkStatus, out int linkStatus);
        if (linkStatus == 0)
        {
            string log = GL.GetProgramInfoLog(_shaderProgram);
            throw new Exception($"OpenGL shader link failed: {log}");
        }
        
        GL.DeleteShader(vertShader);
        GL.DeleteShader(fragShader);
        
        // Get uniform locations
        GL.UseProgram(_shaderProgram);
        _uniformScreenSize = GL.GetUniformLocation(_shaderProgram, "u_ScreenSize");
        _uniformTransform = GL.GetUniformLocation(_shaderProgram, "u_Transform");
    }

    public void Initialize(int width, int height, int upscale = 1)
    {
        _width = width;
        _height = height;
        _upscale = upscale;
        
        CreateFramebuffer();
    }

    public void Clear(byte r, byte g, byte b, byte a)
    {
        GL.ClearColor(r / 255.0f, g / 255.0f, b / 255.0f, a / 255.0f);
        GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
    }

    public void SetViewport(int x, int y, int width, int height)
    {
        GL.Viewport(x, y, width, height);
    }

    public void Reset()
    {
        Clear(0, 0, 0, 255);
    }

    public byte[] GetFramebufferBytes()
    {
        int pixels = _width * _height;
        byte[] rgba = new byte[pixels * 4];
        
        GL.ReadPixels(0, 0, _width, _height, OpenTK.Graphics.OpenGL4.PixelFormat.Rgba, 
                      OpenTK.Graphics.OpenGL4.PixelType.UnsignedByte, rgba);
        
        // Flip Y for correct orientation
        for (int row = 0; row < _height / 2; row++)
        {
            for (int col = 0; col < _width; col++)
            {
                int idx1 = (row * _width + col) * 4;
                int idx2 = ((_height - 1 - row) * _width + col) * 4;
                
                // Swap RGBA bytes
                (byte r0, byte g0, byte b0, byte a0) = (rgba[idx1], rgba[idx1+1], rgba[idx1+2], rgba[idx1+3]);
                (byte r2, byte g2, byte b2, byte a2) = (rgba[idx2], rgba[idx2+1], rgba[idx2+2], rgba[idx2+3]);
                
                rgba[idx1] = r2; rgba[idx1+1] = g2; rgba[idx1+2] = b2; rgba[idx1+3] = a2;
                rgba[idx2] = r0; rgba[idx2+1] = g0; rgba[idx2+2] = b0; rgba[idx2+3] = a0;
            }
        }
        
        return rgba;
    }

    public int GetFramebufferWidth() => _width;
    public int GetFramebufferHeight() => _height;

    public byte[] ExportPng()
    {
        int w = GetFramebufferWidth();
        int h = GetFramebufferHeight();
        byte[] rgba = GetFramebufferBytes();
        
        // Use System.Drawing for PNG export
        using var bitmap = new System.Drawing.Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        var rect = new System.Drawing.Rectangle(0, 0, w, h);
        var data = bitmap.LockBits(rect, System.Drawing.Imaging.ImageLockMode.WriteOnly, 
                                   System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        try
        {
            byte[] bgra = new byte[rgba.Length];
            for (int i = 0; i < rgba.Length; i += 4)
            {
                bgra[i] = rgba[i + 2];     // B
                bgra[i + 1] = rgba[i + 1]; // G
                bgra[i + 2] = rgba[i];     // R
                bgra[i + 3] = rgba[i + 3]; // A
            }
            System.Runtime.InteropServices.Marshal.Copy(bgra, 0, data.Scan0, bgra.Length);
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
        using var ms = new System.IO.MemoryStream();
        bitmap.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
        return ms.ToArray();
    }

    public void Dispose()
    {
        if (_shaderProgram != 0)
        {
            GL.DeleteProgram(_shaderProgram);
        }
        if (_framebufferTexture != 0)
        {
            GL.DeleteTexture(_framebufferTexture);
        }
        if (_depthRenderbuffer != 0)
        {
            GL.DeleteRenderbuffer(_depthRenderbuffer);
        }
        if (_framebufferObject != 0)
        {
            GL.DeleteFramebuffer(_framebufferObject);
        }
    }

    private void CreateFramebuffer()
    {
        // Create framebuffer object
        _framebufferObject = GL.GenFramebuffer();
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, _framebufferObject);
        
        // Create color texture
        _framebufferTexture = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, _framebufferTexture);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8, 
                      _width, _height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, IntPtr.Zero);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        GL.FramebufferTexture(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, 
                              _framebufferTexture, 0);
        
        // Create depth-stencil renderbuffer
        _depthRenderbuffer = GL.GenRenderbuffer();
        GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer, _depthRenderbuffer);
        GL.RenderbufferStorage(RenderbufferTarget.Renderbuffer, RenderbufferStorage.Depth24Stencil8, 
                               _width, _height);
        GL.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthStencilAttachment, 
                                   RenderbufferTarget.Renderbuffer, _depthRenderbuffer);
        
        // Check framebuffer completeness
        var status = GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
        if (status != FramebufferErrorCode.FramebufferComplete)
        {
            throw new Exception($"OpenGL Framebuffer incomplete: {status}");
        }
        
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
    }

    private static int CreateShader(ShaderType type, string source)
    {
        int shader = GL.CreateShader(type);
        GL.ShaderSource(shader, source);
        GL.CompileShader(shader);
        
        GL.GetShader(shader, ShaderParameter.CompileStatus, out int status);
        if (status == 0)
        {
            string log = GL.GetShaderInfoLog(shader);
            GL.DeleteShader(shader);
            throw new Exception($"OpenGL shader compilation failed ({type}): {log}");
        }
        
        return shader;
    }

    // Vertex shader: transforms PS2 GS coordinates to OpenGL NDC
    private const string VertexShaderSource = @"
#version 330 core
layout(location = 0) in vec2 aPos;
layout(location = 1) in vec4 aColor;
layout(location = 2) in vec2 aTexCoord;

uniform vec2 u_ScreenSize;
uniform mat4 u_Transform;

out vec4 v_Color;
out vec2 v_TexCoord;

void main() {
    // GS Y-flip: GS origin is top-left, OpenGL is bottom-left
    vec2 posGL = aPos / u_ScreenSize * 2.0 - 1.0;
    posGL.y = -posGL.y;
    gl_Position = u_Transform * vec4(posGL, 0.0, 1.0);
    v_Color = aColor;
    v_TexCoord = aTexCoord;
}";

    // Fragment shader: GS blending (simplified)
    private const string FragmentShaderSource = @"
#version 330 core
in vec4 v_Color;
in vec2 v_TexCoord;
out vec4 FragColor;

uniform sampler2D u_Tex;
uniform bool u_TextureEnabled;
uniform int u_BlendMode;

void main() {
    vec4 texColor = u_TextureEnabled ? texture(u_Tex, v_TexCoord) : vec4(1.0);
    vec4 srcColor = v_Color;
    
    if (u_BlendMode == 0) {
        // No blending
        FragColor = srcColor * texColor;
    } else if (u_BlendMode == 1) {
        // Alpha blend
        float alpha = srcColor.a / 255.0;
        FragColor = srcColor * texColor * alpha + texColor * (1.0 - alpha);
    } else {
        FragColor = srcColor * texColor;
    }
}";
}