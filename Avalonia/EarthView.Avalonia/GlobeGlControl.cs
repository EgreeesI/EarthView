using System;
using Avalonia;
using Avalonia.OpenGL;
using Avalonia.OpenGL.Controls;
using EarthView.Rendering;
using EarthView.Services;
using OpenTK.Graphics.OpenGL4;

namespace EarthView;

/// <summary>
/// OpenGL plocha zemegule. Avalonia volá OnOpenGlRender vo vlákne používateľského rozhrania
/// s aktívnym kontextom – zdieľaný GlobeRenderer (rovnaký ako vo WPF verzii) vykreslí snímok
/// do framebuffera, ktorý pripravila Avalonia.
/// </summary>
public sealed class GlobeGlControl : OpenGlControlBase
{
    sealed class AvaloniaBindings : OpenTK.IBindingsContext
    {
        readonly GlInterface _gl;
        public AvaloniaBindings(GlInterface gl) => _gl = gl;
        public IntPtr GetProcAddress(string procName) => _gl.GetProcAddress(procName);
    }

    public GlobeRenderer Renderer { get; } = new();

    /// <summary>Volá sa po inicializácii kontextu (chyba = null, ak je všetko v poriadku).</summary>
    public event Action<string?>? GlReady;

    /// <summary>Volá sa pred každým snímkom s veľkosťou vo fyzických pixeloch.</summary>
    public event Action<int, int>? RenderFrame;

    public int PixelWidth { get; private set; }
    public int PixelHeight { get; private set; }

    protected override void OnOpenGlInit(GlInterface gl)
    {
        try
        {
            GL.LoadBindings(new AvaloniaBindings(gl));
            Log.Write($"Avalonia GL: {GlVersion.Type} {GlVersion.Major}.{GlVersion.Minor}");
            Renderer.Initialize();
            GlReady?.Invoke(Renderer.Initialized ? Renderer.InitError : (Renderer.InitError ?? "OpenGL"));
        }
        catch (Exception ex)
        {
            Log.Write("OnOpenGlInit: " + ex);
            GlReady?.Invoke(ex.Message);
        }
    }

    protected override void OnOpenGlDeinit(GlInterface gl)
    {
        try { Renderer.Dispose(); } catch { }
    }

    protected override void OnOpenGlRender(GlInterface gl, int fb)
    {
        double scale = Avalonia.Controls.TopLevel.GetTopLevel(this)?.RenderScaling ?? 1.0;
        PixelWidth = Math.Max(1, (int)Math.Round(Bounds.Width * scale));
        PixelHeight = Math.Max(1, (int)Math.Round(Bounds.Height * scale));
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, fb);
        RenderFrame?.Invoke(PixelWidth, PixelHeight);
    }

    /// <summary>Vyžiada prekreslenie (bezpečné z ľubovoľného vlákna).</summary>
    public void Request() => Avalonia.Threading.Dispatcher.UIThread.Post(RequestNextFrameRendering);
}
