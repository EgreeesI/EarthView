using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using EarthView.Core;

namespace TexTool;

/// <summary>
/// Pripraví textúry pre EarthView:
///   TexTool evt     vstup.jpg  výstup.evt  [--tiles 4x2]
///   TexTool preview vstup.jpg  výstup.jpg  [--width 720]
/// </summary>
public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            if (args.Length < 3) { Usage(); return 1; }
            string mode = args[0].ToLowerInvariant(), input = args[1], output = args[2];
            int tx = 4, ty = 2, width = 720;
            for (int i = 3; i < args.Length - 1; i++)
            {
                if (args[i] == "--tiles") { var p = args[i + 1].Split('x'); tx = int.Parse(p[0]); ty = int.Parse(p[1]); }
                if (args[i] == "--width") width = int.Parse(args[i + 1]);
            }
            var sw = Stopwatch.StartNew();
            Console.WriteLine($"Načítavam {Path.GetFileName(input)} …");
            BitmapSource src = Decode(input);
            Console.WriteLine($"  {src.PixelWidth} × {src.PixelHeight} px ({sw.Elapsed.TotalSeconds:0.0} s)");

            if (mode == "evt") MakeEvt(src, output, tx, ty);
            else if (mode == "preview") MakePreview(src, output, width);
            else { Usage(); return 1; }

            Console.WriteLine($"Hotovo za {sw.Elapsed.TotalSeconds:0.0} s");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("CHYBA: " + ex);
            return 2;
        }
    }

    static void Usage() => Console.WriteLine("TexTool evt <vstup.jpg> <výstup.evt> [--tiles 4x2]\nTexTool preview <vstup.jpg> <výstup.jpg> [--width 720]");

    static BitmapSource Decode(string path)
    {
        using var fs = File.OpenRead(path);
        var dec = BitmapDecoder.Create(fs, BitmapCreateOptions.IgnoreColorProfile | BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        BitmapSource f = dec.Frames[0];
        if (f.Format != PixelFormats.Bgr24)
        {
            var conv = new FormatConvertedBitmap(f, PixelFormats.Bgr24, null, 0);
            var cached = new CachedBitmap(conv, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            cached.Freeze();
            return cached;
        }
        f.Freeze();
        return f;
    }

    static void MakeEvt(BitmapSource src, string output, int tx, int ty)
    {
        int W = src.PixelWidth, H = src.PixelHeight;
        int tw = W / tx, th = H / ty;
        if (tw * tx != W || th * ty != H) Console.WriteLine($"  Upozornenie: rozmer nie je deliteľný {tx}×{ty}, okraj {W - tw * tx}×{H - th * ty} px sa oreže.");
        Console.WriteLine($"  dlaždice {tx}×{ty} po {tw}×{th} px, kompresia BC1 + mipmapy");
        EvtBuilder.Build(output, tx, ty, tw, th, layer =>
        {
            int cx = layer % tx, cy = layer / tx;
            var bgr = new byte[tw * th * 3];
            src.CopyPixels(new Int32Rect(cx * tw, cy * th, tw, th), bgr, tw * 3, 0);
            for (int i = 0; i < bgr.Length; i += 3) (bgr[i], bgr[i + 2]) = (bgr[i + 2], bgr[i]); // BGR -> RGB
            return bgr;
        }, Console.WriteLine);
    }

    static void MakePreview(BitmapSource src, string output, int width)
    {
        double s = (double)width / src.PixelWidth;
        var scaled = new TransformedBitmap(src, new ScaleTransform(s, s));
        var enc = new JpegBitmapEncoder { QualityLevel = 90 };
        enc.Frames.Add(BitmapFrame.Create(scaled));
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        using var fs = File.Create(output);
        enc.Save(fs);
        Console.WriteLine($"  náhľad {output} ({width} × {(int)(src.PixelHeight * s)})");
    }
}
