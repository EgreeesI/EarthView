using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace EarthView.Core;

public sealed record Place(string Name, string Country, double Lat, double Lon)
{
    /// <summary>Názov v aktuálnom jazyku rozhrania.</summary>
    public string DisplayName => Places.Localize(Name, Places.NameEn);
    public string DisplayCountry => Places.Localize(Country, Places.CountryEn);
    public override string ToString() => string.IsNullOrEmpty(Country) ? DisplayName : $"{DisplayName}, {DisplayCountry}";
}

/// <summary>Offline zoznam miest na vyhľadávanie + parsovanie súradníc.</summary>
public static class Places
{
    public static readonly IReadOnlyList<Place> All = new List<Place>
    {
        new("Bratislava","Slovensko",48.1486,17.1077), new("Košice","Slovensko",48.7164,21.2611), new("Prešov","Slovensko",48.9984,21.2339),
        new("Žilina","Slovensko",49.2231,18.7394), new("Banská Bystrica","Slovensko",48.7363,19.1462), new("Nitra","Slovensko",48.3069,18.0865),
        new("Trnava","Slovensko",48.3774,17.5872), new("Trenčín","Slovensko",48.8945,18.0444), new("Martin","Slovensko",49.0665,18.9234),
        new("Poprad","Slovensko",49.0614,20.2980), new("Vysoké Tatry","Slovensko",49.1795,20.0880),
        new("Praha","Česko",50.0755,14.4378), new("Brno","Česko",49.1951,16.6068), new("Ostrava","Česko",49.8209,18.2625),
        new("Viedeň","Rakúsko",48.2082,16.3738), new("Budapešť","Maďarsko",47.4979,19.0402), new("Varšava","Poľsko",52.2297,21.0122),
        new("Krakov","Poľsko",50.0647,19.9450), new("Berlín","Nemecko",52.5200,13.4050), new("Mníchov","Nemecko",48.1351,11.5820),
        new("Hamburg","Nemecko",53.5511,9.9937), new("Frankfurt","Nemecko",50.1109,8.6821), new("Zürich","Švajčiarsko",47.3769,8.5417),
        new("Ženeva","Švajčiarsko",46.2044,6.1432), new("Paríž","Francúzsko",48.8566,2.3522), new("Marseille","Francúzsko",43.2965,5.3698),
        new("Londýn","Spojené kráľovstvo",51.5074,-0.1278), new("Edinburgh","Spojené kráľovstvo",55.9533,-3.1883), new("Dublin","Írsko",53.3498,-6.2603),
        new("Amsterdam","Holandsko",52.3676,4.9041), new("Brusel","Belgicko",50.8503,4.3517), new("Kodaň","Dánsko",55.6761,12.5683),
        new("Oslo","Nórsko",59.9139,10.7522), new("Štokholm","Švédsko",59.3293,18.0686), new("Helsinki","Fínsko",60.1699,24.9384),
        new("Reykjavík","Island",64.1466,-21.9426), new("Madrid","Španielsko",40.4168,-3.7038), new("Barcelona","Španielsko",41.3874,2.1686),
        new("Lisabon","Portugalsko",38.7223,-9.1393), new("Rím","Taliansko",41.9028,12.4964), new("Miláno","Taliansko",45.4642,9.1900),
        new("Benátky","Taliansko",45.4408,12.3155), new("Neapol","Taliansko",40.8518,14.2681), new("Atény","Grécko",37.9838,23.7275),
        new("Záhreb","Chorvátsko",45.8150,15.9819), new("Split","Chorvátsko",43.5081,16.4402), new("Ľubľana","Slovinsko",46.0569,14.5058),
        new("Belehrad","Srbsko",44.7866,20.4489), new("Bukurešť","Rumunsko",44.4268,26.1025), new("Sofia","Bulharsko",42.6977,23.3219),
        new("Kyjev","Ukrajina",50.4501,30.5234), new("Ľvov","Ukrajina",49.8397,24.0297), new("Užhorod","Ukrajina",48.6208,22.2879),
        new("Moskva","Rusko",55.7558,37.6173), new("Petrohrad","Rusko",59.9343,30.3351), new("Istanbul","Turecko",41.0082,28.9784),
        new("Ankara","Turecko",39.9334,32.8597), new("Káhira","Egypt",30.0444,31.2357), new("Tel Aviv","Izrael",32.0853,34.7818),
        new("Dubaj","SAE",25.2048,55.2708), new("Rijád","Saudská Arábia",24.7136,46.6753), new("Teherán","Irán",35.6892,51.3890),
        new("Bombaj","India",19.0760,72.8777), new("Dillí","India",28.6139,77.2090), new("Bengalúru","India",12.9716,77.5946),
        new("Káthmandu","Nepál",27.7172,85.3240), new("Mount Everest","Nepál/Čína",27.9881,86.9250), new("Bangkok","Thajsko",13.7563,100.5018),
        new("Singapur","Singapur",1.3521,103.8198), new("Jakarta","Indonézia",-6.2088,106.8456), new("Bali","Indonézia",-8.3405,115.0920),
        new("Hongkong","Čína",22.3193,114.1694), new("Šanghaj","Čína",31.2304,121.4737), new("Peking","Čína",39.9042,116.4074),
        new("Soul","Južná Kórea",37.5665,126.9780), new("Tokio","Japonsko",35.6762,139.6503), new("Osaka","Japonsko",34.6937,135.5023),
        new("Manila","Filipíny",14.5995,120.9842), new("Sydney","Austrália",-33.8688,151.2093), new("Melbourne","Austrália",-37.8136,144.9631),
        new("Perth","Austrália",-31.9505,115.8605), new("Auckland","Nový Zéland",-36.8485,174.7633), new("Honolulu","USA",21.3069,-157.8583),
        new("Anchorage","USA",61.2181,-149.9003), new("Los Angeles","USA",34.0522,-118.2437), new("San Francisco","USA",37.7749,-122.4194),
        new("Seattle","USA",47.6062,-122.3321), new("Las Vegas","USA",36.1699,-115.1398), new("Denver","USA",39.7392,-104.9903),
        new("Chicago","USA",41.8781,-87.6298), new("New York","USA",40.7128,-74.0060), new("Washington","USA",38.9072,-77.0369),
        new("Miami","USA",25.7617,-80.1918), new("Houston","USA",29.7604,-95.3698), new("Toronto","Kanada",43.6532,-79.3832),
        new("Vancouver","Kanada",49.2827,-123.1207), new("Montreal","Kanada",45.5017,-73.5673), new("Mexiko","Mexiko",19.4326,-99.1332),
        new("Havana","Kuba",23.1136,-82.3666), new("Bogota","Kolumbia",4.7110,-74.0721), new("Lima","Peru",-12.0464,-77.0428),
        new("Rio de Janeiro","Brazília",-22.9068,-43.1729), new("São Paulo","Brazília",-23.5505,-46.6333), new("Buenos Aires","Argentína",-34.6037,-58.3816),
        new("Santiago","Čile",-33.4489,-70.6693), new("Ushuaia","Argentína",-54.8019,-68.3030), new("Lagos","Nigéria",6.5244,3.3792),
        new("Nairobi","Keňa",-1.2921,36.8219), new("Kilimandžáro","Tanzánia",-3.0674,37.3556), new("Kapské Mesto","JAR",-33.9249,18.4241),
        new("Johannesburg","JAR",-26.2041,28.0473), new("Marrákeš","Maroko",31.6295,-7.9811), new("Casablanca","Maroko",33.5731,-7.5898),
        new("Madagaskar","Madagaskar",-18.7669,46.8691), new("Grónsko","Grónsko",72.0,-40.0), new("Svalbard","Nórsko",78.2232,15.6267),
        new("Južný pól","Antarktída",-90,0), new("Severný pól","Arktída",90,0),
    };

