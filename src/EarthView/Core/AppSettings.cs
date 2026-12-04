using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text.Json;

namespace EarthView.Core;

public sealed class Favorite
{
    public string Name { get; set; } = "";
    public double Lat { get; set; }
    public double Lon { get; set; }
    public double Distance { get; set; } = ViewCamera.GeoDistance;
}

/// <summary>Nastavenia uložené v %APPDATA%\EarthView\settings.json</summary>
public sealed class AppSettings
{
    // pohľad
    public double ViewLat { get; set; } = 30.0;
    public double ViewLon { get; set; } = 0.0;
    public double ViewDistance { get; set; } = ViewCamera.GeoDistance;

    // vrstvy
    /// <summary>"sk", "en" alebo prázdne (= podľa jazyka Windows)</summary>
    public string Language { get; set; } = "";
    public bool Clouds { get; set; } = true;
    /// <summary>Viditeľnosť oblakov 0..1</summary>
    public double CloudOpacity { get; set; } = 1.0;
    /// <summary>Farba atmosféry (#RRGGBB) a jej viditeľnosť 0..1.5</summary>
    public string AtmoColor { get; set; } = "#2B6BFF";
    public double AtmoStrength { get; set; } = 1.0;
    public bool CityLights { get; set; } = true;
    public bool Atmosphere { get; set; } = true;
    public bool Grid { get; set; } = false;
    public bool Stars { get; set; } = true;
    public bool MilkyWay { get; set; } = true;
    public bool NightDark { get; set; } = true;
    public double NightDarkness { get; set; } = 0.7;
    public double MilkyWayOpacity { get; set; } = 0.7;
    public bool ShowHomeMarker { get; set; } = true;
    public double Exposure { get; set; } = 1.0;

    /// <summary>0 = plné rozlíšenie (21600 px), 1 = polovičné, 2 = štvrtinové</summary>
    public int TextureQuality { get; set; } = 0;
    /// <summary>0 = automaticky podľa dátumu, 1 = len leto, 2 = len zima</summary>
    public int SeasonMode { get; set; } = 0;
    /// <summary>Rozlíšenie mapy oblakov: 2048, 4096 alebo 8192</summary>
    public int CloudResolution { get; set; } = 8192;
    // pokročilé nastavenia – zdroje dát oblačnosti (pozri CloudOptions)
    public bool CloudsOnline { get; set; } = true;
    public string CloudSourceUrl { get; set; } = CloudOptions.DefaultSourceUrl;
    public double CloudRefreshHours { get; set; } = CloudOptions.DefaultRefreshHours;
    public bool UseGibs { get; set; } = true;
    public string GibsUrl { get; set; } = CloudOptions.DefaultGibsUrl;

    // moja poloha (zadaná ručne)
    public string HomeName { get; set; } = "Bratislava";
    public double HomeLat { get; set; } = 48.1486;
    public double HomeLon { get; set; } = 17.1077;

    // tapeta
    public int WallpaperMonitor { get; set; } = -1;         // -1 = všetky monitory, inak index
    public int WallpaperRefreshSeconds { get; set; } = 60;
    /// <summary>Pôvodné tapety (ID monitora -> cesta) na obnovenie pri ukončení.</summary>
    public Dictionary<string, string> OriginalWallpapers { get; set; } = new();
    public int? OriginalWallpaperPosition { get; set; }
    public double WallpaperGlobeScale { get; set; } = 0.85; // výška zemegule voči výške obrazovky
    public bool StartWithWindows { get; set; } = false;
    public bool StartAsWallpaper { get; set; } = true;
    public bool WasWallpaperActive { get; set; } = false;

    // okno
    public double WinLeft { get; set; } = double.NaN;
    public double WinTop { get; set; } = double.NaN;
    public double WinWidth { get; set; } = 1440;
    public double WinHeight { get; set; } = 900;
    public bool WinMaximized { get; set; } = false;

    public List<Favorite> Favorites { get; set; } = new();
    public bool FavoritesTrimmed { get; set; } = false;

    public static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EarthView");
    static string FilePath => Path.Combine(Dir, "settings.json");
    static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals
    };

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Json);
                if (s != null)
                {
                    Loc.Init(s.Language);
                    if (!s.FavoritesTrimmed)
                    {
                        // jednorazovo: zo starých 10 predvolieb ponechať len 3 (vlastné pohľady zostanú)
                        var removed = OldDefaultNames.Skip(3).ToHashSet();
                        s.Favorites.RemoveAll(f => removed.Contains(f.Name));
                        s.FavoritesTrimmed = true;
                        s.Save();
                    }
                    if (s.Favorites.Count == 0) s.Favorites = DefaultFavorites();
                    return s;
                }
            }
        }
        catch { /* poškodený súbor – použijeme predvolené */ }
        Loc.Init(null);
        return new AppSettings { Favorites = DefaultFavorites(), FavoritesTrimmed = true };
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json));
        }
        catch { }
    }

    public static List<Favorite> DefaultFavorites() => new()
    {
        new() { Name = Loc.T("favdef.europe"), Lat = 48, Lon = 15 },
        new() { Name = Loc.T("favdef.atlantic"), Lat = 20, Lon = -30 },
        new() { Name = Loc.T("favdef.namerica"), Lat = 40, Lon = -100 },
    };

    /// <summary>Pôvodné predvolené pohľady (verzia s 10 položkami) – na jednorazové skrátenie zoznamu.</summary>
    static readonly string[] OldDefaultNames =
    {
        "Európa", "Atlantik", "Severná Amerika", "Južná Amerika", "Afrika",
        "Východná Ázia", "Austrália", "Tichý oceán", "Severný pól", "Antarktída"
    };
}
