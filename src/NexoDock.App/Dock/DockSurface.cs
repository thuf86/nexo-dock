using System.Diagnostics;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Media;
using NexoDock.App.Controls;
using NexoDock.App.Services;
using NexoDock.App.Widgets;
using NexoDock.Core;
using NexoDock.Core.Models;
using NexoDock.Core.Services;
using NexoDock.Platform;

namespace NexoDock.App.Dock;

public sealed record Anchor(RECT Rect, DockSide Side, RECT Monitor, double Scale);

/// <summary>Um item desenhado. A imagem só é redesenhada quando muda; mover e ampliar altera apenas a transformação (GPU).</summary>
public sealed class ItemVisual : ContainerVisual
{
    public DockItem Item; public readonly bool Pinned;
    public readonly DrawingVisual Icon = new(), Indicator = new(), Label = new();
    public readonly ScaleTransform Scale = new(1, 1); public readonly TranslateTransform Move = new(), IconMove = new(), IndicatorMove = new(), LabelMove = new();
    public ImageSource? Image; public WidgetView? Widget;
    public List<AppWindow> Windows = [];
    public double Length, Shift, Presence = 1, Bounce = -1, Pulse = -1, Activity, Pill, Glow;
    public bool Running, Active, Removing, Dirty = true, IndicatorDirty = true;
    public long LaunchedAt;
    public string IconKey = "";

    public ItemVisual(DockItem i, bool pinned)
    {
        Item = i; Pinned = pinned;
        Icon.Transform = new TransformGroup { Children = { Scale, IconMove } }; Indicator.Transform = IndicatorMove; Label.Transform = LabelMove; Transform = Move;
        RenderOptions.SetBitmapScalingMode(Icon, BitmapScalingMode.HighQuality);
        Children.Add(Indicator); Children.Add(Label); Children.Add(Icon);
    }
    public bool Magnifies => Item.Kind is not (DockItemKind.Separator or DockItemKind.Widget);
}

public sealed class DockSurface : FrameworkElement
{
    private const double LabelRoom = 36;
    private static bool Highlights => Nx.Theme.Current.Indicator == IndicatorStyle.Highlight;
    private static double IndicatorArea => Nx.Theme.Current.Indicator is IndicatorStyle.Highlight or IndicatorStyle.None ? 0 : 7;
    /// <summary>Quanto o destaque passa do ícone, sem encostar no vizinho nem na borda da dock.</summary>
    private double Halo => Math.Max(2, Math.Min(Icon * .1, Math.Min(Spacing / 2 - .5, Pad - 2)));
    private readonly DockWindow _w;
    private readonly ContainerVisual _root = new(); private readonly DrawingVisual _back = new(); private readonly ContainerVisual _items = new(); private readonly DrawingVisual _focus = new(); private Rect _focusRect = Rect.Empty;
    private readonly TranslateTransform _slideMove = new();
    private readonly List<ItemVisual> _list = [];
    private readonly LayoutResult _r = new();
    private Slot[] _slots = [];
    private bool _running; private long _last; private double _intensity, _cursor, _targetCursor, _slide, _slideTarget; private bool _hover;
    private double _lastStart = double.NaN, _lastEnd; private bool _backDirty = true;
    private int _hot = -1, _keyIndex = -1;

    public DockSurface(DockWindow w)
    {
        _w = w; Focusable = true; FocusVisualStyle = null; ClipToBounds = true;
        _root.Transform = _slideMove; _root.Children.Add(_back); _root.Children.Add(_items); _root.Children.Add(_focus); AddVisualChild(_root);
        System.Windows.Automation.AutomationProperties.SetName(this, "Nexo Dock");
        Loaded += (_, _) => Wake(); Unloaded += (_, _) => Sleep();
    }
    protected override int VisualChildrenCount => 1;
    protected override Visual GetVisualChild(int i) => _root;
    protected override HitTestResult? HitTestCore(PointHitTestParameters p) => new PointHitTestResult(this, p.HitPoint);

    // ---- Medidas (DIPs) ----
    public DockSide Side { get; private set; }
    public double Icon { get; private set; } = 48;
    public double Spacing { get; private set; } = 8;
    public double Pad { get; private set; } = 9;
    public double Thickness => Icon + Pad * 2 + IndicatorArea + (Density == DockDensity.Expanded ? 17 : 0);
    public double Strip { get; private set; }
    public double PadAlong => Pad + 3;
    public DockDensity Density { get; private set; }
    public double Mag { get; private set; } = 1;
    public double Radius { get; private set; } = 130;
    /// <summary>Início da faixa de ícones, início e fim do fundo, em coordenadas da janela ao longo do eixo.</summary>
    public double Origin, BackMin, BackMax; public double Edge;
    public bool Horizontal => Side is DockSide.Bottom or DockSide.Top;
    public bool Animating => _running;
    public double SlideValue => _slide;
    public IReadOnlyList<ItemVisual> Visuals => _list;
    public double Overflow => Icon * (Mag - 1) + 10;

