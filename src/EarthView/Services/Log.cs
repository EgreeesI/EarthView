using System;
using System.IO;

namespace EarthView.Services;

/// <summary>Jednoduchý diagnostický záznam do earthview.log vedľa EXE (alebo do %LOCALAPPDATA%).</summary>
public static class Log
{
    static readonly object Lock = new();
    static string? _path;

    static string PathName
    {
        get
        {
            if (_path != null) return _path;
            string p = System.IO.Path.Combine(AppContext.BaseDirectory, "earthview.log");
            try { File.WriteAllText(p, ""); _path = p; }
            catch
            {
                string dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EarthView");
                Directory.CreateDirectory(dir);
                _path = System.IO.Path.Combine(dir, "earthview.log");
                File.WriteAllText(_path, "");
            }
            return _path;
        }
    }

    /// <summary>Cesta k súboru so záznamom (pre pokročilé nastavenia).</summary>
    public static string FilePath => PathName;

    public static void Write(string msg)
    {
        try { lock (Lock) File.AppendAllText(PathName, $"{DateTime.Now:HH:mm:ss.fff} {msg}{Environment.NewLine}"); }
        catch { }
    }
}
