using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Numerics;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using EarthView.Core;
using EarthView.Services;
using OpenTK.Graphics.OpenGL4;

namespace EarthView.Rendering;

/// <summary>Parametre jedného snímku.</summary>
public sealed class FrameParams
{
    public ViewCamera Camera = new();
    public DateTime TimeUtc;
    public bool Clouds = true, Lights = true, Atmosphere = true, Grid, Stars = true;
    public float Exposure = 1f;
    public float CloudOpacity = 1f;
    public bool MilkyWay = true;
    public bool NightDark = true;
    public float NightDarkness = 0.7f;
    public float MilkyWayOpacity = 0.7f;
    public System.Numerics.Vector3 AtmoColor = new(0.17f, 0.42f, 1f);
    public float AtmoStrength = 1f;
    public float DayMix;
}

/// <summary>
/// Vykresľuje zemeguľu. Všetky GL volania musia prebiehať vo vlákne s aktívnym kontextom –
/// preto sa nahrávanie textúr deje cez frontu, ktorá sa spracúva v Render().
/// </summary>
public sealed class GlobeRenderer : IDisposable
{
    const int GL_COMPRESSED_RGB_S3TC_DXT1 = 0x83F0;
    const int GL_TEXTURE_MAX_ANISOTROPY = 0x84FE;
    const int GL_MAX_TEXTURE_MAX_ANISOTROPY = 0x84FF;

    sealed class TexArray
    {
        public int Id;
        public int TilesX = 1, TilesY = 1;
        public bool HasData;
        public int Generation;
    }

    int _program, _vao;
    readonly TexArray _dayA = new(), _dayB = new(), _night = new();
    int _cloudTex;
    bool _hasClouds;
    readonly ConcurrentQueue<Action> _glJobs = new();
    readonly System.Collections.Generic.Dictionary<string, int> _uniforms = new();
    float _maxAniso = 1f;
    public bool Initialized { get; private set; }
    public string? InitError { get; private set; }
    public bool HasPendingWork => !_glJobs.IsEmpty;

    /// <summary>Volá sa po každom kroku nahrávania (na prekreslenie a priebeh).</summary>
    public event Action<string, double>? LoadProgress;

    public void Initialize()
    {
        try
        {
            string vs = LoadShader("globe.vert"), fs = LoadShader("globe.frag");
            _program = Link(Compile(ShaderType.VertexShader, vs), Compile(ShaderType.FragmentShader, fs));
            WatchShaders();
            _vao = GL.GenVertexArray();

            if (!HasExtension("GL_EXT_texture_compression_s3tc"))
                InitError = Loc.T("err.s3tc");

            try { GL.GetFloat((GetPName)GL_MAX_TEXTURE_MAX_ANISOTROPY, out _maxAniso); } catch { _maxAniso = 1f; }
            if (_maxAniso < 1f) _maxAniso = 1f;

            foreach (var t in new[] { _dayA, _dayB, _night }) { t.Id = GL.GenTexture(); UploadPlaceholderArray(t.Id); }
            _cloudTex = GL.GenTexture();
            UploadPlaceholder2D(_cloudTex);
            Initialized = true;
            GL.GetInteger(GetPName.MaxTextureSize, out int maxTex);
            GL.GetInteger(GetPName.MaxArrayTextureLayers, out int maxLayers);
            Log.Write($"GL vendor={GL.GetString(StringName.Vendor)} renderer={GL.GetString(StringName.Renderer)} version={GL.GetString(StringName.Version)}");
            Log.Write($"GL maxTex={maxTex} maxLayers={maxLayers} s3tc={HasExtension("GL_EXT_texture_compression_s3tc")} aniso={_maxAniso} err={GL.GetError()}");
        }
        catch (Exception ex)
        {
            InitError = ex.Message;
            Log.Write("Initialize FAILED: " + ex);
        }
    }

    bool _s3tcArrayBroken;   // ovládač odmietol BC1 v 2D poli -> nahrávame nekomprimované

    static void Col565(int c, Span<int> pal, int at)
    {
        int r = (c >> 11) & 31, g = (c >> 5) & 63, b = c & 31;
        pal[at] = (r << 3) | (r >> 2); pal[at + 1] = (g << 2) | (g >> 4); pal[at + 2] = (b << 3) | (b >> 2);
    }

