using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using SkiaSharp;
using EarthView.Core;

namespace EarthView.Services;

// Prenosná kópia src/EarthView/Services/CloudService.cs – rovnaká logika, obrázky dekóduje SkiaSharp
// namiesto WPF (BitmapDecoder). Generuje sa skriptom; pri zmene logiky upravte WPF verziu a pregenerujte.

/// <summary>Mapa oblačnosti v odtieňoch šedej (1 bajt na pixel, riadok 0 = sever).</summary>
public sealed record CloudMap(byte[] Data, int Width, int Height, DateTime TimestampUtc, bool IsLive);

/// <summary>
/// Sťahuje aktuálnu globálnu mapu oblačnosti (EUMETSAT, spracované projektom live-cloud-maps,
/// aktualizácia každé 3 hodiny). Sťahuje najviac raz za 3 hodiny, ukladá do vyrovnávacej pamäte
/// a bez internetu použije poslednú stiahnutú alebo pribalenú mapu.
/// Oblasti mimo dosahu Meteosatu (Amerika, Pacifik, východná Ázia), ktoré zdroj vypĺňa len
/// rozťahovaním okrajov, sa doplnia infračervenými snímkami GOES-East, GOES-West a Himawari
/// z NASA GIBS.
/// </summary>
public sealed class CloudService : IDisposable
{
    CloudOptions _opt;
    bool _forceNext;
    /// <summary>Najkratší čas medzi dvoma stiahnutiami (pokročilé nastavenia, 1–24 h).</summary>
    TimeSpan MinInterval => TimeSpan.FromHours(CloudOptions.ClampHours(_opt.RefreshHours));
    static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(20);

    readonly HttpClient _http = new() { Timeout = TimeSpan.FromMinutes(2) };
    readonly string _cacheDir;
    readonly string _bundledPath;
    CancellationTokenSource? _cts;
    int _resolution;

    public event Action<CloudMap>? CloudsUpdated;
    public event Action<string>? Status;
    public DateTime? LastSuccessUtc { get; private set; }

    public CloudService(string bundledDataDir, int resolution, CloudOptions? options = null)
    {
        _opt = options ?? new CloudOptions();
        _resolution = Normalize(resolution);
        _cacheDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EarthView", "clouds");
        _bundledPath = Path.Combine(bundledDataDir, "clouds_fallback.jpg");
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("EarthView/2.0 (cross-platform desktop globe)");
    }

    /// <summary>Priečinok s vyrovnávacou pamäťou stiahnutých máp.</summary>
    public string CacheDir => _cacheDir;
    public CloudOptions Options => _opt;

    static int Normalize(int r) => r >= 8192 ? 8192 : r >= 4096 ? 4096 : 2048;
    string CachePath => Path.Combine(_cacheDir, $"clouds_{_resolution}.jpg");
    string MixPath => Path.Combine(_cacheDir, $"clouds_{_resolution}_mix.png");

    public void Start()
    {
        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _ = Task.Run(async () =>
        {
            // 1) okamžite niečo zobraz (cache alebo pribalená mapa)
            await LoadLocalAsync();
            if (!_opt.Online) { Status?.Invoke(Loc.T("clouds.offlineMode")); return; }
            // 2) pravidelne kontroluj nové dáta
            while (!token.IsCancellationRequested)
            {
                try { await RefreshIfDueAsync(token); } catch (OperationCanceledException) { break; }
                catch (Exception ex) { Status?.Invoke(Loc.T("clouds.offline", ex.Message)); }
                try { await Task.Delay(CheckInterval, token); } catch { break; }
            }
        }, token);
    }

    public void SetResolution(int resolution)
    {
        int r = Normalize(resolution);
        if (r == _resolution) return;
        _resolution = r;
        Start();
    }

    /// <summary>
    /// Použije nové pokročilé nastavenia. Pri zmene zdroja alebo rozlíšenia sa stiahne nová mapa,
    /// pri zmene doplnenia z NASA GIBS sa mapa znova poskladá.
    /// </summary>
    public void Configure(CloudOptions options, int resolution)
    {
        var old = _opt;
        int r = Normalize(resolution);
        bool sourceChanged = !old.SameSource(options) || r != _resolution;
        bool gibsChanged = old.UseGibs != options.UseGibs || old.GibsUrl != options.GibsUrl;
        bool onlineChanged = old.Online != options.Online;
        bool intervalChanged = Math.Abs(old.RefreshHours - options.RefreshHours) > 0.01;
        _opt = options;
        _resolution = r;
        if (!sourceChanged && !gibsChanged && !onlineChanged && !intervalChanged) return;
        try
        {
            if (sourceChanged && File.Exists(CachePath)) File.Delete(CachePath);   // mapa z iného zdroja
            if ((sourceChanged || gibsChanged) && File.Exists(MixPath)) File.Delete(MixPath);
        }
        catch (Exception ex) { Log.Write("Clouds cache: " + ex.Message); }
        Start();
    }