    /// <summary>Anglické názvy (len tie, ktoré sa líšia od slovenských).</summary>
    public static readonly Dictionary<string, string> NameEn = new()
    {
        ["Vysoké Tatry"] = "High Tatras", ["Praha"] = "Prague", ["Viedeň"] = "Vienna", ["Budapešť"] = "Budapest",
        ["Varšava"] = "Warsaw", ["Krakov"] = "Kraków", ["Berlín"] = "Berlin", ["Mníchov"] = "Munich", ["Ženeva"] = "Geneva",
        ["Paríž"] = "Paris", ["Londýn"] = "London", ["Brusel"] = "Brussels", ["Kodaň"] = "Copenhagen", ["Štokholm"] = "Stockholm",
        ["Lisabon"] = "Lisbon", ["Rím"] = "Rome", ["Miláno"] = "Milan", ["Benátky"] = "Venice", ["Neapol"] = "Naples",
        ["Atény"] = "Athens", ["Záhreb"] = "Zagreb", ["Ľubľana"] = "Ljubljana", ["Belehrad"] = "Belgrade", ["Bukurešť"] = "Bucharest",
        ["Kyjev"] = "Kyiv", ["Ľvov"] = "Lviv", ["Užhorod"] = "Uzhhorod", ["Moskva"] = "Moscow", ["Petrohrad"] = "Saint Petersburg",
        ["Káhira"] = "Cairo", ["Dubaj"] = "Dubai", ["Rijád"] = "Riyadh", ["Teherán"] = "Tehran", ["Bombaj"] = "Mumbai",
        ["Dillí"] = "Delhi", ["Bengalúru"] = "Bengaluru", ["Káthmandu"] = "Kathmandu", ["Singapur"] = "Singapore",
        ["Hongkong"] = "Hong Kong", ["Šanghaj"] = "Shanghai", ["Peking"] = "Beijing", ["Soul"] = "Seoul", ["Tokio"] = "Tokyo",
        ["Mexiko"] = "Mexico City", ["Bogota"] = "Bogotá", ["Kilimandžáro"] = "Kilimanjaro", ["Kapské Mesto"] = "Cape Town",
        ["Marrákeš"] = "Marrakesh", ["Madagaskar"] = "Madagascar", ["Grónsko"] = "Greenland",
        ["Južný pól"] = "South Pole", ["Severný pól"] = "North Pole",
    };