    /// <summary>Rozbalí BC1 (všetky vrstvy) do RGB8.</summary>
    static byte[] DecodeBc1(byte[] src, int w, int h, int layers)
    {
        int bw = (w + 3) / 4, bh = (h + 3) / 4, layerBytes = bw * bh * 8;
        var dst = new byte[w * h * 3 * layers];
        System.Threading.Tasks.Parallel.For(0, layers * bh, job =>
        {
            int l = job / bh, by = job % bh;
            Span<int> pal = stackalloc int[12];
            for (int bx = 0; bx < bw; bx++)
            {
                int o = l * layerBytes + (by * bw + bx) * 8;
                int c0 = src[o] | (src[o + 1] << 8), c1 = src[o + 2] | (src[o + 3] << 8);
                uint idx = (uint)(src[o + 4] | (src[o + 5] << 8) | (src[o + 6] << 16) | (src[o + 7] << 24));
                Col565(c0, pal, 0); Col565(c1, pal, 3);
                for (int k = 0; k < 3; k++)
                {
                    if (c0 > c1) { pal[6 + k] = (2 * pal[k] + pal[3 + k] + 1) / 3; pal[9 + k] = (pal[k] + 2 * pal[3 + k] + 1) / 3; }
                    else { pal[6 + k] = (pal[k] + pal[3 + k]) / 2; pal[9 + k] = 0; }
                }
                for (int i = 0; i < 16; i++)
                {
                    int x = bx * 4 + (i & 3), y = by * 4 + (i >> 2);
                    if (x >= w || y >= h) continue;
                    int k = (int)((idx >> (2 * i)) & 3) * 3;
                    int d = ((l * h + y) * w + x) * 3;
                    dst[d] = (byte)pal[k]; dst[d + 1] = (byte)pal[k + 1]; dst[d + 2] = (byte)pal[k + 2];
                }
            }
        });
        return dst;
    }

    public int DebugMode { get; set; }
    public event Action<string?>? ShaderReloaded;   // null = OK, inak text chyby
    public event Action? RedrawRequested;
    FileSystemWatcher? _watcher;
    int _reloadPending;

    static string ShaderDir => Path.Combine(AppContext.BaseDirectory, "shaders");

    /// <summary>Shader zo súboru vedľa EXE (ak existuje), inak zabudovaný.</summary>
    static string LoadShader(string name)
    {
        string file = Path.Combine(ShaderDir, name);
        if (File.Exists(file))
        {
            for (int i = 0; i < 5; i++)
            {
                try { return Sanitize(File.ReadAllText(file)); }
                catch (IOException) { System.Threading.Thread.Sleep(50); } // súbor sa práve zapisuje
            }
        }
        return ReadResource(name);
    }

    static string Sanitize(string text)
    {
        var sb = new System.Text.StringBuilder();
        foreach (char ch in text.TrimStart('\uFEFF')) sb.Append(ch < 128 ? ch : ' ');
        sb.Append('\n');
        return sb.ToString();
    }

    void WatchShaders()
    {
        if (!Directory.Exists(ShaderDir)) return;
        _watcher = new FileSystemWatcher(ShaderDir) { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName, EnableRaisingEvents = true };
        FileSystemEventHandler h = (_, _) => { Interlocked.Exchange(ref _reloadPending, 1); RedrawRequested?.Invoke(); };
        _watcher.Changed += h; _watcher.Created += h;
        _watcher.Renamed += (_, _) => { Interlocked.Exchange(ref _reloadPending, 1); RedrawRequested?.Invoke(); };
    }

    void ReloadIfRequested()
    {
        if (Interlocked.Exchange(ref _reloadPending, 0) == 0) return;
        System.Threading.Thread.Sleep(80);
        try
        {
            int p = Link(Compile(ShaderType.VertexShader, LoadShader("globe.vert")), Compile(ShaderType.FragmentShader, LoadShader("globe.frag")));
            GL.DeleteProgram(_program);
            _program = p;
            _uniforms.Clear();
            ShaderReloaded?.Invoke(null);
        }
        catch (Exception ex) { ShaderReloaded?.Invoke(ex.Message); }
    }

