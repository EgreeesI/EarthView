using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace EarthView.Services;

/// <summary>
/// Oficiálne rozhranie Windows na tapetu (IDesktopWallpaper, Windows 8+).
/// Umožňuje nastaviť obrázok pre každý monitor zvlášť a funguje aj na Windows 11 24H2+.
/// </summary>
public static class DesktopWallpaper
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; public int Width => Right - Left; public int Height => Bottom - Top; }

    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDesktopWallpaper
    {
        void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string? monitorID, [MarshalAs(UnmanagedType.LPWStr)] string wallpaper);
        [return: MarshalAs(UnmanagedType.LPWStr)] string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string? monitorID);
        [return: MarshalAs(UnmanagedType.LPWStr)] string GetMonitorDevicePathAt(uint monitorIndex);
        [return: MarshalAs(UnmanagedType.U4)] uint GetMonitorDevicePathCount();
        [return: MarshalAs(UnmanagedType.Struct)] RECT GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitorID);
        void SetBackgroundColor([MarshalAs(UnmanagedType.U4)] uint color);
        [return: MarshalAs(UnmanagedType.U4)] uint GetBackgroundColor();
        void SetPosition([MarshalAs(UnmanagedType.I4)] int position);
        [return: MarshalAs(UnmanagedType.I4)] int GetPosition();
        void SetSlideshow(IntPtr items);
        IntPtr GetSlideshow();
        void SetSlideshowOptions(int options, uint slideshowTick);
        void GetSlideshowOptions(out int options, out uint slideshowTick);
        void AdvanceSlideshow([MarshalAs(UnmanagedType.LPWStr)] string? monitorID, int direction);
        int GetStatus();
        void Enable([MarshalAs(UnmanagedType.Bool)] bool enable);
    }

    [ComImport, Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")]
    class DesktopWallpaperClass { }

    public const int PositionFill = 4;

    static IDesktopWallpaper Create() => (IDesktopWallpaper)new DesktopWallpaperClass();

    public sealed class Monitor
    {
        public string Id = "";
        public RECT Rect;
        public int Index;
        public override string ToString() => $"Monitor {Index + 1}: {Rect.Width} × {Rect.Height}";
    }

    public static List<Monitor> GetMonitors()
    {
        var list = new List<Monitor>();
        try
        {
            var dw = Create();
            uint n = dw.GetMonitorDevicePathCount();
            for (uint i = 0; i < n; i++)
            {
                string id = dw.GetMonitorDevicePathAt(i);
                RECT r;
                try { r = dw.GetMonitorRECT(id); } catch { continue; } // odpojený monitor
                if (r.Width <= 0 || r.Height <= 0) continue;
                list.Add(new Monitor { Id = id, Rect = r });
            }
        }
        catch (Exception ex) { Log.Write("IDesktopWallpaper.GetMonitors: " + ex.Message); }
        list.Sort((a, b) => a.Rect.Left != b.Rect.Left ? a.Rect.Left.CompareTo(b.Rect.Left) : a.Rect.Top.CompareTo(b.Rect.Top));
        for (int i = 0; i < list.Count; i++) list[i].Index = i;
        return list;
    }

    public static string? Get(string monitorId)
    {
        try { return Create().GetWallpaper(monitorId); } catch { return null; }
    }

    public static bool Set(string monitorId, string path)
    {
        try { Create().SetWallpaper(monitorId, path); return true; }
        catch (Exception ex) { Log.Write("SetWallpaper: " + ex.Message); return false; }
    }

    public static int? GetPosition() { try { return Create().GetPosition(); } catch { return null; } }
    public static void SetPosition(int pos) { try { Create().SetPosition(pos); } catch (Exception ex) { Log.Write("SetPosition: " + ex.Message); } }
}