    private double Base => Pad + IndicatorArea + (Density == DockDensity.Expanded ? 17 : 0);
    private double LengthOf(ItemVisual v) => v.Item.Kind switch
    {
        DockItemKind.Separator => 9,
        DockItemKind.Widget => v.Widget?.Measure(Icon, Horizontal) ?? Icon,
        _ => Density == DockDensity.Expanded && Horizontal ? Icon + LabelRoom : Icon
    };

    public void Configure(LayoutSettings l, double available, double monitorShort)
    {
        bool redraw = false;
        Side = l.Side; if (Density != l.Density) { Density = l.Density; redraw = true; }
        double k = Density == DockDensity.Compact ? .74 : 1, res = l.AdaptToResolution ? DockLayoutEngine.ResolutionFactor(monitorShort) : 1;
        Spacing = l.Spacing * k; Pad = l.Padding * (Density == DockDensity.Compact ? .7 : 1);
        double wanted = Math.Round(l.IconSize * k * res);
        double old = Icon; Icon = wanted;
        // O comprimento dos widgets depende do tamanho do ícone; por isso a redução é refeita até tudo caber.
        int mags = _list.Count(v => v.Magnifies), others = _list.Count - mags;
        for (int pass = 0; pass < 8; pass++)
        {
            double fixedLen = _list.Where(v => !v.Magnifies).Sum(LengthOf) + PadAlong * 2 + (Density == DockDensity.Expanded && Horizontal ? LabelRoom * mags : 0);
            double fit = DockLayoutEngine.FitIconSize(Icon, mags, fixedLen, _list.Count, Spacing, available);
            if (fit >= Icon) break;
            Icon = others == 0 ? fit : Math.Max(fit, Icon - 4); // desce em passos: os widgets também encolhem
        }
        Mag = Nx.Motion == AnimationLevel.Off || Density == DockDensity.Expanded && !Horizontal ? 1 : 1 + (l.Magnification - 1) * (Nx.Motion == AnimationLevel.Soft ? .6 : 1);
        Radius = (Icon + Spacing) * l.MagnificationRange;
        if (old != Icon || redraw) foreach (var v in _list) v.Dirty = v.IndicatorDirty = true;
        foreach (var v in _list) LoadIcon(v); // outra tela ou ampliação pode pedir mais resolução
        MeasureStrip();
    }

    public void MeasureStrip()
    {
        if (_slots.Length != _list.Count) _slots = new Slot[_list.Count];
        for (int i = 0; i < _list.Count; i++) { var v = _list[i]; v.Length = LengthOf(v); _slots[i] = new(v.Length * v.Presence, v.Magnifies); }
        Strip = _list.Sum(v => v.Length) + Math.Max(0, _list.Count - 1) * Spacing;
    }

    public void InvalidateAll() { foreach (var v in _list) v.Dirty = v.IndicatorDirty = true; _backDirty = true; Wake(); }
    public void InvalidateBack() { _backDirty = true; foreach (var v in _list) { v.IndicatorDirty = true; if (v.Item.Kind is DockItemKind.Widget or DockItemKind.Separator || Density == DockDensity.Expanded) v.Dirty = true; } Wake(); }

    // ---- Conteúdo ----
    public void SetItems(IReadOnlyList<(DockItem item, bool pinned, List<AppWindow> windows)> items)
    {
        var old = _list.ToList(); bool first = old.Count == 0; bool still = Nx.Motion == AnimationLevel.Off;
        var before = new Dictionary<ItemVisual, double>(); for (int i = 0; i < _list.Count && i < _r.Count; i++) before[_list[i]] = Origin + _r.Center[i];
        var next = new List<ItemVisual>();
        foreach (var (item, pinned, windows) in items)
        {
            var v = old.FirstOrDefault(o => o.Item.Id == item.Id && o.Pinned == pinned);
            if (v is null) { v = new(item, pinned) { Presence = first || still ? 1 : 0.01 }; _items.Children.Add(v); if (item.Kind == DockItemKind.Widget) v.Widget = new(item); }
            else { old.Remove(v); if (v.Item != item) { v.Item = item; v.Dirty = true; } }
            v.Removing = false;
            bool run = windows.Count > 0, act = windows.Any(w => w.Handle == Nx.Tracker.ActiveApp && !Native.IsIconic(w.Handle));
            if (run != v.Running || act != v.Active || windows.Count != v.Windows.Count) v.IndicatorDirty = true;
            if (run && v.LaunchedAt > 0) { v.LaunchedAt = 0; }
            v.Running = run; v.Active = act; v.Windows = windows;
            LoadIcon(v); next.Add(v);
        }
        foreach (var gone in old) _items.Children.Remove(gone);
        bool changed = !next.SequenceEqual(_list);
        _list.Clear(); _list.AddRange(next);
        if (changed) _pendingFrom = still ? null : before;
        MeasureStrip();
        Wake();
    }
    private Dictionary<ItemVisual, double>? _pendingFrom;

