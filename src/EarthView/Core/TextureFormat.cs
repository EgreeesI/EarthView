using System;
using System.IO;
using System.Threading.Tasks;

namespace EarthView.Core;

/// <summary>
/// Súbor .evt: dlaždicová textúra Zeme (tilesX × tilesY dlaždíc), komprimovaná BC1 (DXT1),
/// s kompletnou sadou mipmáp. Dáta sú uložené po úrovniach; v každej úrovni idú dlaždice
/// za sebou (vrstva = riadok * tilesX + stĺpec), riadok 0 = sever.
/// </summary>
public sealed class EvtHeader
{
    public const uint Magic = 0x31545645; // "EVT1"
    public int Format = 1;                 // 1 = BC1
    public int TilesX, TilesY, TileW, TileH, Levels;
    public int[] LevelW = Array.Empty<int>(), LevelH = Array.Empty<int>();
    public long[] LevelOffset = Array.Empty<long>(), LevelSize = Array.Empty<long>();
    public int Layers => TilesX * TilesY;

    public static int Bc1Size(int w, int h) => ((w + 3) / 4) * ((h + 3) / 4) * 8;

    public static EvtHeader Read(Stream s)
    {
        var r = new BinaryReader(s);
        if (r.ReadUInt32() != Magic) throw new InvalidDataException("Neplatný súbor textúry (.evt)");
        var h = new EvtHeader { Format = r.ReadInt32(), TilesX = r.ReadInt32(), TilesY = r.ReadInt32(), TileW = r.ReadInt32(), TileH = r.ReadInt32(), Levels = r.ReadInt32() };
        h.LevelW = new int[h.Levels]; h.LevelH = new int[h.Levels]; h.LevelOffset = new long[h.Levels]; h.LevelSize = new long[h.Levels];
        for (int i = 0; i < h.Levels; i++)
        {
            h.LevelW[i] = r.ReadInt32(); h.LevelH[i] = r.ReadInt32();
            h.LevelOffset[i] = r.ReadInt64(); h.LevelSize[i] = r.ReadInt64();
        }
        return h;
    }

    public void Write(Stream s)
    {
        var w = new BinaryWriter(s);
        w.Write(Magic); w.Write(Format); w.Write(TilesX); w.Write(TilesY); w.Write(TileW); w.Write(TileH); w.Write(Levels);
        for (int i = 0; i < Levels; i++) { w.Write(LevelW[i]); w.Write(LevelH[i]); w.Write(LevelOffset[i]); w.Write(LevelSize[i]); }
        w.Flush();
    }

    public int HeaderSize => 4 + 4 * 6 + Levels * 24;

    public static int LevelCount(int w, int h, int minSize = 4)
    {
        int n = 1;
        while (w > minSize && h > minSize) { w = Math.Max(1, (w + 1) / 2); h = Math.Max(1, (h + 1) / 2); n++; }
        return n;
    }
}

public static class ImageOps
{
    /// <summary>Zmenší RGB obraz na polovicu (priemer 2×2, okraje sa opakujú).</summary>
    public static byte[] HalfRgb(byte[] src, int w, int h, out int w2, out int h2)
    {
        int nw = Math.Max(1, (w + 1) / 2), nh = Math.Max(1, (h + 1) / 2);
        var dst = new byte[nw * nh * 3];
        Parallel.For(0, nh, y =>
        {
            int y0 = Math.Min(2 * y, h - 1), y1 = Math.Min(2 * y + 1, h - 1);
            for (int x = 0; x < nw; x++)
            {
                int x0 = Math.Min(2 * x, w - 1), x1 = Math.Min(2 * x + 1, w - 1);
                int a = (y0 * w + x0) * 3, b = (y0 * w + x1) * 3, c = (y1 * w + x0) * 3, d = (y1 * w + x1) * 3;
                int o = (y * nw + x) * 3;
                for (int k = 0; k < 3; k++)
                    dst[o + k] = (byte)((src[a + k] + src[b + k] + src[c + k] + src[d + k] + 2) >> 2);
            }
        });
        w2 = nw; h2 = nh;
        return dst;
    }
}

/// <summary>Jednoduchý, rýchly kompresor BC1 (DXT1) – hlavná os farieb + inset.</summary>
public static class Bc1Encoder
{
    public static byte[] Encode(byte[] rgb, int w, int h)
    {
        int bw = (w + 3) / 4, bh = (h + 3) / 4;
        var outBuf = new byte[bw * bh * 8];
        Parallel.For(0, bh, by =>
        {
            Span<int> px = stackalloc int[48];
            for (int bx = 0; bx < bw; bx++)
            {
                for (int j = 0; j < 4; j++)
                {
                    int y = Math.Min(by * 4 + j, h - 1);
                    for (int i = 0; i < 4; i++)
                    {
                        int x = Math.Min(bx * 4 + i, w - 1);
                        int s = (y * w + x) * 3, d = (j * 4 + i) * 3;
                        px[d] = rgb[s]; px[d + 1] = rgb[s + 1]; px[d + 2] = rgb[s + 2];
                    }
                }
                EncodeBlock(px, outBuf, (by * bw + bx) * 8);
            }
        });
        return outBuf;
    }

