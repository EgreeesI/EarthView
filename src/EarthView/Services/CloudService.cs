using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace EarthView.Services;

/// <summary>Mapa oblačnosti v odtieňoch šedej (1 bajt na pixel, riadok 0 = sever).</summary>
public sealed record CloudMap(byte[] Data, int Width, int Height, DateTime TimestampUtc, bool IsLive);

/// <summary>
/// Sťahuje aktuálnu globálnu mapu oblačnosti (EUMETSAT, spracované projektom live-cloud-maps,
/// aktualizácia každé 3 hodiny). Sťahuje najviac raz za 3 hodiny, ukladá do vyrovnávacej pamäte
/// a bez internetu použije poslednú stiahnutú alebo pribalenú mapu.
/// </summary>
public sealed class CloudService : IDisposable
{
    const string UrlPattern = "https://clouds.matteason.co.uk/images/{0}x{1}/clouds.jpg";
    static readonly TimeSpan MinInterval = TimeSpan.FromHours(3);
    static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(20);

    readonly HttpClient _http = new() { Timeout = TimeSpan.FromMinutes(2) };
    readonly string _cacheDir;
    readonly string _bundledPath;
    CancellationTokenSource? _cts;
    int _resolution;

    public event Action<CloudMap>? CloudsUpdated;
    public event Action<string>? Status;
    public DateTime? LastSuccessUtc { get; private set; }

    public CloudService(string bundledDataDir, int resolution)
    {
        _resolution = Normalize(resolution);
        _cacheDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EarthView", "clouds");
        _bundledPath = Path.Combine(bundledDataDir, "clouds_fallback.jpg");
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("EarthView/1.0 (Windows desktop globe)");
    }

    static int Normalize(int r) => r >= 8192 ? 8192 : r >= 4096 ? 4096 : 2048;
    string CachePath => Path.Combine(_cacheDir, $"clouds_{_resolution}.jpg");

    public void Start()
    {
        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _ = Task.Run(async () =>
        {
            // 1) okamžite niečo zobraz (cache alebo pribalená mapa)
            await LoadLocalAsync();
            // 2) pravidelne kontroluj nové dáta
            while (!token.IsCancellationRequested)
            {
                try { await RefreshIfDueAsync(token); } catch (OperationCanceledException) { break; }
                catch (Exception ex) { Status?.Invoke("Oblaky: offline (" + ex.Message + ")"); }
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

    public void ForceRefresh()
    {
        if (File.Exists(CachePath))
        {
            // povolíme nové stiahnutie len ak uplynul minimálny interval (šetrime server)
            var age = DateTime.UtcNow - File.GetLastWriteTimeUtc(CachePath);
            if (age < MinInterval) { Status?.Invoke($"Oblaky sú aktuálne (pred {age.TotalMinutes:0} min)"); return; }
        }
        Start();
    }

    async Task LoadLocalAsync()
    {
        string? path = File.Exists(CachePath) ? CachePath : (File.Exists(_bundledPath) ? _bundledPath : null);
        if (path == null) { Status?.Invoke("Oblaky: zatiaľ nestiahnuté"); return; }
        var map = await Task.Run(() => Decode(path, File.GetLastWriteTimeUtc(path), path == CachePath));
        if (map != null)
        {
            if (path == CachePath) LastSuccessUtc = map.TimestampUtc;
            CloudsUpdated?.Invoke(map);
        }
    }

    async Task RefreshIfDueAsync(CancellationToken token)
    {
        if (File.Exists(CachePath) && DateTime.UtcNow - File.GetLastWriteTimeUtc(CachePath) < MinInterval) return;

        Status?.Invoke("Oblaky: sťahujem aktuálnu mapu…");
        string url = string.Format(UrlPattern, _resolution, _resolution / 2);
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        if (File.Exists(CachePath)) req.Headers.IfModifiedSince = File.GetLastWriteTimeUtc(CachePath);
        using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, token);
        if (resp.StatusCode == System.Net.HttpStatusCode.NotModified)
        {
            File.SetLastWriteTimeUtc(CachePath, DateTime.UtcNow);
            Status?.Invoke("Oblaky: bez zmeny");
            return;
        }
        resp.EnsureSuccessStatusCode();
        Directory.CreateDirectory(_cacheDir);
        string tmp = CachePath + ".part";
        await using (var fs = File.Create(tmp))
            await resp.Content.CopyToAsync(fs, token);

        var stamp = resp.Content.Headers.LastModified?.UtcDateTime ?? DateTime.UtcNow;
        var map = Decode(tmp, stamp, true);
        if (map == null) { File.Delete(tmp); throw new InvalidDataException("poškodený obrázok"); }
        File.Move(tmp, CachePath, true);
        File.SetLastWriteTimeUtc(CachePath, DateTime.UtcNow);
        LastSuccessUtc = stamp;
        CloudsUpdated?.Invoke(map);
        Status?.Invoke($"Oblaky aktualizované {stamp.ToLocalTime():HH:mm}");
    }

    static CloudMap? Decode(string path, DateTime stamp, bool live)
    {
        try
        {
            using var fs = File.OpenRead(path);
            var dec = BitmapDecoder.Create(fs, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
            BitmapSource src = dec.Frames[0];
            if (src.Format != PixelFormats.Gray8) src = new FormatConvertedBitmap(src, PixelFormats.Gray8, null, 0);
            int w = src.PixelWidth, h = src.PixelHeight;
            var data = new byte[w * h];
            src.CopyPixels(data, w, 0);
            return new CloudMap(data, w, h, stamp, live);
        }
        catch { return null; }
    }

    public void Dispose() { _cts?.Cancel(); _http.Dispose(); }
}
