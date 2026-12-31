using System.Runtime.InteropServices;

namespace NexoDock.Platform;

/// <summary>Pixels BGRA pré-multiplicados, prontos para qualquer camada gráfica.</summary>
public sealed record IconPixels(int Width, int Height, byte[] Bgra);

public static unsafe class IconExtractor
{
    [StructLayout(LayoutKind.Sequential)] private struct BITMAPINFOHEADER { public int Size, W, H; public ushort Planes, Bits; public uint Comp, Img; public int X, Y; public uint Used, Imp; }
    [StructLayout(LayoutKind.Sequential)] private struct BITMAP { public int Type, W, H, WB; public ushort Planes, Bpp; public nint Bits; }
    [StructLayout(LayoutKind.Sequential)] private struct ICONINFO { public int Icon; public uint X, Y; public nint Mask, Color; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] private struct SHFILEINFO { public nint hIcon; public int iIcon; public uint attr; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string type; }
    [DllImport("gdi32")] private static extern int GetObject(nint h, int n, out BITMAP b);
    [DllImport("gdi32")] private static extern int GetDIBits(nint dc, nint h, uint s, uint n, byte* bits, ref BITMAPINFOHEADER bi, uint u);
    [DllImport("user32")] private static extern nint GetDC(nint h);
    [DllImport("user32")] private static extern int ReleaseDC(nint h, nint dc);
    [DllImport("user32")] private static extern bool GetIconInfo(nint h, out ICONINFO i);
    [DllImport("shell32", CharSet = CharSet.Unicode)] private static extern nint SHGetFileInfo(string p, uint a, ref SHFILEINFO i, int cb, uint f);

    /// <summary>Ícone de alta resolução de um arquivo, pasta ou item do shell (inclusive shell:AppsFolder\…).</summary>
    public static IconPixels? FromPath(string path, int size)
    {
        try
        {
            var iid = typeof(IShellItemImageFactory).GUID;
            if (ShellProps.SHCreateItemFromParsingName(path, 0, ref iid, out var o) == 0 && o is IShellItemImageFactory f)
            {
                // ICONONLY | BIGGERSIZEOK: devolve o maior disponível, sem miniaturas de documentos.
                if (f.GetImage(new POINT { X = size, Y = size }, 0x4 | 0x1, out var hbm) == 0 && hbm != 0)
                    try { if (FromBitmap(hbm) is { } px && HasContent(px)) return px; } finally { Native.DeleteObject(hbm); }
            }
        }
        catch (Exception e) when (e is COMException or InvalidCastException or EntryPointNotFoundException) { }
        if (File.Exists(path) && FromResource(path, 0, size) is { } r) return r;
        var fi = new SHFILEINFO();
        if (SHGetFileInfo(path, 0, ref fi, Marshal.SizeOf<SHFILEINFO>(), 0x100) != 0 && fi.hIcon != 0)
            try { return FromIcon(fi.hIcon); } finally { Native.DestroyIcon(fi.hIcon); }
        return null;
    }

    public static IconPixels? FromResource(string file, int index, int size)
    {
        var a = new nint[1];
        if (Native.PrivateExtractIcons(file, index, size, size, a, null, 1, 0) is 0 or uint.MaxValue || a[0] == 0) return null;
        try { return FromIcon(a[0]); } finally { Native.DestroyIcon(a[0]); }
    }

    /// <summary>Ícone da própria janela, para programas sem caminho acessível.</summary>
    public static IconPixels? FromWindow(nint hwnd)
    {
        Native.SendMessageTimeout(hwnd, 0x7F, 1, 0, 2, 100, out var h);
        if (h == 0) h = Native.GetClassLongPtr(hwnd, -14);
        if (h == 0) Native.SendMessageTimeout(hwnd, 0x7F, 2, 0, 2, 100, out h);
        return h == 0 ? null : FromIcon(h);
    }

    private static bool HasContent(IconPixels p) { for (int i = 3; i < p.Bgra.Length; i += 4) if (p.Bgra[i] != 0) return true; return false; }

    private static IconPixels? FromIcon(nint icon)
    {
        if (!GetIconInfo(icon, out var ii)) return null;
        try
        {
            if (ii.Color == 0) return null; // ícones monocromáticos antigos
            var c = FromBitmap(ii.Color);
            if (c is null) return null;
            if (!HasContent(c) && FromBitmap(ii.Mask) is { } m && m.Bgra.Length == c.Bgra.Length)
                for (int i = 0; i < c.Bgra.Length; i += 4)
                    if (m.Bgra[i] == 0) c.Bgra[i + 3] = 255; else c.Bgra[i] = c.Bgra[i + 1] = c.Bgra[i + 2] = 0;
            else Premultiply(c.Bgra);
            return c;
        }
        finally { if (ii.Color != 0) Native.DeleteObject(ii.Color); if (ii.Mask != 0) Native.DeleteObject(ii.Mask); }
    }

    private static void Premultiply(byte[] b)
    {
        // Só converte se houver algum canal maior que o alfa (ou seja, se ainda não estiver pré-multiplicado).
        bool straight = false;
        for (int i = 0; i < b.Length && !straight; i += 4) straight = b[i] > b[i + 3] || b[i + 1] > b[i + 3] || b[i + 2] > b[i + 3];
        if (!straight) return;
        for (int i = 0; i < b.Length; i += 4) { int a = b[i + 3]; b[i] = (byte)(b[i] * a / 255); b[i + 1] = (byte)(b[i + 1] * a / 255); b[i + 2] = (byte)(b[i + 2] * a / 255); }
    }

    private static IconPixels? FromBitmap(nint hbm)
    {
        if (GetObject(hbm, sizeof(BITMAP), out var bm) == 0 || bm.W is <= 0 or > 1024 || bm.H is <= 0 or > 1024) return null;
        var bi = new BITMAPINFOHEADER { Size = sizeof(BITMAPINFOHEADER), W = bm.W, H = -bm.H, Planes = 1, Bits = 32 };
        var px = new byte[bm.W * bm.H * 4]; var dc = GetDC(0);
        try { fixed (byte* p = px) if (GetDIBits(dc, hbm, 0, (uint)bm.H, p, ref bi, 0) == 0) return null; }
        finally { ReleaseDC(0, dc); }
        return new(bm.W, bm.H, px);
    }
}