    static void EncodeBlock(Span<int> px, byte[] dst, int off)
    {
        // priemer
        float mr = 0, mg = 0, mb = 0;
        for (int i = 0; i < 16; i++) { mr += px[i * 3]; mg += px[i * 3 + 1]; mb += px[i * 3 + 2]; }
        mr /= 16; mg /= 16; mb /= 16;
        // kovariancia
        float crr = 0, crg = 0, crb = 0, cgg = 0, cgb = 0, cbb = 0;
        for (int i = 0; i < 16; i++)
        {
            float r = px[i * 3] - mr, g = px[i * 3 + 1] - mg, b = px[i * 3 + 2] - mb;
            crr += r * r; crg += r * g; crb += r * b; cgg += g * g; cgb += g * b; cbb += b * b;
        }
        // mocninová metóda – hlavná os
        float ax = 1, ay = 1, az = 1;
        for (int it = 0; it < 6; it++)
        {
            float nx = crr * ax + crg * ay + crb * az;
            float ny = crg * ax + cgg * ay + cgb * az;
            float nz = crb * ax + cgb * ay + cbb * az;
            float len = MathF.Sqrt(nx * nx + ny * ny + nz * nz);
            if (len < 1e-6f) { ax = 0.577f; ay = 0.577f; az = 0.577f; break; }
            ax = nx / len; ay = ny / len; az = nz / len;
        }
        float tmin = float.MaxValue, tmax = float.MinValue;
        for (int i = 0; i < 16; i++)
        {
            float t = (px[i * 3] - mr) * ax + (px[i * 3 + 1] - mg) * ay + (px[i * 3 + 2] - mb) * az;
            if (t < tmin) tmin = t; if (t > tmax) tmax = t;
        }
        // inset (zníži chybu na koncoch)
        float inset = (tmax - tmin) / 16f;
        tmin += inset; tmax -= inset;
        int c0 = To565(mr + ax * tmax, mg + ay * tmax, mb + az * tmax);
        int c1 = To565(mr + ax * tmin, mg + ay * tmin, mb + az * tmin);
        if (c0 < c1) (c0, c1) = (c1, c0);

        uint indices = 0;
        if (c0 == c1)
        {
            indices = 0; // všetky = color0
        }
        else
        {
            Span<int> pal = stackalloc int[12];
            From565(c0, pal, 0); From565(c1, pal, 3);
            for (int k = 0; k < 3; k++)
            {
                pal[6 + k] = (2 * pal[k] + pal[3 + k] + 1) / 3;
                pal[9 + k] = (pal[k] + 2 * pal[3 + k] + 1) / 3;
            }
            for (int i = 0; i < 16; i++)
            {
                int best = 0, bestD = int.MaxValue;
                for (int p = 0; p < 4; p++)
                {
                    int dr = px[i * 3] - pal[p * 3], dg = px[i * 3 + 1] - pal[p * 3 + 1], db = px[i * 3 + 2] - pal[p * 3 + 2];
                    int dd = dr * dr * 3 + dg * dg * 4 + db * db * 2;
                    if (dd < bestD) { bestD = dd; best = p; }
                }
                indices |= (uint)best << (2 * i);
            }
        }
        dst[off] = (byte)(c0 & 0xFF); dst[off + 1] = (byte)(c0 >> 8);
        dst[off + 2] = (byte)(c1 & 0xFF); dst[off + 3] = (byte)(c1 >> 8);
        dst[off + 4] = (byte)indices; dst[off + 5] = (byte)(indices >> 8);
        dst[off + 6] = (byte)(indices >> 16); dst[off + 7] = (byte)(indices >> 24);
    }

    static int To565(float r, float g, float b)
    {
        int ri = Math.Clamp((int)MathF.Round(r * 31f / 255f), 0, 31);
        int gi = Math.Clamp((int)MathF.Round(g * 63f / 255f), 0, 63);
        int bi = Math.Clamp((int)MathF.Round(b * 31f / 255f), 0, 31);
        return (ri << 11) | (gi << 5) | bi;
    }

    static void From565(int c, Span<int> dst, int o)
    {
        int r = (c >> 11) & 31, g = (c >> 5) & 63, b = c & 31;
        dst[o] = (r << 3) | (r >> 2); dst[o + 1] = (g << 2) | (g >> 4); dst[o + 2] = (b << 3) | (b >> 2);
    }
}
