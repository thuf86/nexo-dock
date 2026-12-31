using System.Globalization;

namespace NexoDock.Core;

public readonly record struct Rgba(byte A, byte R, byte G, byte B)
{
    public static bool TryParse(string? s, out Rgba c)
    {
        c = default;
        if (string.IsNullOrWhiteSpace(s)) return false;
        s = s.Trim().TrimStart('#');
        if (s.Length == 3) s = string.Concat(s.Select(ch => $"{ch}{ch}"));
        if (s.Length == 6) s = "FF" + s;
        if (s.Length != 8 || !uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v)) return false;
        c = new((byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v);
        return true;
    }

    public static Rgba Parse(string? s, Rgba fallback = default) => TryParse(s, out var c) ? c : fallback;
    public Rgba WithOpacity(double o) => this with { A = (byte)Math.Round(Math.Clamp(o, 0, 1) * 255) };

    public static Rgba Lerp(Rgba a, Rgba b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        byte L(byte x, byte y) => (byte)Math.Round(x + (y - x) * t);
        return new(L(a.A, b.A), L(a.R, b.R), L(a.G, b.G), L(a.B, b.B));
    }

    public double Luminance
    {
        get
        {
            static double F(byte v) { var c = v / 255.0; return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4); }
            return 0.2126 * F(R) + 0.7152 * F(G) + 0.0722 * F(B);
        }
    }

    /// <summary>Contraste WCAG entre duas cores opacas (1 a 21).</summary>
    public static double Contrast(Rgba a, Rgba b)
    {
        double x = a.Luminance, y = b.Luminance;
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    /// <summary>Preto ou branco, o que for mais legível sobre esta cor.</summary>
    public Rgba ReadableOn() => Contrast(this, new(255, 255, 255, 255)) >= Contrast(this, new(255, 16, 18, 22))
        ? new(255, 255, 255, 255) : new(255, 16, 18, 22);

    public override string ToString() => A == 255 ? $"#{R:X2}{G:X2}{B:X2}" : $"#{A:X2}{R:X2}{G:X2}{B:X2}";
}