    private int IconPixels => IconOptics.SourceSize(Icon * Mag * _w.ScaleFactor);
    private string KeyOf(ItemVisual v) => $"{IconPixels}|{v.Item.Kind}|{v.Item.IconPath}|{v.Item.Target}|{v.Item.AppUserModelId}|{v.Item.Glyph}|{v.Item.Color}|{(v.Item.Kind == DockItemKind.Group ? string.Join(',', v.Item.Children.Take(4).Select(c => c.Id + c.IconPath + c.Glyph)) : "")}|{v.Item.Name}|{(v.Item.Kind == DockItemKind.RecycleBin ? RecycleState.Full : false)}";
    private void LoadIcon(ItemVisual v)
    {
        var k = KeyOf(v); if (v.IconKey == k) return;
        v.IconKey = k; v.Dirty = true;
        if (v.Item.Kind is DockItemKind.Separator or DockItemKind.Widget) return;
        void Done(ImageSource s) { if (v.IconKey == k) { v.Image = s; v.Dirty = true; Wake(); } }
        if (v.Item.Kind == DockItemKind.RecycleBin && v.Item.IconPath.Length == 0) { Done(IconService.Tile(RecycleState.Full ? "trash" : "trashempty", RecycleState.Full && v.Item.Color.Length == 0 ? Color.FromRgb(0x6B, 0x7C, 0x96) : IconService.TileColor(v.Item))); return; }
        if (!v.Pinned && v.Windows.Count > 0) { var w = v.Windows[0]; Nx.Icons.LoadFor(v.Item, s => { if (s is DrawingImage) Nx.Icons.LoadWindow(w.Handle, w.AppKey + w.ProcessId, x => Done(x ?? s)); else Done(s); }, IconPixels); return; }
        Nx.Icons.LoadFor(v.Item, Done, IconPixels);
    }

    public void RefreshRecycle() { foreach (var v in _list.Where(v => v.Item.Kind == DockItemKind.RecycleBin)) LoadIcon(v); Wake(); }
    public void RefreshWidgets()
    {
        bool size = false, any = false;
        foreach (var v in _list) if (v.Widget is { } w && w.Update()) { any = v.Dirty = true; if (Math.Abs(w.Measure(Icon, Horizontal) - v.Length) > .5) size = true; }
        if (size) _w.Relayout(); if (any) Wake();
    }

    // ---- Laço de animação: só fica inscrito enquanto há movimento ----
    public void Wake()
    {
        if (_running || !IsLoaded) return;
        _running = true; _last = Stopwatch.GetTimestamp(); CompositionTarget.Rendering += OnFrame;
    }
    private void Sleep() { if (!_running) return; _running = false; CompositionTarget.Rendering -= OnFrame; }

    public static readonly FrameStats Stats = new();
    private TimeSpan _lastRender;
    private void OnFrame(object? s, EventArgs e)
    {
        if (e is RenderingEventArgs a) { if (a.RenderingTime == _lastRender) return; _lastRender = a.RenderingTime; }
        long now = Stopwatch.GetTimestamp(); double raw = (now - _last) / (double)Stopwatch.Frequency, dt = Math.Clamp(raw, 0, .05); _last = now;
        bool more = Frame(dt);
        Stats.Add(raw, Stopwatch.GetElapsedTime(now).TotalMilliseconds);
        if (!more) Sleep();
    }

    private static double Approach(double v, double to, double dt, double rate, double eps, ref bool more)
    {
        if (Math.Abs(to - v) <= eps) return to;
        if (Nx.Motion == AnimationLevel.Off) return to;
        more = true; return v + (to - v) * (1 - Math.Exp(-dt * rate));
    }

    private bool Frame(double dt)
    {
        bool more = false; double sp = Nx.Speed;
        double oldSlide = _slide;
        _slide = Approach(_slide, _slideTarget, dt, 13 * sp, .004, ref more);
        if (_slide != oldSlide || _slide is 0 or 1) { double d = (Edge + Thickness + 24) * _slide; (_slideMove.X, _slideMove.Y) = Side switch { DockSide.Bottom => (0.0, d), DockSide.Top => (0, -d), DockSide.Left => (-d, 0), _ => (d, 0) }; }
        _root.Opacity = Nx.Theme.Current.DockOpacity * (1 - _slide * _slide);
        if (_slide != oldSlide) _w.OnSlide(_slide, _slideTarget);

        _intensity = Approach(_intensity, (_hover || _keyIndex >= 0) && _drag is null && _externalAt is null ? 1 : 0, dt, 15 * sp, .003, ref more);
        _cursor = _intensity < .02 ? _targetCursor : Approach(_cursor, _targetCursor, dt, 38 * sp, .2, ref more);

        for (int i = 0; i < _list.Count; i++)
        {
            var v = _list[i]; v.Presence = Approach(v.Presence, 1, dt, 14 * sp, .004, ref more); _slots[i] = new(v.Length * v.Presence, v.Magnifies);
        }
        DockLayoutEngine.Compute(_slots, Spacing, _cursor - Origin, _intensity, Mag, Radius, BackMin + PadAlong - Origin, BackMax - PadAlong - Origin, _r);

        if (_pendingFrom is { } from)
        {
            for (int i = 0; i < _list.Count; i++) if (from.TryGetValue(_list[i], out var was)) _list[i].Shift += was - (Origin + _r.Center[i]);
            _pendingFrom = null;
        }
        for (int i = 0; i < _list.Count; i++) if (UpdateItem(i, dt, sp)) more = true;

        DrawFocus();
        double min = Origin + _r.Start - PadAlong, max = Origin + _r.End + PadAlong;
        if (_w.Fill) { min = BackMin; max = BackMax; }
        else if (_w.MinLength > max - min) { double g = (_w.MinLength - (max - min)) / 2; min -= g; max += g; }
        if (_backDirty || Math.Abs(min - _lastStart) > .05 || Math.Abs(max - _lastEnd) > .05) { DrawBack(min, max); _lastStart = min; _lastEnd = max; _backDirty = false; _w.OnBackground(BackRect); }
        return more;
    }

