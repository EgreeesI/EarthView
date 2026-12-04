using System;
using Avalonia;
using Avalonia.OpenGL;
using EarthView.Services;

namespace EarthView;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // EARTHVIEW_DEBUG=1 -> diagnostické hlásenia Avalonie na konzolu
        if (Environment.GetEnvironmentVariable("EARTHVIEW_DEBUG") == "1")
            System.Diagnostics.Trace.Listeners.Add(new System.Diagnostics.ConsoleTraceListener());
        // Na Linuxe/macOS vráti .NET prázdnu cestu, ak ~/.config alebo ~/.local/share ešte neexistuje
        // – nastavenia a cache by sa potom ukladali do aktuálneho priečinka. Preto ich vytvoríme vopred.
        foreach (var f in new[] { Environment.SpecialFolder.ApplicationData, Environment.SpecialFolder.LocalApplicationData })
        {
            try { Environment.GetFolderPath(f, Environment.SpecialFolderOption.Create); } catch { }
        }
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Write("Unhandled: " + e.ExceptionObject);
        try
        {
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
        catch (Exception ex)
        {
            Log.Write("Fatal: " + ex);
            throw;
        }
    }

    // Shader zemegule potrebuje desktopové OpenGL 3.3 (GLSL 330).
    // Windows: WGL (nie ANGLE/OpenGL ES), Linux: GLX, macOS: OpenGL cez Avalonia.Native.
    static readonly System.Collections.Generic.List<GlVersion> DesktopGl = new()
    {
        new GlVersion(GlProfileType.OpenGL, 4, 5), new GlVersion(GlProfileType.OpenGL, 4, 0), new GlVersion(GlProfileType.OpenGL, 3, 3)
    };

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .With(new Win32PlatformOptions
            {
                RenderingMode = new[] { Win32RenderingMode.Wgl, Win32RenderingMode.AngleEgl, Win32RenderingMode.Software },
                WglProfiles = DesktopGl
            })
            .With(new X11PlatformOptions
            {
                RenderingMode = new[] { X11RenderingMode.Glx, X11RenderingMode.Egl, X11RenderingMode.Software },
                GlProfiles = DesktopGl,
                // softvérové OpenGL (llvmpipe) – potrebné v Dockeri a virtuálnych strojoch bez GPU
                GlxRendererBlacklist = new System.Collections.Generic.List<string>()
            })
            .With(new AvaloniaNativePlatformOptions
            {
                RenderingMode = new[] { AvaloniaNativeRenderingMode.OpenGl, AvaloniaNativeRenderingMode.Software }
            })
            .WithInterFont()
            .LogToTrace(Environment.GetEnvironmentVariable("EARTHVIEW_DEBUG") == "1" ? Avalonia.Logging.LogEventLevel.Debug : Avalonia.Logging.LogEventLevel.Warning);
}