    /// <summary>Stiahne mapu hneď, bez ohľadu na interval (tlačidlo v pokročilých nastaveniach).</summary>
    public void DownloadNow()
    {
        if (!_opt.Online) { Status?.Invoke(Loc.T("clouds.offlineMode")); return; }
        _forceNext = true;
        Start();
    }

    public void ForceRefresh()
    {
        if (File.Exists(CachePath))
        {
            // povolíme nové stiahnutie len ak uplynul minimálny interval (šetrime server)
            var age = DateTime.UtcNow - File.GetLastWriteTimeUtc(CachePath);
            if (age < MinInterval) { Status?.Invoke(Loc.T("clouds.current", age.TotalMinutes.ToString("0"))); return; }
        }
        Start();
    }

    async Task LoadLocalAsync()
    {
        string? path = _opt.UseGibs && File.Exists(MixPath) && File.Exists(CachePath) &&
                       File.GetLastWriteTimeUtc(MixPath) >= File.GetLastWriteTimeUtc(CachePath).AddMinutes(-1)
            ? MixPath
            : File.Exists(CachePath) ? CachePath : (File.Exists(_bundledPath) ? _bundledPath : null);
        if (path == null) { Status?.Invoke(Loc.T("clouds.notYet")); return; }
        bool cached = path != _bundledPath;
        var map = await Task.Run(() => Decode(path, File.GetLastWriteTimeUtc(path), cached));
        if (map != null)
        {
            if (cached) LastSuccessUtc = map.TimestampUtc;
            CloudsUpdated?.Invoke(map);
        }
    }

    async Task RefreshIfDueAsync(CancellationToken token)
    {
        bool force = _forceNext;
        _forceNext = false;
        if (!force && File.Exists(CachePath) && DateTime.UtcNow - File.GetLastWriteTimeUtc(CachePath) < MinInterval)
        {
            // základná mapa je aktuálna; ak ešte nemá doplnené oblasti mimo Meteosatu, doplň ich
            if (_opt.UseGibs && (!File.Exists(MixPath) || File.GetLastWriteTimeUtc(MixPath) < File.GetLastWriteTimeUtc(CachePath).AddMinutes(-1)))
            {
                var cachedMap = Decode(CachePath, File.GetLastWriteTimeUtc(CachePath), true);
                if (cachedMap != null) await PublishWithGeoAsync(cachedMap, token);
            }
            return;
        }

        Status?.Invoke(Loc.T("clouds.downloading"));
        string url = _opt.FormatSource(_resolution, _resolution / 2);
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        if (!force && File.Exists(CachePath)) req.Headers.IfModifiedSince = File.GetLastWriteTimeUtc(CachePath);
        using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, token);
        if (resp.StatusCode == System.Net.HttpStatusCode.NotModified)
        {
            File.SetLastWriteTimeUtc(CachePath, DateTime.UtcNow);
            // základ bez zmeny – obnov aspoň doplnenie z geostacionárnych družíc
            var cachedMap = Decode(CachePath, File.GetLastWriteTimeUtc(CachePath), true);
            if (cachedMap != null) await PublishWithGeoAsync(cachedMap, token);
            return;
        }
        resp.EnsureSuccessStatusCode();
        Directory.CreateDirectory(_cacheDir);
        string tmp = CachePath + ".part";
        await using (var fs = File.Create(tmp))
            await resp.Content.CopyToAsync(fs, token);

