using System;
using System.Collections.Generic;
using System.IO;

namespace EarthView.Core;

/// <summary>Zostaví .evt súbor z dlaždíc RGB (používa nástroj TexTool pri builde).</summary>
public static class EvtBuilder
{
    /// <param name="getTile">vráti RGB bajty dlaždice (riadok 0 = sever) pre index vrstvy</param>
    public static void Build(string outPath, int tilesX, int tilesY, int tileW, int tileH,
                             Func<int, byte[]> getTile, Action<string>? log = null)
    {
        int levels = EvtHeader.LevelCount(tileW, tileH);
        int layers = tilesX * tilesY;
        var data = new byte[levels][][];
        for (int l = 0; l < levels; l++) data[l] = new byte[layers][];
        var lw = new int[levels]; var lh = new int[levels];
        {
            int w = tileW, h = tileH;
            for (int l = 0; l < levels; l++) { lw[l] = w; lh[l] = h; w = Math.Max(1, (w + 1) / 2); h = Math.Max(1, (h + 1) / 2); }
        }

        for (int t = 0; t < layers; t++)
        {
            log?.Invoke($"  dlaždica {t + 1}/{layers}");
            byte[] rgb = getTile(t);
            int w = tileW, h = tileH;
            for (int l = 0; l < levels; l++)
            {
                data[l][t] = Bc1Encoder.Encode(rgb, w, h);
                if (l + 1 < levels) rgb = ImageOps.HalfRgb(rgb, w, h, out w, out h);
            }
        }

        var hdr = new EvtHeader
        {
            TilesX = tilesX, TilesY = tilesY, TileW = tileW, TileH = tileH, Levels = levels,
            LevelW = lw, LevelH = lh, LevelOffset = new long[levels], LevelSize = new long[levels]
        };
        long off = hdr.HeaderSize;
        for (int l = 0; l < levels; l++)
        {
            hdr.LevelOffset[l] = off;
            hdr.LevelSize[l] = (long)EvtHeader.Bc1Size(lw[l], lh[l]) * layers;
            off += hdr.LevelSize[l];
        }
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);
        using var fs = File.Create(outPath);
        hdr.Write(fs);
        for (int l = 0; l < levels; l++)
            for (int t = 0; t < layers; t++)
                fs.Write(data[l][t]);
        log?.Invoke($"  zapísané: {outPath} ({off / 1048576.0:F1} MB, {levels} úrovní)");
    }

    /// <summary>Načíta jednu úroveň (všetky vrstvy za sebou).</summary>
    public static byte[] ReadLevel(Stream s, EvtHeader h, int level)
    {
        var buf = new byte[h.LevelSize[level]];
        s.Seek(h.LevelOffset[level], SeekOrigin.Begin);
        int read = 0;
        while (read < buf.Length)
        {
            int n = s.Read(buf, read, buf.Length - read);
            if (n <= 0) throw new EndOfStreamException();
            read += n;
        }
        return buf;
    }
}
