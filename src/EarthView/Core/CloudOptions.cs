using System;
using System.Globalization;

namespace EarthView.Core;

/// <summary>
/// Pokročilé nastavenia dátových zdrojov oblačnosti (spoločné pre WPF aj Avalonia verziu).
/// Adresy sú šablóny: {w} {h} = šírka a výška obrázka, {layer} = vrstva NASA GIBS,
/// {time} = čas snímky (UTC, ISO 8601).
/// </summary>
public sealed class CloudOptions
{
    public const string DefaultSourceUrl = "https://clouds.matteason.co.uk/images/{w}x{h}/clouds.jpg";
    public const string DefaultGibsUrl =
        "https://gibs.earthdata.nasa.gov/wms/epsg4326/best/wms.cgi?SERVICE=WMS&REQUEST=GetMap&VERSION=1.3.0" +
        "&LAYERS={layer}&CRS=EPSG:4326&BBOX=-90,-180,90,180&WIDTH={w}&HEIGHT={h}&FORMAT=image/png&STYLES=&TIME={time}";
    public const double DefaultRefreshHours = 3;
    public const int DefaultResolution = 8192;

    public bool Online { get; init; } = true;
    public string SourceUrl { get; init; } = DefaultSourceUrl;
    public double RefreshHours { get; init; } = DefaultRefreshHours;
    public bool UseGibs { get; init; } = true;
    public string GibsUrl { get; init; } = DefaultGibsUrl;

    public static CloudOptions From(AppSettings s) => new()
    {
        Online = s.CloudsOnline,
        SourceUrl = string.IsNullOrWhiteSpace(s.CloudSourceUrl) ? DefaultSourceUrl : s.CloudSourceUrl.Trim(),
        RefreshHours = ClampHours(s.CloudRefreshHours),
        UseGibs = s.UseGibs,
        GibsUrl = string.IsNullOrWhiteSpace(s.GibsUrl) ? DefaultGibsUrl : s.GibsUrl.Trim(),
    };

    public static double ClampHours(double h) => double.IsFinite(h) ? Math.Clamp(h, 1, 24) : DefaultRefreshHours;

    /// <summary>Platná absolútna adresa http(s).</summary>
    public static bool IsValidUrl(string? url) =>
        Uri.TryCreate((url ?? "").Replace("{w}", "1").Replace("{h}", "1").Replace("{layer}", "x").Replace("{time}", "t"),
                      UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttps || u.Scheme == Uri.UriSchemeHttp);

    public string FormatSource(int w, int h) => Fill(SourceUrl, w, h, "", "");

    public string FormatGibs(string layer, int w, int h, DateTime timeUtc) =>
        Fill(GibsUrl, w, h, layer, timeUtc.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));

    static string Fill(string template, int w, int h, string layer, string time) =>
        template.Replace("{w}", w.ToString(CultureInfo.InvariantCulture))
                .Replace("{h}", h.ToString(CultureInfo.InvariantCulture))
                .Replace("{layer}", Uri.EscapeDataString(layer))
                .Replace("{time}", time);

    public bool SameSource(CloudOptions o) => SourceUrl == o.SourceUrl;
}
