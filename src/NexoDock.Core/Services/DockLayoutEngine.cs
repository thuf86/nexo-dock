using NexoDock.Core.Models;

namespace NexoDock.Core.Services;

public readonly record struct Slot(double Length, bool Magnifies);
public readonly record struct RectD(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;
    public double Bottom => Y + Height;
    public bool Contains(double px, double py) => px >= X && px < Right && py >= Y && py < Bottom;
    public bool Intersects(RectD o) => X < o.Right && o.X < Right && Y < o.Bottom && o.Y < Bottom;
}

/// <summary>Resultado reutilizável entre quadros: nenhum array é alocado durante a animação.</summary>
public sealed class LayoutResult
{
    public double[] Center = [], Scale = [], BaseCenter = [];
    public int Count;
    public double Start, End, BaseLength;

    internal void Ensure(int n)
    {
        if (Center.Length < n) { Center = new double[n + 8]; Scale = new double[n + 8]; BaseCenter = new double[n + 8]; }
        Count = n;
    }
}

/// <summary>
/// Matemática da dock, sem dependência de interface. Coordenadas ao longo do eixo da dock:
/// 0 é o início da faixa em repouso.
/// </summary>
public static class DockLayoutEngine
{
    public static double Weight(double distance, double radius)
    {
        if (radius <= 0 || distance >= radius) return 0;
        var c = Math.Cos(Math.PI * distance / (2 * radius));
        return c * c;
    }

    /// <param name="cursor">Posição do ponteiro na faixa em repouso.</param>
    /// <param name="intensity">0 = repouso, 1 = ampliação completa.</param>
    /// <param name="min">Limite inferior permitido para a faixa ampliada (borda do monitor).</param>
    public static void Compute(ReadOnlySpan<Slot> slots, double spacing, double cursor, double intensity,
        double maxScale, double radius, double min, double max, LayoutResult r)
    {
        int n = slots.Length;
        r.Ensure(n);
        double pos = 0;
        for (int i = 0; i < n; i++)
        {
            r.BaseCenter[i] = pos + slots[i].Length / 2;
            pos += slots[i].Length + (i < n - 1 ? spacing : 0);
        }
        r.BaseLength = pos;

        bool active = intensity > 0.0005 && maxScale > 1.0001 && n > 0;
        double c = Math.Clamp(cursor, 0, pos);
        if (active)
        {
            // Dock quase cheia: a ampliação encolhe para caber, em vez de empurrar itens para fora da tela.
            double growth = 0;
            for (int i = 0; i < n; i++) if (slots[i].Magnifies) growth += slots[i].Length * (maxScale - 1) * intensity * Weight(Math.Abs(c - r.BaseCenter[i]), radius);
            double room = Math.Max(0, max - min - pos);
            if (growth > room) intensity *= room / growth;
        }
        double basePos = 0, magPos = 0, anchor = 0;
        bool anchored = false;
        for (int i = 0; i < n; i++)
        {
            double len = slots[i].Length;
            double s = active && slots[i].Magnifies ? 1 + (maxScale - 1) * intensity * Weight(Math.Abs(c - r.BaseCenter[i]), radius) : 1;
            r.Scale[i] = s;
            r.Center[i] = magPos + len * s / 2;
            // O ponto sob o ponteiro permanece fixo: evita que os ícones "fujam" do mouse.
            if (!anchored && c <= basePos + len) { anchor = magPos + (len <= 0 ? 0 : (c - basePos) / len) * len * s; anchored = true; }
            basePos += len; magPos += len * s;
            if (i < n - 1)
            {
                if (!anchored && c <= basePos + spacing) { anchor = magPos + (c - basePos); anchored = true; }
                basePos += spacing; magPos += spacing;
            }
        }
        double shift = active ? c - anchor : 0;
        if (magPos <= max - min)
        {
            if (shift < min) shift = min;
            else if (shift + magPos > max) shift = max - magPos;
        }
        for (int i = 0; i < n; i++) r.Center[i] += shift;
        r.Start = shift; r.End = shift + magPos;
    }

    /// <summary>Crescimento máximo da faixa, para dimensionar a janela uma única vez.</summary>
    public static double MaxGrowth(double iconSize, double spacing, double maxScale, double radius)
    {
        if (maxScale <= 1) return 0;
        double pitch = Math.Max(1, iconSize + spacing), sum = 0;
        for (double d = 0; d < radius; d += pitch) sum += Weight(d, radius) * (d == 0 ? 1 : 2);
        return Math.Ceiling(sum * iconSize * (maxScale - 1)) + 4;
    }

    /// <summary>Reduz o ícone quando os itens não cabem no monitor.</summary>
    public static double FitIconSize(double wanted, int magnifying, double fixedLength, int totalSlots, double spacing, double available)
    {
        double need = magnifying * wanted + fixedLength + Math.Max(0, totalSlots - 1) * spacing;
        if (need <= available || magnifying == 0) return wanted;
        double size = (available - fixedLength - Math.Max(0, totalSlots - 1) * spacing) / magnifying;
        return Math.Max(16, Math.Floor(size));
    }

    /// <summary>Escala adicional por resolução: 1.0 em Full HD, até 1.25 em áreas úteis muito altas.</summary>
    public static double ResolutionFactor(double monitorShortSideDip) => Math.Clamp(monitorShortSideDip / 1080.0, 0.8, 1.25);

    public static double StripStart(DockAlignment a, double monitorLength, double stripLength, double endMargin) => a switch
    {
        DockAlignment.Start => endMargin,
        DockAlignment.End => monitorLength - endMargin - stripLength,
        _ => (monitorLength - stripLength) / 2
    };

    /// <summary>Índice de inserção para uma posição ao longo do eixo.</summary>
    public static int InsertIndex(LayoutResult r, double along)
    {
        for (int i = 0; i < r.Count; i++) if (along < r.Center[i]) return i;
        return r.Count;
    }

    /// <summary>Retângulo da dock em DIPs, relativo ao monitor.</summary>
    public static RectD Place(DockSide side, double monitorW, double monitorH, double along, double length, double edge, double thickness) => side switch
    {
        DockSide.Bottom => new(along, monitorH - edge - thickness, length, thickness),
        DockSide.Top => new(along, edge, length, thickness),
        DockSide.Left => new(edge, along, thickness, length),
        _ => new(monitorW - edge - thickness, along, thickness, length)
    };
}
