using System;
using Microsoft.Win32;

namespace EarthView.Services;

/// <summary>Spúšťanie pri štarte Windows (HKCU\...\Run).</summary>
public static class AutoStart
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Name = "EarthView";

    public static void Set(bool enabled, bool asWallpaper)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, true) ?? Registry.CurrentUser.CreateSubKey(RunKey);
            if (enabled)
            {
                string exe = Environment.ProcessPath ?? System.Diagnostics.Process.GetCurrentProcess().MainModule!.FileName;
                key.SetValue(Name, $"\"{exe}\"" + (asWallpaper ? " --wallpaper" : " --minimized"));
            }
            else key.DeleteValue(Name, false);
        }
        catch { }
    }
}