    public static readonly Dictionary<string, string> CountryEn = new()
    {
        ["Slovensko"] = "Slovakia", ["Česko"] = "Czechia", ["Rakúsko"] = "Austria", ["Maďarsko"] = "Hungary", ["Poľsko"] = "Poland",
        ["Nemecko"] = "Germany", ["Švajčiarsko"] = "Switzerland", ["Francúzsko"] = "France", ["Spojené kráľovstvo"] = "United Kingdom",
        ["Írsko"] = "Ireland", ["Holandsko"] = "Netherlands", ["Belgicko"] = "Belgium", ["Dánsko"] = "Denmark", ["Nórsko"] = "Norway",
        ["Švédsko"] = "Sweden", ["Fínsko"] = "Finland", ["Island"] = "Iceland", ["Španielsko"] = "Spain", ["Portugalsko"] = "Portugal",
        ["Taliansko"] = "Italy", ["Grécko"] = "Greece", ["Chorvátsko"] = "Croatia", ["Slovinsko"] = "Slovenia", ["Srbsko"] = "Serbia",
        ["Rumunsko"] = "Romania", ["Bulharsko"] = "Bulgaria", ["Ukrajina"] = "Ukraine", ["Rusko"] = "Russia", ["Turecko"] = "Turkey",
        ["Izrael"] = "Israel", ["SAE"] = "UAE", ["Saudská Arábia"] = "Saudi Arabia", ["Irán"] = "Iran", ["Nepál"] = "Nepal",
        ["Nepál/Čína"] = "Nepal/China", ["Thajsko"] = "Thailand", ["Singapur"] = "Singapore", ["Indonézia"] = "Indonesia",
        ["Čína"] = "China", ["Južná Kórea"] = "South Korea", ["Japonsko"] = "Japan", ["Filipíny"] = "Philippines",
        ["Austrália"] = "Australia", ["Nový Zéland"] = "New Zealand", ["Kanada"] = "Canada", ["Mexiko"] = "Mexico", ["Kuba"] = "Cuba",
        ["Kolumbia"] = "Colombia", ["Brazília"] = "Brazil", ["Argentína"] = "Argentina", ["Čile"] = "Chile", ["Nigéria"] = "Nigeria",
        ["Keňa"] = "Kenya", ["Tanzánia"] = "Tanzania", ["JAR"] = "South Africa", ["Maroko"] = "Morocco", ["Madagaskar"] = "Madagascar",
        ["Grónsko"] = "Greenland", ["Antarktída"] = "Antarctica", ["Arktída"] = "Arctic",
    };