    static string ReadResource(string name)
    {
        var asm = Assembly.GetExecutingAssembly();
        foreach (var r in asm.GetManifestResourceNames())
            if (r.EndsWith(name, StringComparison.OrdinalIgnoreCase))
            {
                using var s = asm.GetManifestResourceStream(r)!;
                using var rd = new StreamReader(s);
                // GLSL povoľuje len ASCII a OpenTK odovzdáva dĺžku v znakoch (nie bajtoch) –
                // diakritika v komentároch by odrezala koniec shadera. Preto ju nahradíme.
                var sb = new System.Text.StringBuilder();
                foreach (char ch in rd.ReadToEnd().TrimStart('\uFEFF'))
                    sb.Append(ch < 128 ? ch : ' ');
                sb.Append('\n');
                return sb.ToString();
            }
        throw new FileNotFoundException("Shader not found: " + name);
    }

    static bool HasExtension(string name)
    {
        GL.GetInteger(GetPName.NumExtensions, out int n);
        for (int i = 0; i < n; i++)
            if (GL.GetString(StringNameIndexed.Extensions, i) == name) return true;
        return false;
    }

    static int Compile(ShaderType type, string src)
    {
        int s = GL.CreateShader(type);
        GL.ShaderSource(s, src);
        GL.CompileShader(s);
        GL.GetShader(s, ShaderParameter.CompileStatus, out int ok);
        if (ok == 0) throw new Exception($"Chyba shadera {type}: {GL.GetShaderInfoLog(s)}");
        return s;
    }

    static int Link(int vs, int fs)
    {
        int p = GL.CreateProgram();
        GL.AttachShader(p, vs); GL.AttachShader(p, fs);
        GL.LinkProgram(p);
        GL.GetProgram(p, GetProgramParameterName.LinkStatus, out int ok);
        if (ok == 0) throw new Exception("Chyba linkovania: " + GL.GetProgramInfoLog(p));
        GL.DetachShader(p, vs); GL.DetachShader(p, fs);
        GL.DeleteShader(vs); GL.DeleteShader(fs);
        return p;
    }

