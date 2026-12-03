using System;
using System.Numerics;

namespace EarthView.Core;

/// <summary>
/// Kamera "satelit": pozerá sa vždy na stred Zeme z bodu nad (Lat, Lon) vo vzdialenosti Distance
/// (v polomeroch Zeme od stredu). Sever je hore. Rovnakú matematiku používa shader.
/// </summary>
public sealed class ViewCamera
{
    public const double EarthRadiusKm = 6371.0;
    public const double GeoDistance = 1.0 + 35786.0 / EarthRadiusKm; // geostacionárna dráha
    public const double MinDistance = 1.0 + 400.0 / EarthRadiusKm;   // ~ISS
    public const double MaxDistance = 1.0 + 120000.0 / EarthRadiusKm;
    public const double FovYDeg = 20.0;

    public double Lat { get; set; } = 48.0;
    public double Lon { get; set; } = 15.0;
    public double Distance { get; set; } = GeoDistance;

    public double AltitudeKm => (Distance - 1.0) * EarthRadiusKm;
    public float TanHalf => (float)Math.Tan(FovYDeg * Math.PI / 360.0);

    public void Basis(out Vector3 pos, out Vector3 fwd, out Vector3 right, out Vector3 up)
    {
        Vector3 c = SunMath.ToVec(Lat, Lon);
        double lo = Lon * Math.PI / 180.0;
        right = new Vector3((float)-Math.Sin(lo), (float)Math.Cos(lo), 0f);
        up = Vector3.Normalize(Vector3.Cross(c, right));
        fwd = -c;
        pos = c * (float)Distance;
    }

    /// <summary>Lúč pre pixel. px,py v pixeloch (0,0 = ľavý horný roh).</summary>
    public (Vector3 origin, Vector3 dir) Ray(double px, double py, double width, double height)
    {
        Basis(out var pos, out var fwd, out var right, out var up);
        double aspect = width / Math.Max(1, height);
        double x = (2 * px / width - 1) * aspect * TanHalf;
        double y = (1 - 2 * py / height) * TanHalf;
        return (pos, Vector3.Normalize(fwd + right * (float)x + up * (float)y));
    }

    /// <summary>Bod na povrchu pod pixelom alebo null.</summary>
    public (double lat, double lon)? Unproject(double px, double py, double width, double height)
    {
        var (o, d) = Ray(px, py, width, height);
        float b = Vector3.Dot(o, d);
        float c = Vector3.Dot(o, o) - 1f;
        float disc = b * b - c;
        if (disc < 0) return null;
        float t = -b - MathF.Sqrt(disc);
        if (t < 0) return null;
        return SunMath.FromVec(o + d * t);
    }

    /// <summary>Premietne bod na povrchu do pixelov; null ak je na odvrátenej strane.</summary>
    public (double x, double y)? Project(double lat, double lon, double width, double height)
    {
        Basis(out var pos, out var fwd, out var right, out var up);
        Vector3 p = SunMath.ToVec(lat, lon);
        // viditeľnosť: bod musí byť na privrátenej pologuli voči kamere
        if (Vector3.Dot(p, Vector3.Normalize(pos)) < 1.0 / Distance) return null;
        Vector3 v = p - pos;
        float z = Vector3.Dot(v, fwd);
        if (z <= 0) return null;
        double aspect = width / Math.Max(1, height);
        double x = Vector3.Dot(v, right) / z / (aspect * TanHalf);
        double y = Vector3.Dot(v, up) / z / TanHalf;
        return ((x + 1) * 0.5 * width, (1 - y) * 0.5 * height);
    }

    /// <summary>Uhlový polomer viditeľnej oblasti (horizont) v stupňoch.</summary>
    public double HorizonDeg => Math.Acos(1.0 / Distance) * 180.0 / Math.PI;

    /// <summary>Posun pohľadu pri ťahaní myšou o dx,dy pixelov.</summary>
    public void Drag(double dx, double dy, double heightPx)
    {
        double radPerPx = (Distance - 1.0) * 2.0 * TanHalf / Math.Max(1, heightPx);
        radPerPx = Math.Min(radPerPx, Math.PI / Math.Max(1, heightPx) * 1.2);
        double degPerPx = radPerPx * 180.0 / Math.PI;
        Lat = Math.Clamp(Lat + dy * degPerPx, -89.0, 89.0);
        double cosLat = Math.Max(0.15, Math.Cos(Lat * Math.PI / 180.0));
        Lon = SunMath.NormLon(Lon - dx * degPerPx / cosLat);
    }

    public void Zoom(double factor)
    {
        double alt = Distance - 1.0;
        alt *= factor;
        Distance = Math.Clamp(1.0 + alt, MinDistance, MaxDistance);
    }
}
