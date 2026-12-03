using System;
using System.Numerics;

namespace EarthView.Core;

/// <summary>
/// Astronomické výpočty polohy Slnka (algoritmus NOAA, presnosť ~0,01°).
/// Súradnicový systém ECEF: X = (0° š., 0° d.), Y = (0° š., 90° v. d.), Z = severný pól.
/// </summary>
public static class SunMath
{
    const double Deg = Math.PI / 180.0;

    public static double JulianDay(DateTime utc)
    {
        if (utc.Kind == DateTimeKind.Local) utc = utc.ToUniversalTime();
        return (utc - new DateTime(2000, 1, 1, 12, 0, 0, DateTimeKind.Utc)).TotalDays + 2451545.0;
    }

    /// <summary>Deklinácia Slnka (stupne) a časová rovnica (minúty).</summary>
    public static (double declDeg, double eqTimeMin) SolarParams(double jd)
    {
        double T = (jd - 2451545.0) / 36525.0;
        double L0 = Mod360(280.46646 + T * (36000.76983 + T * 0.0003032));
        double M = 357.52911 + T * (35999.05029 - 0.0001537 * T);
        double e = 0.016708634 - T * (0.000042037 + 0.0000001267 * T);
        double Mr = M * Deg;
        double C = Math.Sin(Mr) * (1.914602 - T * (0.004817 + 0.000014 * T))
                 + Math.Sin(2 * Mr) * (0.019993 - 0.000101 * T)
                 + Math.Sin(3 * Mr) * 0.000289;
        double trueLong = L0 + C;
        double omega = 125.04 - 1934.136 * T;
        double lambda = trueLong - 0.00569 - 0.00478 * Math.Sin(omega * Deg);
        double eps0 = 23.0 + (26.0 + (21.448 - T * (46.815 + T * (0.00059 - T * 0.001813))) / 60.0) / 60.0;
        double eps = eps0 + 0.00256 * Math.Cos(omega * Deg);
        double decl = Math.Asin(Math.Sin(eps * Deg) * Math.Sin(lambda * Deg)) / Deg;

        double y = Math.Tan(eps * Deg / 2); y *= y;
        double L0r = L0 * Deg;
        double eq = y * Math.Sin(2 * L0r) - 2 * e * Math.Sin(Mr) + 4 * e * y * Math.Sin(Mr) * Math.Cos(2 * L0r)
                  - 0.5 * y * y * Math.Sin(4 * L0r) - 1.25 * e * e * Math.Sin(2 * Mr);
        return (decl, 4.0 * eq / Deg);
    }

    /// <summary>Bod na Zemi, kde je Slnko práve v zenite.</summary>
    public static (double lat, double lon) Subsolar(DateTime utc)
    {
        if (utc.Kind == DateTimeKind.Local) utc = utc.ToUniversalTime();
        var (decl, eq) = SolarParams(JulianDay(utc));
        double minutes = utc.TimeOfDay.TotalMinutes;
        double lon = (720.0 - minutes - eq) / 4.0;
        return (decl, NormLon(lon));
    }

    /// <summary>Greenwichský stredný hviezdny čas v stupňoch (na otáčanie hviezd v pozadí).</summary>
    public static double GmstDeg(DateTime utc) => Mod360(280.46061837 + 360.98564736629 * (JulianDay(utc) - 2451545.0));

    /// <summary>Východ a západ Slnka (UTC) pre daný dátum a miesto. null = polárny deň/noc.</summary>
    public static (DateTime? rise, DateTime? set) SunriseSunset(DateTime dateLocal, double lat, double lon, TimeZoneInfo tz)
    {
        var day = new DateTime(dateLocal.Year, dateLocal.Month, dateLocal.Day, 12, 0, 0, DateTimeKind.Unspecified);
        DateTime noonUtc = TimeZoneInfo.ConvertTimeToUtc(day, tz);
        // Pre presný dátum v UTC počítame okolo poludnia miestneho času.
        DateTime? Event(bool rise)
        {
            DateTime guess = noonUtc;
            for (int i = 0; i < 3; i++)
            {
                var (decl, eq) = SolarParams(JulianDay(guess));
                double cosH = Math.Cos(90.833 * Deg) / (Math.Cos(lat * Deg) * Math.Cos(decl * Deg)) - Math.Tan(lat * Deg) * Math.Tan(decl * Deg);
                if (cosH > 1 || cosH < -1) return null;
                double H = Math.Acos(cosH) / Deg;
                double minutes = 720 - 4 * (lon + (rise ? H : -H)) - eq; // minúty od polnoci UTC
                var utcDate = noonUtc.Date;
                guess = DateTime.SpecifyKind(utcDate.AddMinutes(minutes), DateTimeKind.Utc);
                // korekcia, ak udalosť vyšla mimo dňa (časové pásma ďaleko od UTC)
                double diff = (guess - noonUtc).TotalHours;
                if (diff > 14) guess = guess.AddDays(-1); else if (diff < -14) guess = guess.AddDays(1);
            }
            return guess;
        }
        return (Event(true), Event(false));
    }

    public static Vector3 ToVec(double latDeg, double lonDeg)
    {
        double la = latDeg * Deg, lo = lonDeg * Deg;
        return new Vector3((float)(Math.Cos(la) * Math.Cos(lo)), (float)(Math.Cos(la) * Math.Sin(lo)), (float)Math.Sin(la));
    }

    public static (double lat, double lon) FromVec(Vector3 v)
    {
        v = Vector3.Normalize(v);
        return (Math.Asin(Math.Clamp(v.Z, -1f, 1f)) / Deg, Math.Atan2(v.Y, v.X) / Deg);
    }

    public static double Mod360(double x) { x %= 360.0; return x < 0 ? x + 360.0 : x; }
    public static double NormLon(double lon) { lon = Mod360(lon + 180.0) - 180.0; return lon; }
}