    /// <summary>Anel visível no item selecionado pelo teclado.</summary>
    private void DrawFocus()
    {
        var q = Rect.Empty;
        if (_keyIndex >= 0 && _keyIndex < _list.Count)
        {
            var v = _list[_keyIndex]; double along = v.Magnifies ? Icon * _r.Scale[_keyIndex] : v.Length, across = Icon * _r.Scale[_keyIndex], c = Origin + _r.Center[_keyIndex];
            q = Map(c - along / 2, c + along / 2, Base, Base + across); double g = Highlights ? Halo + 2 : 3; q.Inflate(g, g);
        }
        if (q == _focusRect) return;
        _focusRect = q; using var dc = _focus.RenderOpen(); if (q.IsEmpty) return;
        double k = Math.Min(q.Width, q.Height) * .24; dc.DrawRoundedRectangle(null, new Pen((Highlights ? Nx.Theme.Current.Text : Nx.Theme.Current.Accent).ToBrush(), 2), q, k, k);
    }

    public Rect BackRect => Map(_lastStart, _lastEnd, 0, Thickness);
    /// <summary>Converte coordenadas (ao longo, distância da borda da dock) para a janela.</summary>
    private Rect Map(double a0, double a1, double c0, double c1)
    {
        double w = ActualWidth, h = ActualHeight, l = Math.Max(0, a1 - a0), t = Math.Max(0, c1 - c0);
        return Side switch { DockSide.Bottom => new(a0, h - Edge - c1, l, t), DockSide.Top => new(a0, Edge + c0, l, t), DockSide.Left => new(Edge + c0, a0, t, l), _ => new(w - Edge - c1, a0, t, l) };
    }
    private double Along(Point p) => Horizontal ? p.X : p.Y;
    private double Across(Point p) => Side switch { DockSide.Bottom => ActualHeight - Edge - p.Y, DockSide.Top => p.Y - Edge, DockSide.Left => p.X - Edge, _ => ActualWidth - Edge - p.X };

    private bool UpdateItem(int i, double dt, double sp)
    {
        var v = _list[i]; bool more = false;
        if (v.Dirty) { v.Dirty = false; DrawItem(v); }
        v.Shift = Approach(v.Shift, 0, dt, 14 * sp, .3, ref more);
        if (v.Bounce >= 0)
        {
            v.Bounce += dt * 1.55 * sp; more = true;
            // Salta até a janela aparecer, com limite de tempo; termina sempre no chão.
            if (v.Bounce >= 1) v.Bounce = v.LaunchedAt > 0 && Environment.TickCount64 - v.LaunchedAt < 4500 ? 0 : -1;
        }
        if (v.Pulse >= 0) { v.Pulse += dt * 2.2 * sp; more = true; if (v.Pulse >= 1) v.Pulse = -1; }
        v.Glow = Approach(v.Glow, i == _hot || i == _keyIndex || v == _dropGroup ? 1 : 0, dt, 16 * sp, .01, ref more);

        double s = _r.Scale[i] * v.Presence, center = Origin + _r.Center[i] + v.Shift, size = Icon * s, across = Base + size / 2;
        if (v.Bounce >= 0) across += Math.Sin(Math.PI * v.Bounce) * Icon * (Nx.Motion == AnimationLevel.Dynamic ? .34 : .24);
        if (v.Pulse >= 0) s *= 1 + Math.Sin(Math.PI * v.Pulse) * (Nx.Settings.Animation.LaunchEffect == LaunchEffect.Zoom ? .34 : .14);
        if (v == _dropGroup) s *= 1 + .14 * v.Glow;
        v.Opacity = v.Presence;
        if (v == _drag) { center = Along(_dragPoint); across = Across(_dragPoint); v.Opacity = _dragOut ? .45 : .92; s = 1.08; }

        var c = Map(center, center, across, across);
        double px = c.X, py = c.Y; // ponto central
        bool still = !more && _intensity == 0 && v.Shift == 0 && v != _drag;
        if (still) { double f = _w.ScaleFactor; px = Math.Round(px * f) / f; py = Math.Round(py * f) / f; }
        v.Move.X = 0; v.Scale.ScaleX = v.Scale.ScaleY = s; v.IconMove.X = px; v.IconMove.Y = py;

        bool anim = Nx.Settings.Animation.AnimateIndicators;
        double pill = v.Running ? v.Active ? 1 : 0.35 : 0, act = v.Running ? 1 : 0; double p0 = v.Pill, a0 = v.Activity;
        v.Pill = anim ? Approach(v.Pill, pill, dt, 13 * sp, .01, ref more) : pill; v.Activity = anim ? Approach(v.Activity, act, dt, 13 * sp, .01, ref more) : act;
        if (v.IndicatorDirty || p0 != v.Pill || a0 != v.Activity) { v.IndicatorDirty = false; v.Indicator.Transform = Highlights ? v.Icon.Transform : v.IndicatorMove; DrawIndicator(v); }
        var ip = Map(Origin + _r.Center[i] + v.Shift, Origin + _r.Center[i] + v.Shift, IndicatorArea / 2 + 1.5, IndicatorArea / 2 + 1.5);
        v.IndicatorMove.X = ip.X; v.IndicatorMove.Y = ip.Y;
        if (Density == DockDensity.Expanded) { var lp = Map(center, center, IndicatorArea + 10, IndicatorArea + 10); v.LabelMove.X = Horizontal ? lp.X : px; v.LabelMove.Y = Horizontal ? lp.Y : py + Icon / 2 + 3; }
        return more;
    }

