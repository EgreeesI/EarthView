using System;
using System.Runtime.InteropServices;
using System.Text;

namespace EarthView.Services;

/// <summary>
/// Vloží okno za ikony plochy (ako "živú tapetu").
/// Klasický postup: správa 0x052C pre Progman vytvorí okno WorkerW za ikonami, do ktorého sa okno vloží.
/// Windows 11 24H2+: WorkerW je potomkom Progman – okno sa vloží do Progman pod SHELLDLL_DefView.
/// </summary>
public static class WallpaperHost
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string? cls, string? title);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string? cls, string? title);
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, uint flags, uint timeout, out IntPtr result);
    delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc proc, IntPtr lParam);
    [DllImport("user32.dll")] static extern IntPtr SetParent(IntPtr child, IntPtr parent);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int index, IntPtr value);
    [DllImport("user32.dll")] static extern bool MapWindowPoints(IntPtr from, IntPtr to, ref RECT pts, uint count);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hWnd, int cmd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SystemParametersInfo(uint action, uint param, StringBuilder? pv, uint winIni);
    [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc proc, IntPtr data);
    delegate bool MonitorEnumProc(IntPtr hMon, IntPtr hdc, ref RECT rc, IntPtr data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr hMon, ref MONITORINFOEX info);

    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; public int Width => Right - Left; public int Height => Bottom - Top; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct MONITORINFOEX
    {
        public int cbSize; public RECT rcMonitor; public RECT rcWork; public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice;
    }

    const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
    const long WS_CHILD = 0x40000000, WS_POPUP = 0x80000000, WS_CAPTION = 0x00C00000, WS_THICKFRAME = 0x00040000,
               WS_SYSMENU = 0x00080000, WS_MINIMIZEBOX = 0x00020000, WS_MAXIMIZEBOX = 0x00010000, WS_VISIBLE = 0x10000000,
               WS_CLIPSIBLINGS = 0x04000000, WS_CLIPCHILDREN = 0x02000000;
    const long WS_EX_APPWINDOW = 0x00040000, WS_EX_TOOLWINDOW = 0x00000080, WS_EX_NOACTIVATE = 0x08000000;
    const uint SWP_NOACTIVATE = 0x0010, SWP_SHOWWINDOW = 0x0040, SWP_FRAMECHANGED = 0x0020, SWP_NOZORDER = 0x0004;
    const uint SPI_GETDESKWALLPAPER = 0x0073, SPI_SETDESKWALLPAPER = 0x0014, SPIF_SENDCHANGE = 0x02;

    public sealed class MonitorInfo
    {
        public RECT Bounds; public bool Primary; public string Device = "";
        public override string ToString() => $"{(Primary ? "Hlavný monitor" : "Monitor")} {Bounds.Width}×{Bounds.Height} ({Device.TrimStart('\\', '.')})";
    }

    public static System.Collections.Generic.List<MonitorInfo> GetMonitors()
    {
        var list = new System.Collections.Generic.List<MonitorInfo>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr h, IntPtr dc, ref RECT rc, IntPtr d) =>
        {
            var mi = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>() };
            if (GetMonitorInfo(h, ref mi))
                list.Add(new MonitorInfo { Bounds = mi.rcMonitor, Primary = (mi.dwFlags & 1) != 0, Device = mi.szDevice });
            return true;
        }, IntPtr.Zero);
        list.Sort((a, b) => b.Primary.CompareTo(a.Primary));
        return list;
    }

    sealed class SavedState { public IntPtr Style, ExStyle; }
    static SavedState? _saved;
    public static bool IsActive => _saved != null;

    /// <summary>Nájde (alebo vytvorí) okno za ikonami. Vráti rodiča a okno, pod ktoré treba vložiť (24H2).</summary>
    static (IntPtr parent, IntPtr insertAfter) FindHost()
    {
        IntPtr progman = FindWindow("Progman", null);
        if (progman == IntPtr.Zero) return (IntPtr.Zero, IntPtr.Zero);
        // požiadať Explorer o vytvorenie WorkerW (rôzne verzie reagujú na rôzne parametre)
        SendMessageTimeout(progman, 0x052C, IntPtr.Zero, IntPtr.Zero, 0, 1000, out _);
        SendMessageTimeout(progman, 0x052C, new IntPtr(0xD), IntPtr.Zero, 0, 1000, out _);
        SendMessageTimeout(progman, 0x052C, new IntPtr(0xD), new IntPtr(1), 0, 1000, out _);

        // Windows 11 24H2+: WorkerW je dieťa Progman
        IntPtr childWorker = FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);
        IntPtr defViewInProgman = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
        if (childWorker != IntPtr.Zero && defViewInProgman != IntPtr.Zero)
            return (progman, defViewInProgman);

        // Klasický prípad: WorkerW za oknom, ktoré obsahuje SHELLDLL_DefView
        IntPtr worker = IntPtr.Zero;
        EnumWindows((top, _) =>
        {
            IntPtr shell = FindWindowEx(top, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (shell != IntPtr.Zero) worker = FindWindowEx(IntPtr.Zero, top, "WorkerW", null);
            return true;
        }, IntPtr.Zero);
        if (worker != IntPtr.Zero) return (worker, IntPtr.Zero);

        // núdzovo: priamo do Progman
        return (progman, defViewInProgman);
    }

    /// <summary>Vloží okno ako tapetu na zadaný monitor. Vráti false, ak sa to nepodarilo.</summary>
    public static bool Attach(IntPtr hwnd, RECT monitorScreenRect)
    {
        var (parent, insertAfter) = FindHost();
        if (parent == IntPtr.Zero) return false;

        _saved ??= new SavedState
        {
            Style = GetWindowLongPtr(hwnd, GWL_STYLE),
            ExStyle = GetWindowLongPtr(hwnd, GWL_EXSTYLE),
        };

        long style = (long)GetWindowLongPtr(hwnd, GWL_STYLE);
        style &= ~(WS_POPUP | WS_CAPTION | WS_THICKFRAME | WS_SYSMENU | WS_MINIMIZEBOX | WS_MAXIMIZEBOX);
        style |= WS_CHILD | WS_VISIBLE | WS_CLIPSIBLINGS | WS_CLIPCHILDREN;
        SetWindowLongPtr(hwnd, GWL_STYLE, new IntPtr(style));
        long ex = (long)GetWindowLongPtr(hwnd, GWL_EXSTYLE);
        ex &= ~WS_EX_APPWINDOW; ex |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
        SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(ex));

        SetParent(hwnd, parent);
        var r = monitorScreenRect;
        MapWindowPoints(IntPtr.Zero, parent, ref r, 2);
        uint flags = SWP_NOACTIVATE | SWP_SHOWWINDOW | SWP_FRAMECHANGED;
        if (insertAfter == IntPtr.Zero) flags |= SWP_NOZORDER;
        SetWindowPos(hwnd, insertAfter, r.Left, r.Top, r.Width, r.Height, flags);
        return true;
    }

    /// <summary>Vráti okno späť medzi normálne okná a obnoví pôvodnú tapetu.</summary>
    public static void Detach(IntPtr hwnd)
    {
        if (_saved == null) return;
        SetParent(hwnd, IntPtr.Zero);
        SetWindowLongPtr(hwnd, GWL_STYLE, _saved.Style);
        SetWindowLongPtr(hwnd, GWL_EXSTYLE, _saved.ExStyle);
        SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED | 0x0001 /*NOSIZE*/ | 0x0002 /*NOMOVE*/);
        _saved = null;
        RefreshDesktopWallpaper();
    }

    /// <summary>Prekreslí pôvodnú tapetu (inak by na ploche zostal posledný snímok zemegule).</summary>
    public static void RefreshDesktopWallpaper()
    {
        try
        {
            var sb = new StringBuilder(520);
            if (SystemParametersInfo(SPI_GETDESKWALLPAPER, (uint)sb.Capacity, sb, 0))
                SystemParametersInfo(SPI_SETDESKWALLPAPER, 0, sb, SPIF_SENDCHANGE);
        }
        catch { }
    }
}