    static unsafe void UploadPlaceholderArray(int id)
    {
        GL.BindTexture(TextureTarget.Texture2DArray, id);
        byte* px = stackalloc byte[4] { 10, 16, 40, 255 };
        GL.TexImage3D(TextureTarget.Texture2DArray, 0, PixelInternalFormat.Rgba8, 1, 1, 1, 0, PixelFormat.Rgba, PixelType.UnsignedByte, (IntPtr)px);
        GL.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureBaseLevel, 0);
        GL.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMaxLevel, 0);
        GL.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
    }

    static unsafe void UploadPlaceholder2D(int id)
    {
        GL.BindTexture(TextureTarget.Texture2D, id);
        byte* px = stackalloc byte[4] { 0, 0, 0, 0 };
        GL.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.R8, 1, 1, 0, PixelFormat.Red, PixelType.UnsignedByte, (IntPtr)px);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMaxLevel, 0);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
    }

    public enum Slot { DayA, DayB, Night }

    TexArray Get(Slot s) => s switch { Slot.DayA => _dayA, Slot.DayB => _dayB, _ => _night };

    /// <summary>
    /// Načíta .evt súbor na pozadí a postupne ho nahrá do GPU od najmenšej mipmapy po najväčšiu.
    /// quality: 0 = všetky úrovne, 1 = bez najväčšej, 2 = bez dvoch najväčších.
    /// </summary>
    public Task LoadEvtAsync(Slot slot, string path, int quality, Action requestRender, CancellationToken ct)
    {
        return Task.Run(() =>
        {
            var tex = Get(slot);
            int gen = Interlocked.Increment(ref tex.Generation);
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20);
            var h = EvtHeader.Read(fs);
            int skip = Math.Clamp(quality, 0, Math.Max(0, h.Levels - 4));
            int glLevels = h.Levels - skip;
            string label = Path.GetFileNameWithoutExtension(path);

            // nová textúra, aby sa nemiešali staré a nové dáta
            int newId = 0;
            var created = new TaskCompletionSource();
            _glJobs.Enqueue(() =>
            {
                newId = GL.GenTexture();
                GL.BindTexture(TextureTarget.Texture2DArray, newId);
                GL.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.LinearMipmapLinear);
                GL.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
                GL.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
                GL.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
                GL.TexParameter(TextureTarget.Texture2DArray, (TextureParameterName)GL_TEXTURE_MAX_ANISOTROPY, Math.Min(8f, _maxAniso));
                GL.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureMaxLevel, glLevels - 1);
                Log.Write($"{label}: textúra {newId}, úrovne {glLevels} (vynechané {skip}), err={GL.GetError()}");
                created.TrySetResult();
            });
            requestRender();
            created.Task.Wait(ct);

            long total = 0, done = 0;
            for (int l = skip; l < h.Levels; l++) total += h.LevelSize[l];

            for (int fileLevel = h.Levels - 1; fileLevel >= skip; fileLevel--)
            {
                if (ct.IsCancellationRequested || gen != Volatile.Read(ref tex.Generation))
                {
                    int orphan = newId;
                    _glJobs.Enqueue(() => { if (tex.Id != orphan) GL.DeleteTexture(orphan); });
                    requestRender();
                    return;
                }
                byte[] stored = EvtBuilder.ReadLevel(fs, h, fileLevel);
                int glLevel = fileLevel - skip;
                // OpenGL vyžaduje rozmery mipmáp zaokrúhlené NADOL (675 -> 337). Súbor ich má
                // zaokrúhlené nahor (338); prísne ovládače (AMD) by textúru odmietli ako neúplnú.
                int w = Math.Max(1, h.LevelW[skip] >> glLevel), hh = Math.Max(1, h.LevelH[skip] >> glLevel);
                byte[] data = RepackBc1(stored, h.LevelW[fileLevel], h.LevelH[fileLevel], w, hh, h.Layers);
                var uploaded = new TaskCompletionSource();
                _glJobs.Enqueue(() =>
                {
                    if (gen != Volatile.Read(ref tex.Generation))
                    {
                        // medzitým začalo nové načítanie – túto (starú) textúru zahodíme
                        if (tex.Id != newId && newId != 0) { GL.DeleteTexture(newId); newId = 0; }
                        uploaded.TrySetResult();
                        return;
                    }
                    GL.GetError(); // vyčistiť staré chyby
                    GL.BindTexture(TextureTarget.Texture2DArray, newId);
                    bool uploadedOk = false;
                    if (!_s3tcArrayBroken)
                    {
                        unsafe
                        {
                            fixed (byte* p = data)
                                GL.CompressedTexImage3D(TextureTarget.Texture2DArray, glLevel, (InternalFormat)GL_COMPRESSED_RGB_S3TC_DXT1,
                                    w, hh, h.Layers, 0, data.Length, (IntPtr)p);
                        }
                        var err = GL.GetError();
                        Log.Write($"{label} level {glLevel} {w}x{hh}x{h.Layers} BC1 {data.Length} B -> {err}");
                        if (err == ErrorCode.NoError) uploadedOk = true;
                        else if (glLevel == glLevels - 1) { _s3tcArrayBroken = true; Log.Write("BC1 v 2D poli nefunguje -> prechod na nekomprimované RGB8"); }
                    }
                    if (!uploadedOk && _s3tcArrayBroken && !(glLevel == 0 && skip == 0))
                    {
                        // záloha: rozbaliť na CPU (najväčšiu úroveň vynecháme kvôli pamäti)
                        byte[] rgb = DecodeBc1(data, w, hh, h.Layers);
                        GL.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
                        unsafe
                        {
                            fixed (byte* p = rgb)
                                GL.TexImage3D(TextureTarget.Texture2DArray, glLevel, PixelInternalFormat.Rgb8, w, hh, h.Layers, 0, PixelFormat.Rgb, PixelType.UnsignedByte, (IntPtr)p);
                        }
                        var err = GL.GetError();
                        Log.Write($"{label} level {glLevel} {w}x{hh}x{h.Layers} RGB8 -> {err}");
                        uploadedOk = err == ErrorCode.NoError;
                    }
                    if (uploadedOk)
                        GL.TexParameter(TextureTarget.Texture2DArray, TextureParameterName.TextureBaseLevel, glLevel);
                    if (tex.Id != newId)
                    {
                        int old = tex.Id;
                        tex.Id = newId;
                        if (old != 0) GL.DeleteTexture(old);
                    }
                    tex.TilesX = h.TilesX; tex.TilesY = h.TilesY; tex.HasData = true;
                    uploaded.TrySetResult();
                });
                requestRender();
                uploaded.Task.Wait(ct);
                done += h.LevelSize[fileLevel];
                LoadProgress?.Invoke(label, (double)done / total);
            }
        }, ct);
    }

    /// <summary>Oreže BC1 dáta každej vrstvy na menší počet blokov (zachová ľavý horný roh).</summary>
    static byte[] RepackBc1(byte[] src, int srcW, int srcH, int dstW, int dstH, int layers)
    {
        int sbw = (srcW + 3) / 4, sbh = (srcH + 3) / 4, dbw = (dstW + 3) / 4, dbh = (dstH + 3) / 4;
        if (sbw == dbw && sbh == dbh) return src;
        var dst = new byte[dbw * dbh * 8 * layers];
        int sLayer = sbw * sbh * 8, dLayer = dbw * dbh * 8;
        for (int l = 0; l < layers; l++)
            for (int r = 0; r < dbh; r++)
                System.Buffer.BlockCopy(src, l * sLayer + r * sbw * 8, dst, l * dLayer + r * dbw * 8, dbw * 8);
        return dst;
    }

    /// <summary>Nahrá mapu oblakov (môže byť volané z ľubovoľného vlákna).</summary>
    public void SetClouds(CloudMap map, Action requestRender)
    {
        _glJobs.Enqueue(() =>
        {
            unsafe
            {
                fixed (byte* p = map.Data)
                {
                    GL.BindTexture(TextureTarget.Texture2D, _cloudTex);
                    GL.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
                    GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.R8, map.Width, map.Height, 0, PixelFormat.Red, PixelType.UnsignedByte, (IntPtr)p);
                }
            }
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMaxLevel, 1000);
            GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.LinearMipmapLinear);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.Repeat);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
            GL.TexParameter(TextureTarget.Texture2D, (TextureParameterName)GL_TEXTURE_MAX_ANISOTROPY, Math.Min(4f, _maxAniso));
            _hasClouds = true;
        });
        requestRender();
    }

    int U(string name)
    {
        if (!_uniforms.TryGetValue(name, out int loc)) { loc = GL.GetUniformLocation(_program, name); _uniforms[name] = loc; }
        return loc;
    }

    /// <summary>Spracuje čakajúce nahrávania (časový limit, aby UI nezamŕzalo).</summary>
    void ProcessJobs()
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < 25 && _glJobs.TryDequeue(out var job)) job();
    }

    /// <summary>Spracuje čakajúce nahrávania mimo bežného vykresľovania (keď je okno skryté).</summary>
    public void PumpJobs() { if (Initialized) ProcessJobs(); }

    /// <summary>Vykreslí snímok do vlastného framebuffera a vráti pixely BGRA (riadok 0 = hore).</summary>
    public byte[] RenderOffscreen(int width, int height, FrameParams f)
    {
        GL.GetInteger(GetPName.FramebufferBinding, out int prevFbo);
        int fbo = GL.GenFramebuffer();
        int rb = GL.GenRenderbuffer();
        try
        {
            GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer, rb);
            GL.RenderbufferStorage(RenderbufferTarget.Renderbuffer, RenderbufferStorage.Rgba8, width, height);
            GL.BindFramebuffer(FramebufferTarget.Framebuffer, fbo);
            GL.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, RenderbufferTarget.Renderbuffer, rb);
            var status = GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
            if (status != FramebufferErrorCode.FramebufferComplete) throw new Exception("Framebuffer: " + status);

            while (!_glJobs.IsEmpty) ProcessJobs();   // všetky textúry musia byť nahraté
            Render(width, height, f);
            GL.Finish();

            var buf = new byte[width * height * 4];
            GL.PixelStore(PixelStoreParameter.PackAlignment, 1);
            unsafe { fixed (byte* p = buf) GL.ReadPixels(0, 0, width, height, PixelFormat.Bgra, PixelType.UnsignedByte, (IntPtr)p); }
            // OpenGL má riadok 0 dole – otočíme
            var flipped = new byte[buf.Length];
            int stride = width * 4;
            for (int y = 0; y < height; y++) System.Buffer.BlockCopy(buf, (height - 1 - y) * stride, flipped, y * stride, stride);
            return flipped;
        }
        finally
        {
            GL.BindFramebuffer(FramebufferTarget.Framebuffer, prevFbo);
            GL.DeleteFramebuffer(fbo);
            GL.DeleteRenderbuffer(rb);
        }
    }

    public void Render(int width, int height, FrameParams f)
    {
        if (!Initialized) { GL.ClearColor(0, 0, 0, 1); GL.Clear(ClearBufferMask.ColorBufferBit); return; }
        ProcessJobs();
        ReloadIfRequested();

        GL.Viewport(0, 0, Math.Max(1, width), Math.Max(1, height));
        GL.Disable(EnableCap.DepthTest);
        GL.Disable(EnableCap.Blend);
        GL.ClearColor(0, 0, 0, 1);
        GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

        GL.UseProgram(_program);
        f.Camera.Basis(out Vector3 pos, out Vector3 fwd, out Vector3 right, out Vector3 up);
        GL.Uniform3(U("uCamPos"), pos.X, pos.Y, pos.Z);
        GL.Uniform3(U("uFwd"), fwd.X, fwd.Y, fwd.Z);
        GL.Uniform3(U("uRight"), right.X, right.Y, right.Z);
        GL.Uniform3(U("uUp"), up.X, up.Y, up.Z);
        GL.Uniform1(U("uTanHalf"), f.Camera.TanHalf);
        GL.Uniform1(U("uAspect"), (float)width / Math.Max(1, height));

        var (sLat, sLon) = SunMath.Subsolar(f.TimeUtc);
        var sun = SunMath.ToVec(sLat, sLon);
        GL.Uniform3(U("uSunDir"), sun.X, sun.Y, sun.Z);
        GL.Uniform1(U("uGmst"), (float)(SunMath.GmstDeg(f.TimeUtc) * Math.PI / 180.0));

        GL.ActiveTexture(TextureUnit.Texture0); GL.BindTexture(TextureTarget.Texture2DArray, _dayA.Id);
        GL.ActiveTexture(TextureUnit.Texture1); GL.BindTexture(TextureTarget.Texture2DArray, _dayB.HasData ? _dayB.Id : _dayA.Id);
        GL.ActiveTexture(TextureUnit.Texture2); GL.BindTexture(TextureTarget.Texture2DArray, _night.Id);
        GL.ActiveTexture(TextureUnit.Texture3); GL.BindTexture(TextureTarget.Texture2D, _cloudTex);
        GL.ActiveTexture(TextureUnit.Texture0);
        GL.Uniform1(U("uDayA"), 0); GL.Uniform1(U("uDayB"), 1); GL.Uniform1(U("uNight"), 2); GL.Uniform1(U("uClouds"), 3);
        GL.Uniform1(U("uDayMix"), _dayB.HasData ? f.DayMix : 0f);
        GL.Uniform2(U("uDayTiles"), _dayA.TilesX, _dayA.TilesY);
        GL.Uniform2(U("uNightTiles"), _night.TilesX, _night.TilesY);
        GL.Uniform1(U("uHasDay"), _dayA.HasData ? 1 : 0);
        GL.Uniform1(U("uHasNight"), _night.HasData ? 1 : 0);
        GL.Uniform1(U("uHasClouds"), _hasClouds ? 1 : 0);
        GL.Uniform1(U("uClouds_On"), f.Clouds ? 1 : 0);
        GL.Uniform1(U("uLights_On"), f.Lights ? 1 : 0);
        GL.Uniform1(U("uAtmo_On"), f.Atmosphere ? 1 : 0);
        GL.Uniform1(U("uGrid_On"), f.Grid ? 1 : 0);
        GL.Uniform1(U("uStars_On"), f.Stars ? 1 : 0);
        GL.Uniform1(U("uNightDark_On"), f.NightDark ? 1 : 0);
        GL.Uniform1(U("uNightDarkness"), f.NightDarkness);
        GL.Uniform1(U("uMilkyWay_On"), f.MilkyWay ? 1 : 0);
        GL.Uniform1(U("uMilkyWayOpacity"), f.MilkyWayOpacity);
        GL.Uniform1(U("uExposure"), f.Exposure);
        GL.Uniform1(U("uCloudOpacity"), f.CloudOpacity);
        GL.Uniform3(U("uAtmoColor"), f.AtmoColor.X, f.AtmoColor.Y, f.AtmoColor.Z);
        GL.Uniform1(U("uAtmoStrength"), f.AtmoStrength);
        GL.Uniform1(U("uDebug"), DebugMode);

        GL.BindVertexArray(_vao);
        GL.DrawArrays(PrimitiveType.Triangles, 0, 3);
        GL.BindVertexArray(0);
    }

    public void Dispose()
    {
        try
        {
            if (_program != 0) GL.DeleteProgram(_program);
            if (_vao != 0) GL.DeleteVertexArray(_vao);
            foreach (var t in new[] { _dayA, _dayB, _night }) if (t.Id != 0) GL.DeleteTexture(t.Id);
            if (_cloudTex != 0) GL.DeleteTexture(_cloudTex);
        }
        catch { }
    }
}