    // ---- Desenho ----
    private void DrawItem(ItemVisual v)
    {
        double S = Icon, h = S / 2; var r = new Rect(-h, -h, S, S); var p = Nx.Theme.Current;
        using (var dc = v.Icon.RenderOpen())
        {
            if (v.Item.Kind == DockItemKind.Separator)
            {
                var b = p.Text.WithOpacity(.22).ToBrush();
                if (Horizontal) dc.DrawRoundedRectangle(b, null, new Rect(-.75, -S * .32, 1.5, S * .64), .75, .75); else dc.DrawRoundedRectangle(b, null, new Rect(-S * .32, -.75, S * .64, 1.5), .75, .75);
            }
            else if (v.Widget is { } w) w.Draw(dc, v.Length, S, Horizontal, p, _w.ScaleFactor);
            else if (v.Item.Kind == DockItemKind.Group && v.Item.IconPath.Length == 0 && v.Item.Glyph.Length == 0 && v.Item.Children.Count > 0) DrawGroup(dc, v, r);
            else if (v.Image is { } img)
            {
                double iw = img.Width, ih = img.Height, k = S / Math.Max(iw, ih); dc.DrawImage(img, new Rect(-iw * k / 2, -ih * k / 2, iw * k, ih * k));
            }
            if (v.Item.RunAsAdmin && v.Magnifies) { double z = S * .34; Glyphs.Draw(dc, "shield", p.Accent.ToBrush(), new Rect(h - z, h - z, z, z), 3); }
        }
        using var lc = v.Label.RenderOpen();
        if (Density == DockDensity.Expanded && v.Magnifies)
        {
            var t = Text(v.Item.Name, 10.5, p.Text.ToBrush(), FontWeights.Medium, _w.ScaleFactor); t.MaxTextWidth = Horizontal ? Icon + LabelRoom + 2 : Icon + Pad * 2; t.MaxLineCount = 1; t.Trimming = TextTrimming.CharacterEllipsis; t.TextAlignment = TextAlignment.Center;
            lc.DrawText(t, new Point(-t.MaxTextWidth / 2, Horizontal ? -t.Height / 2 : 0));
        }
    }

