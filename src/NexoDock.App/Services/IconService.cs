using System.Collections.Concurrent;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NexoDock.App.Controls;
using NexoDock.Core;
using NexoDock.Core.Models;
using NexoDock.Core.Services;
using NexoDock.Platform;

namespace NexoDock.App.Services;

/// <summary>Carrega ícones fora da thread de interface, com cache em memória e em disco.</summary>
public sealed class IconService
{
    /// <summary>Resolução das listas; a dock pede mais quando a tela ou a ampliação exigem.</summary>
    public const int Size = 128;
    private const int Extracted = 256; private const string CacheVersion = "2-";
    private readonly ConcurrentDictionary<string, ImageSource?> _mem = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, WeakReference<ImageSource>> _idle = new(StringComparer.OrdinalIgnoreCase);
    private System.Windows.Threading.DispatcherTimer? _trim;
    private readonly Dictionary<string, List<Action<ImageSource?>>> _waiting = new(StringComparer.OrdinalIgnoreCase);
    private readonly BlockingCollection<(string key, Func<ImageSource?> load)> _queue = [];

    public IconService()
    {
        Directory.CreateDirectory(AppPaths.IconCacheDir);
        foreach (var f in Directory.EnumerateFiles(AppPaths.IconCacheDir, "*.png").Where(f => !Path.GetFileName(f).StartsWith(CacheVersion, StringComparison.Ordinal)).ToList()) try { File.Delete(f); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        // As extensões de ícone do shell exigem uma thread STA.
        var t = new Thread(() => { foreach (var (key, load) in _queue.GetConsumingEnumerable()) Run(key, load); }) { IsBackground = true, Name = "Icones", Priority = ThreadPriority.BelowNormal };
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
    }

    /// <summary>Chama <paramref name="done"/> na thread de interface; imediatamente se estiver em cache.</summary>
    public void Load(string source, Action<ImageSource?> done, int size = Size) => Request($"{size}|{source}", () => FromDiskOrShell(source, size), done);

    public void LoadWindow(nint hwnd, string key, Action<ImageSource?> done) => Request("hwnd:" + key, () => ToImage(IconExtractor.FromWindow(hwnd), Extracted), done);

    private void Request(string key, Func<ImageSource?> load, Action<ImageSource?> done)
    {
        if (_mem.TryGetValue(key, out var hit)) { done(hit); return; }
        if (_idle.TryRemove(key, out var w) && w.TryGetTarget(out var alive)) { _mem[key] = alive; done(alive); return; }
        if (_waiting.TryGetValue(key, out var l)) { l.Add(done); return; }
        _waiting[key] = [done];
        _queue.Add((key, load));
    }

    private void Run(string key, Func<ImageSource?> load)
    {
        ImageSource? img = null;
        try { img = load(); } catch (Exception e) { Log.Warn($"Ícone indisponível para {key}: {e.Message}"); }
        _mem[key] = img;
        Application.Current?.Dispatcher.BeginInvoke(() => { if (_waiting.Remove(key, out var l)) foreach (var a in l) a(img); });
    }

    public static string SourceOf(DockItem i)
    {
        if (i.IconPath.Length > 0) return i.IconPath;
        if (i.Kind == DockItemKind.StoreApp) return @"shell:AppsFolder\" + (i.AppUserModelId.Length > 0 ? i.AppUserModelId : i.Target);
        if (i.Kind is DockItemKind.Command) return FirstToken(Environment.ExpandEnvironmentVariables(i.Target));
        return Environment.ExpandEnvironmentVariables(i.Target);
    }

    public static string FirstToken(string s) => s.StartsWith('"') && s.IndexOf('"', 1) is > 0 and var e ? s[1..e] : File.Exists(s) ? s : s.Split(' ')[0];

    private static ImageSource? FromDiskOrShell(string src, int size)
    {
        if (src.Length == 0) return null;
        var ext = Path.GetExtension(src).ToLowerInvariant();
        if (ext is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif" && File.Exists(src)) return Prepare(LoadImage(src, Extracted), size);

        string stamp = "";
        try { if (File.Exists(src)) { var f = new FileInfo(src); stamp = $"|{f.Length}|{f.LastWriteTimeUtc.Ticks}"; } } catch (IOException) { }
        var file = Path.Combine(AppPaths.IconCacheDir, CacheVersion + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(src.ToLowerInvariant() + stamp + "|" + size)))[..32] + ".png");
        if (File.Exists(file))
        {
            try { return LoadImage(file); } catch (Exception e) when (e is NotSupportedException or FileFormatException or IOException) { File.Delete(file); }
        }
        int comma = src.LastIndexOf(',');
        IconPixels? px = comma > 0 && int.TryParse(src[(comma + 1)..], out var idx) && File.Exists(src[..comma]) ? IconExtractor.FromResource(src[..comma], idx, Extracted) : IconExtractor.FromPath(src, Extracted);
        var img = ToImage(px, size);
        if (img is BitmapSource b)
            try
            {
                var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(b));
                using var fs = File.Create(file + ".tmp"); enc.Save(fs); fs.Close(); File.Move(file + ".tmp", file, true);
            }
            catch (IOException) { }
        return img;
    }

    private static BitmapImage LoadImage(string f, int width = 0)
    {
        var b = new BitmapImage();
        b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreImageCache; b.DecodePixelWidth = width; b.UriSource = new Uri(f); b.EndInit(); b.Freeze();
        return b;
    }

    private static BitmapSource? ToImage(IconPixels? p, int size)
    {
        if (p is null) return null;
        var (w, h, px) = IconOptics.Reduce(p.Width, p.Height, p.Bgra, size); var (n, o) = IconOptics.Balance(w, h, px);
        var b = BitmapSource.Create(n, n, 96, 96, PixelFormats.Pbgra32, null, o, n * 4); b.Freeze();
        return b;
    }

    private static BitmapSource? Prepare(BitmapSource s, int size)
    {
        var c = new FormatConvertedBitmap(s, PixelFormats.Pbgra32, null, 0); var px = new byte[c.PixelWidth * c.PixelHeight * 4]; c.CopyPixels(px, c.PixelWidth * 4, 0);
        return ToImage(new(c.PixelWidth, c.PixelHeight, px), size);
    }

    /// <summary>
    /// Devolve a memória dos ícones que nenhuma tela usa mais, pouco depois de fechar o launcher ou as configurações.
    /// O que continua na tela é reaproveitado; o resto volta do disco quando for preciso.
    /// </summary>
    public void TrimLater()
    {
        _trim?.Stop();
        _trim = new(TimeSpan.FromSeconds(8), System.Windows.Threading.DispatcherPriority.ApplicationIdle, (_, _) =>
        {
            _trim!.Stop();
            foreach (var (k, v) in _mem) if (v is not null) { _idle[k] = new(v); _mem.TryRemove(k, out _); }
            GC.Collect(2, GCCollectionMode.Aggressive, true, true);
            foreach (var (k, v) in _idle) if (!v.TryGetTarget(out _)) _idle.TryRemove(k, out _);
        }, Application.Current.Dispatcher);
    }

    public void ClearCache()
    {
        _mem.Clear(); _idle.Clear();
        foreach (var f in Directory.EnumerateFiles(AppPaths.IconCacheDir, "*.png")) try { File.Delete(f); } catch (IOException) { }
    }

    // ---- Ícones desenhados pelo Nexo Dock ----
    public static string GlyphOf(DockItem i) => i.Glyph.Length > 0 ? i.Glyph : i.Kind switch
    {
        DockItemKind.Url => "globe", DockItemKind.Network => "network", DockItemKind.Command => "terminal", DockItemKind.Group => "folder",
        DockItemKind.Folder => "folder", DockItemKind.File => "file", DockItemKind.Recents => "history", DockItemKind.RecycleBin => "trash", DockItemKind.Search => "search", _ => "window"
    };

    public static void DrawTile(DrawingContext dc, Rect r, string glyph, Color color)
    {
        var top = Color.FromRgb(Mix(color.R, 255, .16), Mix(color.G, 255, .16), Mix(color.B, 255, .16));
        var bottom = Color.FromRgb(Mix(color.R, 0, .24), Mix(color.G, 0, .24), Mix(color.B, 0, .24));
        double k = r.Width * .235, inset = r.Width * .035; r.Inflate(-inset, -inset);
        dc.DrawRoundedRectangle(new LinearGradientBrush(top, bottom, 65), new Pen(new SolidColorBrush(Color.FromArgb(46, 255, 255, 255)), Math.Max(.6, r.Width / 60)), r, k, k);
        var ink = new Rgba(255, color.R, color.G, color.B).ReadableOn().ToBrush();
        var g = r; g.Inflate(-r.Width * .24, -r.Height * .24);
        Glyphs.Draw(dc, glyph, ink, g, 2);
        static byte Mix(byte a, byte b, double t) => (byte)(a + (b - a) * t);
    }

    private static ImageSource? _logo;
    public static ImageSource Logo => _logo ??= new BitmapImage(new Uri("pack://application:,,,/Assets/logo.png")).With(b => b.Freeze());

    /// <summary>Imagem para listas (configurações, grupos, launcher), com substituto desenhado.</summary>
    public void LoadFor(DockItem i, Action<ImageSource> done, int size = Size)
    {
        if (i.Kind == DockItemKind.Launcher && i.IconPath.Length == 0) { done(Logo); return; }
        bool drawn = i.IconPath.Length == 0 && (i.Glyph.Length > 0 || i.Kind is DockItemKind.Url or DockItemKind.Network or DockItemKind.Group or DockItemKind.Recents or DockItemKind.RecycleBin or DockItemKind.Search or DockItemKind.Widget or DockItemKind.Separator);
        if (drawn) { done(Tile(i)); return; }
        Load(SourceOf(i), s => done(s ?? Tile(i)), size);
    }

    public static ImageSource Tile(DockItem i) => Tile(i.Kind == DockItemKind.Widget ? Widgets.WidgetCatalog.Info(i.Widget).Glyph : i.Kind == DockItemKind.Separator ? "separator" : GlyphOf(i), TileColor(i));
    public static ImageSource Tile(string glyph, Color c)
    {
        var d = new DrawingGroup();
        using (var dc = d.Open()) { dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 64, 64)); DrawTile(dc, new Rect(0, 0, 64, 64), glyph, c); }
        d.Freeze(); var im = new DrawingImage(d); im.Freeze();
        return im;
    }

    public static Color TileColor(DockItem i) => Ui.Hex(i.Color, i.Kind switch
    {
        DockItemKind.Url => i.Target.StartsWith("ms-settings", StringComparison.OrdinalIgnoreCase) ? Color.FromRgb(0x64, 0x74, 0x8B) : Color.FromRgb(0x3B, 0x82, 0xF6),
        DockItemKind.Network => Color.FromRgb(0x0E, 0xA5, 0xE9), DockItemKind.Command => Color.FromRgb(0x33, 0x41, 0x55), DockItemKind.Group => Color.FromRgb(0x7C, 0x8C, 0xFF),
        DockItemKind.Recents => Color.FromRgb(0x52, 0x5E, 0x75), DockItemKind.RecycleBin => Color.FromRgb(0x47, 0x55, 0x69), DockItemKind.Search => Color.FromRgb(0x0F, 0x76, 0x6E), _ => Color.FromRgb(0x47, 0x51, 0x63)
    });
}
