using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using NexoDock.App.Controls;
using NexoDock.Core;
using NexoDock.Core.Models;

namespace NexoDock.App.Services;

/// <summary>Valores visuais já resolvidos, interpoláveis durante a troca de tema.</summary>
public sealed record Palette(Rgba Background, Rgba Accent, Rgba Accent2, Rgba Text, Rgba Surface, Rgba Card, Rgba Border,
    double Radius, double BorderThickness, double Shadow, double ShadowSize, double Glow, double DockOpacity, double Blur, bool IsDark, IndicatorStyle Indicator)
{
    public static Palette From(ThemeDefinition t) => new(Rgba.Parse(t.Background).WithOpacity(t.BackgroundOpacity), Rgba.Parse(t.Accent), Rgba.Parse(t.AccentSecondary),
        Rgba.Parse(t.Text), Rgba.Parse(t.Surface), Rgba.Parse(t.Card), Rgba.Parse(t.BorderColor).WithOpacity(t.BorderOpacity),
        t.CornerRadius, t.BorderThickness, t.ShadowOpacity, t.ShadowSize, t.Glow, t.DockOpacity, t.Blur, t.IsDark, t.Indicator);

    public static Palette Lerp(Palette a, Palette b, double t)
    {
        double L(double x, double y) => x + (y - x) * t;
        return b with { Background = Rgba.Lerp(a.Background, b.Background, t), Accent = Rgba.Lerp(a.Accent, b.Accent, t), Accent2 = Rgba.Lerp(a.Accent2, b.Accent2, t), Text = Rgba.Lerp(a.Text, b.Text, t),
            Surface = Rgba.Lerp(a.Surface, b.Surface, t), Card = Rgba.Lerp(a.Card, b.Card, t), Border = Rgba.Lerp(a.Border, b.Border, t), Radius = L(a.Radius, b.Radius), BorderThickness = L(a.BorderThickness, b.BorderThickness),
            Shadow = L(a.Shadow, b.Shadow), ShadowSize = L(a.ShadowSize, b.ShadowSize), Glow = L(a.Glow, b.Glow), DockOpacity = L(a.DockOpacity, b.DockOpacity) };
    }
}

public sealed class ThemeService
{
    public Palette Current { get; private set; } = Palette.From(Core.Services.ThemeCatalog.BuiltIn[0]);
    public ThemeDefinition Definition { get; private set; } = Core.Services.ThemeCatalog.BuiltIn[0];
    public event Action? Changed;

    private Palette? _target;
    private DispatcherTimer? _timer;

    public void Apply(ThemeDefinition t, bool animate)
    {
        var next = Palette.From(t);
        bool sameTheme = Definition.Id == t.Id;
        Definition = t;
        if (next == (_target ?? Current)) { if (!animate) Publish(next); return; }
        _timer?.Stop();
        // Arrastar um controle deslizante deve responder na hora; a transição vale para a troca entre temas.
        if (!animate || sameTheme || Nx.Motion == AnimationLevel.Off) { _target = null; Publish(next); return; }
        var from = Current; _target = next;
        long start = Environment.TickCount64; double ms = 260 / Nx.Speed;
        _timer = new(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render, (_, _) =>
        {
            double k = Math.Min(1, (Environment.TickCount64 - start) / ms);
            if (k >= 1) { _timer!.Stop(); _target = null; Publish(next); }
            else Publish(Palette.Lerp(from, next, k * k * (3 - 2 * k)));
        }, Dispatcher.CurrentDispatcher);
    }

    private void Publish(Palette p)
    {
        Current = p;
        var r = Application.Current.Resources;
        void Set(string k, Rgba c) => r[k] = c.ToBrush();
        var ink = p.IsDark ? new Rgba(255, 255, 255, 255) : new Rgba(255, 16, 21, 31);
        Set("Nx.Surface", p.Surface); Set("Nx.Card", p.Card); Set("Nx.Text", p.Text); Set("Nx.Accent", p.Accent); Set("Nx.Accent2", p.Accent2);
        Set("Nx.OnAccent", p.Accent.ReadableOn()); Set("Nx.AccentSoft", p.Accent.WithOpacity(.18));
        Set("Nx.Muted", Rgba.Lerp(p.Text, p.Surface, .36)); Set("Nx.Hover", ink.WithOpacity(.07)); Set("Nx.Input", ink.WithOpacity(p.IsDark ? .06 : .045));
        Set("Nx.Stroke", ink.WithOpacity(.09)); Set("Nx.StrokeStrong", ink.WithOpacity(.24));
        Set("Nx.Danger", p.IsDark ? new(255, 255, 128, 128) : new(255, 190, 30, 45));
        Changed?.Invoke();
    }
}