    private void DrawGroup(DrawingContext dc, ItemVisual v, Rect r)
    {
        var c = IconService.TileColor(v.Item); double k = r.Width * .235;
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(72, c.R, c.G, c.B)), new Pen(new SolidColorBrush(Color.FromArgb(150, c.R, c.G, c.B)), 1.2), new Rect(r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2), k, k);
        double cell = r.Width * .34, gap = r.Width * .07, o = (r.Width - cell * 2 - gap) / 2; int n = 0; string key = v.IconKey;
        foreach (var ch in v.Item.Children.Take(4))
        {
            var q = new Rect(r.X + o + n % 2 * (cell + gap), r.Y + o + n / 2 * (cell + gap), cell, cell); n++;
            ImageSource? got = null; bool sync = true;
            Nx.Icons.LoadFor(ch, s => { got = s; if (!sync && v.IconKey == key) { v.Dirty = true; Wake(); } }); sync = false;
            if (got is not null) dc.DrawImage(got, q);
        }
    }

    public static FormattedText Text(string s, double size, Brush b, FontWeight w, double dpi) => new(s, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface((FontFamily)Application.Current.FindResource("Nx.Font"), FontStyles.Normal, w, FontStretches.Normal), size, b, dpi);

    private void DrawIndicator(ItemVisual v)
    {
        using var dc = v.Indicator.RenderOpen(); var p = Nx.Theme.Current;
        if (v.Activity < .02 || p.Indicator == IndicatorStyle.None) return;
        var b = Rgba.Lerp(p.Text.WithOpacity(.62), p.Accent, Math.Clamp((v.Pill - .35) / .65, 0, 1)); var br = b.WithOpacity(b.A / 255.0 * v.Activity).ToBrush();
        if (p.Indicator == IndicatorStyle.Highlight) { DrawHighlight(dc, v, p); return; }
        void Bar(double len, double t) { var r = Horizontal ? new Rect(-len / 2, -t / 2, len, t) : new Rect(-t / 2, -len / 2, t, len); dc.DrawRoundedRectangle(br, null, r, t / 2, t / 2); }
        switch (p.Indicator)
        {
            case IndicatorStyle.Line: Bar(Icon * (.3 + .6 * v.Pill) * v.Activity, 2.5); break;
            case IndicatorStyle.Pill: Bar(4 + (Icon * .42 - 4) * Math.Clamp((v.Pill - .35) / .65, 0, 1), 4); break;
            case IndicatorStyle.Glow:
                for (int g = 3; g >= 1; g--) { var c = b.WithOpacity(.16 * v.Activity).ToBrush(); double l = Icon * .3 * (.5 + v.Pill) + g * 5, t = 3 + g * 3.0; dc.DrawRoundedRectangle(c, null, Horizontal ? new Rect(-l / 2, -t / 2, l, t) : new Rect(-t / 2, -l / 2, t, l), t / 2, t / 2); }
                Bar(Icon * .3 * (.5 + v.Pill), 3); break;
            default:
                int n = Math.Clamp(v.Windows.Count, 1, 3); double d = 4, step = 7;
                for (int i = 0; i < n; i++) { double o = (i - (n - 1) / 2.0) * step; dc.DrawEllipse(br, null, Horizontal ? new Point(o, 0) : new Point(0, o), d / 2 * v.Activity, d / 2 * v.Activity); }
                break;
        }
    }

    /// <summary>Moldura na cor de destaque em volta do ícone aberto, mais forte no que está em uso. Acompanha o ícone ao ampliar e saltar.</summary>
    private void DrawHighlight(DrawingContext dc, ItemVisual v, Palette p)
    {
        double use = Math.Clamp((v.Pill - .35) / .65, 0, 1), e = Halo * (.5 + .5 * v.Activity), side = Icon + e * 2, k = side * .25, line = 1.25 + .75 * use;
        Rgba Tone(double a) => p.Accent.WithOpacity(a * v.Activity);
        var r = new Rect(-side / 2, -side / 2, side, side);
        if (use > .02) { var q = r; q.Inflate(1.5, 1.5); dc.DrawRoundedRectangle(null, new Pen(Tone(.22 * use).ToBrush(), 3), q, k + 1.5, k + 1.5); }
        r.Inflate(-line / 2, -line / 2);
        dc.DrawRoundedRectangle(new LinearGradientBrush(Tone(.30 + .25 * use).ToColor(), Tone(.14 + .20 * use).ToColor(), 90), new Pen(Tone(.55 + .45 * use).ToBrush(), line), r, k - line / 2, k - line / 2);
    }

    private void DrawBack(double min, double max)
    {
        var p = Nx.Theme.Current; var r = Map(min, max, 0, Thickness); double k = Math.Min(p.Radius, Math.Min(r.Width, r.Height) / 2);
        using var dc = _back.RenderOpen();
        // Quase invisível: mantém o ponteiro na dock até a borda da tela (lei de Fitts).
        dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)), null, Map(min, max, -Edge, Thickness));
        var frame = Nx.Settings.ActiveProfile.Frame; if (r.Width < 1 || r.Height < 1 || frame == DockFrame.IconsOnly) return;
        var hole = new RectangleGeometry(r, k, k);
        if (p.Shadow > .01 && p.ShadowSize > .5)
        {
            // Camadas translúcidas em vez de DropShadowEffect, que forçaria renderização por software na janela em camadas.
            var clip = Geometry.Combine(new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight)), hole, GeometryCombineMode.Exclude, null); dc.PushClip(clip);
            int n = 8; for (int i = n; i >= 1; i--) { double g = p.ShadowSize * i / n; var q = r; q.Inflate(g, g); q.Offset(0, p.ShadowSize * .18); double a = p.Shadow * .36 * Math.Pow(1 - (i - 1.0) / n, 1.6); dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb((byte)(a * 255), 0, 0, 0)), null, q, k + g, k + g); }
            dc.Pop();
        }
        if (p.Glow > .01 && frame == DockFrame.Full)
            for (int i = 6; i >= 1; i--) { var q = r; q.Inflate(i * 1.1, i * 1.1); dc.DrawRoundedRectangle(null, new Pen(new LinearGradientBrush(p.Accent.WithOpacity(p.Glow * .13).ToColor(), p.Accent2.WithOpacity(p.Glow * .13).ToColor(), Horizontal ? 0 : 90), i * 2), q, k + i, k + i); }
        dc.DrawRoundedRectangle(p.Background.ToBrush(), null, r, k, k);
        if (p.Blur > 0)
        { // reflexo sutil que dá volume ao vidro
            dc.DrawRoundedRectangle(new LinearGradientBrush(Color.FromArgb(34, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90), null, r, k, k);
        }
        if (p.BorderThickness > .05 && frame == DockFrame.Full)
        {
            var q = r; q.Inflate(-p.BorderThickness / 2, -p.BorderThickness / 2); var kk = Math.Max(0, k - p.BorderThickness / 2);
            Brush b = p.Glow > .01 ? new LinearGradientBrush(p.Border.ToColor(), p.Accent2.WithOpacity(p.Border.A / 255.0).ToColor(), Horizontal ? 0 : 90) : p.Border.ToBrush();
            dc.DrawRoundedRectangle(null, new Pen(b, p.BorderThickness), q, kk, kk);
        }
    }

    // ---- Interação ----
    public int IndexAt(Point p)
    {
        double a = Along(p) - Origin, c = Across(p);
        if (c < -Edge - 2) return -1;
        for (int i = 0; i < _list.Count && i < _r.Count; i++)
        {
            double half = _list[i].Length * _r.Scale[i] / 2;
            if (Math.Abs(a - _r.Center[i]) <= half + Spacing / 2) return c <= Math.Max(Thickness, Base + Icon * _r.Scale[i]) ? i : -1;
        }
        return -1;
    }
    public bool Inside(Point p)
    {
        double a = Along(p), c = Across(p);
        return a >= _lastStart && a <= _lastEnd && c >= -Edge - 1 && c <= Thickness || IndexAt(p) >= 0;
    }

    public Rect ItemRect(int i)
    {
        double half = _list[i].Length * _r.Scale[i] / 2, c = Origin + _r.Center[i];
        return Map(c - half, c + half, 0, Math.Max(Thickness, Base + Icon * _r.Scale[i]));
    }
    public int IndexOf(string id) => _list.FindIndex(v => v.Item.Id == id);

    private ItemVisual? _press, _drag, _dropGroup; private Point _pressPoint, _dragPoint; private bool _dragOut; private double? _externalAt;

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var p = e.GetPosition(this);
        if (_press is not null && e.LeftButton == MouseButtonState.Pressed)
        {
            if (_drag is null && (p - _pressPoint).Length > 7 && _press.Item.Id.Length > 0) { _drag = _press; _w.OnDragStart(); _items.Children.Remove(_drag); _items.Children.Add(_drag); }
            if (_drag is not null) { DragTo(p); return; }
        }
        bool inside = Inside(p);
        if (inside) { _targetCursor = Along(p); }
        SetHover(inside); SetHot(inside ? IndexAt(p) : -1);
        Wake();
    }
    protected override void OnMouseLeave(MouseEventArgs e) { SetHover(false); SetHot(-1); Wake(); }
    private void SetHover(bool h) { if (_hover == h) return; _hover = h; if (h) { _keyIndex = -1; } _w.OnPointer(h); }
    private void SetHot(int i) { if (_hot == i) return; _hot = i; _w.OnHot(i < 0 || i >= _list.Count || _drag is not null ? null : _list[i]); }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        var p = e.GetPosition(this); int i = IndexAt(p); if (i < 0) return;
        _press = _list[i]; _pressPoint = p; CaptureMouse(); e.Handled = true;
    }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        var pr = _press; var dr = _drag;
        _press = _drag = null; // antes de soltar a captura: OnLostMouseCapture cancelaria o arraste
        ReleaseMouseCapture(); e.Handled = true;
        if (dr is not null) { EndDrag(dr); return; }
        if (pr is not null && IndexAt(e.GetPosition(this)) is >= 0 and var i && _list[i] == pr) _w.Click(pr, Keyboard.Modifiers);
    }
    protected override void OnLostMouseCapture(MouseEventArgs e) { if (_drag is { } d) { _dragOut = false; _dropGroup = null; EndDrag(d, cancel: true); } _press = null; }
    protected override void OnMouseDown(MouseButtonEventArgs e) { if (e.ChangedButton == MouseButton.Middle && IndexAt(e.GetPosition(this)) is >= 0 and var i) _w.MiddleClick(_list[i]); }
    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e) { int i = IndexAt(e.GetPosition(this)); e.Handled = true; if (i >= 0 || Inside(e.GetPosition(this))) _w.ShowMenu(i >= 0 ? _list[i] : null); }
    protected override void OnMouseWheel(MouseWheelEventArgs e) { int i = IndexAt(e.GetPosition(this)); if (i >= 0) _w.Wheel(_list[i], e.Delta); }

    private void DragTo(Point p)
    {
        _dragPoint = p; var d = _drag!; double a = Along(p) - Origin, c = Across(p);
        _dragOut = d.Pinned && c > Thickness + Icon * .75;
        _dropGroup = null;
        if (!_dragOut)
        {
            int over = -1; for (int i = 0; i < _list.Count; i++) if (_list[i] != d && Math.Abs(a - _r.Center[i]) < _list[i].Length * .3) over = i;
            if (over >= 0 && _list[over] is { Item.Kind: DockItemKind.Group, Pinned: true } g && d.Item.IsLaunchable) _dropGroup = g;
            else
            {
                int cur = _list.IndexOf(d), to = cur;
                while (to > 0 && a < _r.Center[to - 1]) to--;
                while (to < _list.Count - 1 && a > _r.Center[to + 1]) to++;
                if (to != cur)
                {
                    var from = new Dictionary<ItemVisual, double>(); for (int i = 0; i < _list.Count; i++) if (_list[i] != d) from[_list[i]] = Origin + _r.Center[i];
                    _list.RemoveAt(cur); _list.Insert(to, d); MeasureStrip(); if (Nx.Motion != AnimationLevel.Off) _pendingFrom = from;
                }
            }
        }
        _w.OnDragHint(_dragOut ? "Solte para remover" : _dropGroup is not null ? $"Adicionar a {_dropGroup.Item.Name}" : null, _drag!);
        Wake();
    }

    private void EndDrag(ItemVisual d, bool cancel = false)
    {
        bool remove = _dragOut; var group = _dropGroup; _drag = null; _dragOut = false; _dropGroup = null;
        d.Shift = Along(_dragPoint) - (Origin + _r.Center[Math.Max(0, _list.IndexOf(d))]);
        _w.OnDragEnd(d, cancel ? null : _list.Select(v => (v.Item, v.Pinned || v == d)).ToList(), remove && !cancel, cancel ? null : group);
        Wake();
    }

    // ---- Soltar vindo de fora ----
    public (int pinnedIndex, ItemVisual? over) DropTarget(Point p)
    {
        double a = Along(p) - Origin; int idx = DockLayoutEngine.InsertIndex(_r, a); ItemVisual? over = null;
        for (int i = 0; i < _list.Count; i++) if (Math.Abs(a - _r.Center[i]) < _list[i].Length * .3) over = _list[i];
        return (_list.Take(idx).Count(v => v.Pinned), over);
    }
    public void ExternalDrag(Point? p, ItemVisual? group)
    {
        _externalAt = p is { } q ? Along(q) : null;
        if (_dropGroup != group || p is null) { _dropGroup = group; }
        Wake();
    }

    // ---- Efeitos e teclado ----
    public void PlayLaunch(string id, bool expectWindow)
    {
        if (Nx.Motion == AnimationLevel.Off || _list.FirstOrDefault(v => v.Item.Id == id) is not { } v) return;
        switch (Nx.Settings.Animation.LaunchEffect)
        {
            case LaunchEffect.Bounce: v.Bounce = 0; v.LaunchedAt = expectWindow ? Environment.TickCount64 : 0; break;
            case LaunchEffect.Pulse or LaunchEffect.Zoom: v.Pulse = 0; break;
        }
        Wake();
    }
    /// <summary>Move um ponteiro virtual pela dock, para medir a fluidez sem intervenção.</summary>
    public async Task SimulateSweepAsync(int ms)
    {
        long t0 = Environment.TickCount64; _hover = true;
        while (Environment.TickCount64 - t0 < ms) { double k = (Environment.TickCount64 - t0) / 1000.0; _targetCursor = Origin + Strip * (.5 + .5 * Math.Sin(k * 2.2)); Wake(); await Task.Delay(8); }
        _hover = false; Wake();
    }

    public void Slide(bool visible, bool instant = false) { _slideTarget = visible ? 0 : 1; if (instant || Nx.Motion == AnimationLevel.Off) _slide = _slideTarget; Wake(); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        int n = _list.Count; if (n == 0) return;
        int Step(int from, int d) { for (int k = 0; k < n; k++) { from = (from + d + n) % n; if (_list[from].Item.Kind != DockItemKind.Separator) return from; } return from; }
        switch (e.Key)
        {
            case Key.Left or Key.Up: _keyIndex = Step(_keyIndex < 0 ? 0 : _keyIndex, -1); break;
            case Key.Right or Key.Down or Key.Tab: _keyIndex = Step(_keyIndex, e.Key == Key.Tab && Keyboard.Modifiers == ModifierKeys.Shift ? -1 : 1); break;
            case Key.Home: _keyIndex = Step(-1, 1); break; case Key.End: _keyIndex = Step(0, -1); break;
            case Key.Enter or Key.Space when _keyIndex >= 0: _w.Click(_list[_keyIndex], Keyboard.Modifiers); break;
            case Key.Apps when _keyIndex >= 0: _w.ShowMenu(_list[_keyIndex]); break;
            case Key.Escape: _w.LeaveKeyboard(); break;
            default: return;
        }
        e.Handled = true; if (_keyIndex >= 0 && _keyIndex < n) { _targetCursor = Origin + _r.BaseCenter[_keyIndex]; _w.OnHot(_list[_keyIndex]); }
        Wake();
    }
    public void BeginKeyboard() { _keyIndex = 0; _targetCursor = Origin + (_r.Count > 0 ? _r.BaseCenter[0] : 0); Focus(); if (_list.Count > 0) _w.OnHot(_list[0]); Wake(); }
    public void EndKeyboard() { _keyIndex = -1; _w.OnHot(null); Wake(); }
    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);
}

/// <summary>Medição real de quadros, usada no diagnóstico e no relatório de desempenho.</summary>
public sealed class FrameStats
{
    private readonly List<double> _dt = [], _work = [];
    public bool Enabled { get; set; }
    public void Add(double dt, double work) { if (Enabled && _dt.Count < 20000) { _dt.Add(dt * 1000); _work.Add(work); } }
    public (int Frames, double AvgFps, double P95Ms, double WorkAvg, double WorkP95) Take()
    {
        if (_dt.Count == 0) return default;
        _dt.Sort(); _work.Sort(); var r = (_dt.Count, 1000 / _dt.Average(), _dt[(int)(_dt.Count * .95)], _work.Average(), _work[(int)(_work.Count * .95)]); _dt.Clear(); _work.Clear(); return r;
    }
}

public static class RecycleState { public static bool Full { get; set; } }