        var stamp = resp.Content.Headers.LastModified?.UtcDateTime ?? DateTime.UtcNow;
        var map = Decode(tmp, stamp, true);
        if (map == null) { File.Delete(tmp); throw new InvalidDataException("corrupt image"); }
        File.Move(tmp, CachePath, true);
        File.SetLastWriteTimeUtc(CachePath, DateTime.UtcNow);
        LastSuccessUtc = stamp;
        CloudsUpdated?.Invoke(map);          // hneď zobraz základ, doplnenie príde o chvíľu
        await PublishWithGeoAsync(map, token);
    }

    // ---------------------------------------------------------------------------------
    // Doplnenie z NASA GIBS (GOES-East, GOES-West, Himawari – infračervený kanál 10,3 µm)
    // ---------------------------------------------------------------------------------
    // adresa NASA GIBS je v pokročilých nastaveniach (CloudOptions.GibsUrl)

    static readonly (string Layer, double SubLon)[] GeoSats =
    {
        ("GOES-East_ABI_Band13_Clean_Infrared", -75.2),
        ("GOES-West_ABI_Band13_Clean_Infrared", -137.2),
        ("Himawari_AHI_Band13_Clean_Infrared", 140.7),
    };
    // Meteosat 0° a Meteosat IODC 45,5° V – pokrytie základnej mapy
    static readonly double[] MeteosatLons = { 0.0, 45.5 };

    sealed record GeoImage(double SubLon, byte[] Value, bool[] Valid, int W, int H);

    async Task PublishWithGeoAsync(CloudMap baseMap, CancellationToken token)
    {
        if (!_opt.UseGibs) return;
        try
        {
            int gw = Math.Min(baseMap.Width, 4096), gh = gw / 2;
            var geo = new System.Collections.Generic.List<GeoImage>();
            foreach (var (layer, lon) in GeoSats)
            {
                var img = await FetchGeoAsync(layer, lon, gw, gh, token);
                if (img != null) geo.Add(img);
            }
            if (geo.Count == 0) return;
            var mixed = await Task.Run(() => Compose(baseMap, geo), token);
            Directory.CreateDirectory(_cacheDir);
            SaveGray(MixPath, mixed);
            CloudsUpdated?.Invoke(mixed);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { Log.Write("GIBS: " + ex.Message); }
    }

    async Task<GeoImage?> FetchGeoAsync(string layer, double subLon, int w, int h, CancellationToken token)
    {
        // najnovší snímok býva ešte neúplný – skúšaj staršie, kým nie je disk pokrytý
        foreach (int minutesBack in new[] { 40, 70, 100, 130, 190 })
        {
            var t = DateTime.UtcNow.AddMinutes(-minutesBack);
            t = new DateTime(t.Year, t.Month, t.Day, t.Hour, t.Minute / 10 * 10, 0, DateTimeKind.Utc);
            string url = _opt.FormatGibs(layer, w, h, t);
            try
            {
                var bytes = await _http.GetByteArrayAsync(url, token);
                var img = DecodeGeo(bytes, subLon, w, h);
                if (img != null) return img;
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { Log.Write($"GIBS {layer} {t:HH:mm}: {ex.Message}"); }
        }
        return null;
    }

    // Prevod farebnej palety GIBS (šedá = teplé, farebné = studené vrcholy oblakov) na stupnicu
    // oblačnosti základnej mapy. Body krivky sú kalibrované porovnaním s Meteosatom v prekryve.
    static readonly (double Gray, double Value)[] GrayCurve =
    {
        (0, 0), (88, 20), (97, 62), (108, 97), (119, 139), (130, 175), (146, 202), (161, 220), (177, 233), (190, 238), (255, 245)
    };

    static byte GrayToCloud(double g)
    {
        for (int i = 1; i < GrayCurve.Length; i++)
            if (g <= GrayCurve[i].Gray)
            {
                var (g0, v0) = GrayCurve[i - 1]; var (g1, v1) = GrayCurve[i];
                return (byte)Math.Round(v0 + (v1 - v0) * (g - g0) / (g1 - g0));
            }
        return 245;
    }

    static GeoImage? DecodeGeo(byte[] png, double subLon, int w, int h)
    {
        using var decoded = SKBitmap.Decode(png);
        if (decoded == null || decoded.Width != w || decoded.Height != h) return null;
        using var bmp = decoded.Copy(SKColorType.Bgra8888);
        var px = bmp.Bytes;
        var val = new byte[w * h];
        var ok = new bool[w * h];
        int inside = 0, covered = 0;
        double cosLimit = Math.Cos(60 * Math.PI / 180);
        for (int y = 0; y < h; y++)
        {
            double lat = (90 - (y + 0.5) * 180.0 / h) * Math.PI / 180;
            double cl = Math.Cos(lat);
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x, p = i * 4;
                byte b = px[p], g = px[p + 1], r = px[p + 2], a = px[p + 3];
                bool valid = a > 0;
                if ((x & 7) == 0 && (y & 7) == 0)
                {
                    double lon = ((x + 0.5) * 360.0 / w - 180 - subLon) * Math.PI / 180;
                    if (cl * Math.Cos(lon) > cosLimit) { inside++; if (valid) covered++; }
                }
                if (!valid) continue;
                int mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b));
                val[i] = mx - mn >= 24 ? (byte)245 : GrayToCloud((r + g + b) / 3.0);
                ok[i] = true;
            }
        }
        // neúplný snímok (chýbajúce dlaždice) radšej nepoužiť
        if (inside == 0 || covered < inside * 0.95) return null;
        return new GeoImage(subLon, val, ok, w, h);
    }

    static double Weight(double cosAngle)
    {
        double a = Math.Cos(76 * Math.PI / 180), b = Math.Cos(50 * Math.PI / 180);
        double t = Math.Clamp((cosAngle - a) / (b - a), 0, 1);
        return t * t;
    }

    static CloudMap Compose(CloudMap baseMap, System.Collections.Generic.List<GeoImage> geo)
    {
        int w = baseMap.Width, h = baseMap.Height;
        var outData = new byte[w * h];
        System.Threading.Tasks.Parallel.For(0, h, y =>
        {
            double lat = (90 - (y + 0.5) * 180.0 / h) * Math.PI / 180;
            double cl = Math.Cos(lat);
            for (int x = 0; x < w; x++)
            {
                double lonDeg = (x + 0.5) * 360.0 / w - 180;
                double m = baseMap.Data[y * w + x];
                double wm = 0;
                foreach (double sl in MeteosatLons)
                    wm = Math.Max(wm, Weight(cl * Math.Cos((lonDeg - sl) * Math.PI / 180)));
                double num = wm * m, den = wm;
                foreach (var g in geo)
                {
                    int gx = Math.Min(g.W - 1, x * g.W / w), gy = Math.Min(g.H - 1, y * g.H / h);
                    int gi = gy * g.W + gx;
                    if (!g.Valid[gi]) continue;
                    double wg = Weight(cl * Math.Cos((lonDeg - g.SubLon) * Math.PI / 180));
                    num += wg * g.Value[gi]; den += wg;
                }
                double v = den > 1e-4 ? num / den : m;
                double t = Math.Min(den, 1.0);          // mimo dosahu všetkých družíc (póly) ostáva základ
                outData[y * w + x] = (byte)Math.Round(v * t + m * (1 - t));
            }
        });
        return new CloudMap(outData, w, h, baseMap.TimestampUtc, true);
    }

    static void SaveGray(string path, CloudMap map)
    {
        var info = new SKImageInfo(map.Width, map.Height, SKColorType.Gray8, SKAlphaType.Opaque);
        using var bmp = new SKBitmap(info);
        System.Runtime.InteropServices.Marshal.Copy(map.Data, 0, bmp.GetPixels(), map.Data.Length);
        using var img = SKImage.FromBitmap(bmp);
        using var enc = img.Encode(SKEncodedImageFormat.Png, 100);
        string tmp = path + ".part";
        using (var fs = File.Create(tmp)) enc.SaveTo(fs);
        File.Move(tmp, path, true);
    }

    static CloudMap? Decode(string path, DateTime stamp, bool live)
    {
        try
        {
            using var bmp = SKBitmap.Decode(path);
            if (bmp == null) return null;
            int w = bmp.Width, h = bmp.Height;
            var data = new byte[w * h];
            if (bmp.ColorType == SKColorType.Gray8)
            {
                System.Runtime.InteropServices.Marshal.Copy(bmp.GetPixels(), data, 0, data.Length);
            }
            else
            {
                using var rgba = bmp.Copy(SKColorType.Rgba8888);
                var px = rgba.Bytes;
                for (int i = 0; i < w * h; i++)
                    data[i] = (byte)((px[i * 4] * 299 + px[i * 4 + 1] * 587 + px[i * 4 + 2] * 114) / 1000);
            }
            return new CloudMap(data, w, h, stamp, live);
        }
        catch { return null; }
    }

    public void Dispose() { _cts?.Cancel(); _http.Dispose(); }
}