    public static string Localize(string sk, Dictionary<string, string> en) =>
        Loc.IsEnglish && en.TryGetValue(sk, out var e) ? e : sk;

    static string Fold(string s)
    {
        var d = s.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var ch in d) if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(char.ToLowerInvariant(ch));
        return sb.ToString();
    }

    public static IEnumerable<Place> Search(string query, int max = 8)
    {
        var q = Fold(query.Trim());
        if (q.Length == 0) return Enumerable.Empty<Place>();
        // hľadá v slovenských aj anglických názvoch
        return All.Select(p => (p, f: Fold(p.DisplayName), c: Fold(p.DisplayCountry), f2: Fold(p.Name + " " + p.Country + " "
                                + (NameEn.TryGetValue(p.Name, out var ne) ? ne : "") + " " + (CountryEn.TryGetValue(p.Country, out var ce) ? ce : ""))))
                  .Where(x => x.f.Contains(q) || x.c.Contains(q) || x.f2.Contains(q))
                  .OrderBy(x => x.f.StartsWith(q) ? 0 : 1).ThenBy(x => x.f)
                  .Take(max).Select(x => x.p);
    }

    static readonly Regex Coord = new(@"^\s*(-?\d+(?:[.,]\d+)?)\s*°?\s*([NSJnsj])?\s*[,;\s]\s*(-?\d+(?:[.,]\d+)?)\s*°?\s*([EWVZewvz])?\s*$");

    /// <summary>Rozpozná "48.15, 17.11", "48,15 17,11" alebo "48.1N 17.1E" / "48.1 S 17.1 V".</summary>
    public static bool TryParseCoordinates(string text, out double lat, out double lon)
    {
        lat = lon = 0;
        // "48,15, 17,11" -> čiarka ako desatinný oddeľovač aj oddeľovač; skúsime najprv bodkočiarku/medzeru
        var t = text.Trim();
        var m = Coord.Match(t);
        if (!m.Success)
        {
            var parts = t.Split(new[] { ' ', ';', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2) m = Coord.Match(parts[0] + " " + parts[1]);
            if (!m.Success) return false;
        }
        lat = double.Parse(m.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
        lon = double.Parse(m.Groups[3].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
        var ns = m.Groups[2].Value.ToUpperInvariant();
        var ew = m.Groups[4].Value.ToUpperInvariant();
        // slovensky S = sever, J = juh; anglicky N = north, S = south
        if (ns == "J" || (ns == "S" && Loc.IsEnglish)) lat = -Math.Abs(lat);
        if (ew == "W" || ew == "Z") lon = -Math.Abs(lon);
        return lat >= -90 && lat <= 90 && lon >= -180 && lon <= 180;
    }

    public static string FormatLat(double lat) => $"{Math.Abs(lat).ToString("0.00", Loc.Culture)}° {(lat >= 0 ? Loc.T("coord.N") : Loc.T("coord.S"))}";
    public static string FormatLon(double lon) => $"{Math.Abs(lon).ToString("0.00", Loc.Culture)}° {(lon >= 0 ? Loc.T("coord.E") : Loc.T("coord.W"))}";
    public static string Format(double lat, double lon) => $"{FormatLat(lat)} · {FormatLon(lon)}";
    public static readonly CultureInfo Sk = CultureInfo.GetCultureInfo("sk-SK");
}
