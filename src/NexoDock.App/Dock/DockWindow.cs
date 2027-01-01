using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using NexoDock.App.Controls;
using NexoDock.App.Services;
using NexoDock.Core.Models;
using NexoDock.Core.Services;
using NexoDock.Platform;

namespace NexoDock.App.Dock;

/// <summary>Uma dock em um monitor.</summary>
public sealed class DockWindow : Window
{
    public DockDefinition Definition { get; private set; }
    public MonitorInfo Monitor { get; private set; }
    public DockSurface Surface { get; }
    public double ScaleFactor => Monitor.Scale;
    public bool Fill => Definition.Layout.Alignment == DockAlignment.Fill;
    public double MinLength => Math.Min(Definition.Layout.MinLength, Available);

    private readonly VisibilityController _vis = new(); private readonly DispatcherTimer _visTimer, _hoverTimer;
    private readonly EdgeTrigger _edge; private readonly Popup _tip; private readonly TextBlock _tipText;
    private nint _hwnd; private Backdrop? _backdrop; private AppBar? _bar;
    private RECT _win, _dockRect; private bool _pointer, _edgePointer, _overlap, _full, _menu, _dragging, _shown = true, _keyboard, _external; private ItemVisual? _hot;
    private string _barSig = "";
    public bool UserHidden { get; set; }
    public bool Suspended { get; set; }

    public DockWindow(DockDefinition d, MonitorInfo m)
    {
        Definition = d; Monitor = m; Title = "Nexo Dock"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Topmost = true; AllowDrop = true;
        Left = Top = -20000; Width = Height = 10; UseLayoutRounding = false;
        Content = Surface = new(this);
        _visTimer = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(50) }; _visTimer.Tick += (_, _) => EvaluateVisibility();
        _hoverTimer = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(380) }; _hoverTimer.Tick += (_, _) => { _hoverTimer.Stop(); ShowPreview(); };
        _tipText = Ui.Text("", 12, w: FontWeights.Medium); _tipText.TextWrapping = TextWrapping.NoWrap;
        _tip = new Popup { AllowsTransparency = true, Placement = PlacementMode.Relative, PlacementTarget = Surface, IsHitTestVisible = false, Child = new Border { CornerRadius = new(8), Padding = new(10, 6, 10, 6), BorderThickness = new(1), Child = _tipText, IsHitTestVisible = false }.Themed(Border.BackgroundProperty, "Nx.Card").Themed(Border.BorderBrushProperty, "Nx.StrokeStrong") };
        System.Windows.Documents.TextElement.SetFontFamily(_tip.Child, (FontFamily)Application.Current.FindResource("Nx.Font"));
        _edge = new(this);
        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle; WindowFx.HideFromSwitcher(this, true);
            HwndSource.FromHwnd(_hwnd)!.AddHook((nint h, int msg, nint w, nint l, ref bool handled) =>
            {
                if (msg == 0x21 && !_keyboard) { handled = true; return 3; } // WM_MOUSEACTIVATE → não ativar
                if (msg == 0x02E0) Dispatcher.BeginInvoke(DispatcherPriority.Loaded, Relayout);
                return 0;
            });
        };
        Deactivated += (_, _) => { if (_keyboard) { _keyboard = false; Surface.EndKeyboard(); EvaluateVisibility(); } };
        DragEnter += OnDrag; DragOver += OnDrag; DragLeave += (_, _) => { _external = false; Surface.ExternalDrag(null, null); Tip(null, null); EvaluateVisibility(); }; Drop += OnDrop;
    }

    private double Available => Length(Monitor) / Monitor.Scale - Definition.Layout.EndMargin * 2;
    private double Length(MonitorInfo m) => Surface.Horizontal ? m.Bounds.Width : m.Bounds.Height;

    public void Update(DockDefinition d, MonitorInfo m) { Definition = d; Monitor = m; RefreshItems(); }

    // ---- Itens: fixados + aplicativos em execução não fixados ----
    public void RefreshItems()
    {
        if (Surface is null) return;
        var used = new HashSet<nint>(); var l = new List<(DockItem, bool, List<AppWindow>)>();
        foreach (var i in Definition.Items) { var w = ItemActions.WindowsOf(i); foreach (var x in w) used.Add(x.Handle); l.Add((i, true, w)); }
        if (Nx.Settings.ActiveProfile.ShowRunningApps)
        {
            var groups = Nx.Tracker.Windows.Where(w => !used.Contains(w.Handle)).GroupBy(w => w.AppKey.Length > 0 ? w.AppKey : w.Handle.ToString(), StringComparer.OrdinalIgnoreCase).ToList();
            if (groups.Count > 0)
            {
                // Aplicativos abertos ficam depois do último programa fixado, antes da área de utilitários.
                int at = l.FindLastIndex(x => x.Item1.IsLaunchable || x.Item1.Kind == DockItemKind.Group) + 1; if (at == 0) at = l.Count;
                bool sep = at > 0 && Nx.Settings.ActiveProfile.SeparateRunningApps; int k = at; if (sep) l.Insert(k++, (Separator("sep:exec"), false, []));
                foreach (var g in groups) l.Insert(k++, (Running(g.Key, g.First()), false, g.ToList()));
            }
        }
        if (Nx.Settings.ActiveProfile.SeparatePinned)
            for (int i = l.Count - 1; i > 0; i--)
                if (l[i].Item2 && l[i - 1].Item2 && DockSizing.NeedsSeparator(l[i - 1].Item1, l[i].Item1))
                    l.Insert(i, (Separator("sep:auto:" + l[i].Item1.Id), false, []));
        Surface.SetItems(l); Relayout();
    }

    private readonly Dictionary<string, DockItem> _transient = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Reaproveita o mesmo separador: um objeto novo a cada evento faria a dock redesenhá-lo sem necessidade.</summary>
    private DockItem Separator(string id) => _transient.TryGetValue(id, out var i) ? i : _transient[id] = new() { Id = id, Kind = DockItemKind.Separator };
    private DockItem Running(string key, AppWindow w)
    {
        if (_transient.TryGetValue(key, out var i)) return i;
        i = Nx.Apps.Find(w.AppUserModelId) is { } a ? AppIndex.ToItem(a) : w.ProcessPath.Length > 0 && !w.ProcessPath.EndsWith("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase) ? ItemActions.FromPath(w.ProcessPath) : new DockItem { Kind = DockItemKind.StoreApp, Name = w.Title, AppUserModelId = w.AppUserModelId };
        i.Id = "exec:" + key; if (i.Name.Length == 0) i.Name = w.Title;
        return _transient[key] = i;
    }

    // ---- Posição ----
    /// <summary>A espessura depende do tema: só os indicadores abaixo do ícone ocupam espaço.</summary>
    public void OnTheme() { if (Surface.Thickness != _thickness) Relayout(); Surface.InvalidateBack(); }
    private double _thickness; private object? _placed;

    public void Relayout()
    {
        if (_hwnd == 0) return;
        var l = Definition.Layout; double sc = Monitor.Scale, mw = Monitor.Bounds.Width / sc, mh = Monitor.Bounds.Height / sc; bool horiz = l.Side is DockSide.Bottom or DockSide.Top;
        double len = horiz ? mw : mh, avail = len - l.EndMargin * 2;
        Surface.Configure(l, avail, Math.Min(mw, mh)); _thickness = Surface.Thickness;
        double inset = DockManager.TaskbarInset(Monitor, l.Side) / sc, edge = l.EdgeMargin + inset, shadow = 34;
        double back = Math.Clamp(Surface.Strip + Surface.PadAlong * 2, 0, avail), min = Math.Max(back, Math.Min(l.MinLength, avail)); if (Fill) min = avail;
        double start = Fill ? l.EndMargin : DockLayoutEngine.StripStart(l.Alignment, len, min, l.EndMargin);
        double grow = Fill ? 0 : DockLayoutEngine.MaxGrowth(Surface.Icon, Surface.Spacing, Surface.Mag, Surface.Radius);
        double a0 = Math.Max(0, start - grow - shadow), a1 = Math.Min(len, start + min + grow + shadow), across = edge + Surface.Thickness + Math.Max(shadow, Surface.Overflow + (Nx.Motion == AnimationLevel.Off ? 0 : Surface.Icon * .3));
        Surface.Origin = start - a0 + (min - Surface.Strip) / 2; Surface.BackMin = Fill ? start - a0 : 0; Surface.BackMax = Fill ? start - a0 + min : a1 - a0; Surface.Edge = edge;
        var b = Monitor.Bounds; int P(double v) => (int)Math.Round(v * sc); int A0 = P(a0), A1 = P(a1), C = P(across);
        _win = l.Side switch
        {
            DockSide.Bottom => new() { Left = b.Left + A0, Right = b.Left + A1, Top = b.Bottom - C, Bottom = b.Bottom }, DockSide.Top => new() { Left = b.Left + A0, Right = b.Left + A1, Top = b.Top, Bottom = b.Top + C },
            DockSide.Left => new() { Left = b.Left, Right = b.Left + C, Top = b.Top + A0, Bottom = b.Top + A1 }, _ => new() { Left = b.Right - C, Right = b.Right, Top = b.Top + A0, Bottom = b.Top + A1 }
        };
        var pl = DockLayoutEngine.Place(l.Side, mw, mh, start, min, edge, Surface.Thickness);
        _dockRect = new() { Left = b.Left + P(pl.X), Top = b.Top + P(pl.Y), Right = b.Left + P(pl.Right), Bottom = b.Top + P(pl.Bottom) };
        Native.GetWindowRect(_hwnd, out var cur);
        if (cur.Left != _win.Left || cur.Top != _win.Top || cur.Width != _win.Width || cur.Height != _win.Height)
            Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, _win.Left, _win.Top, _win.Width, _win.Height, Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
        _edge.Place(l.Side, b, sc);
        // Títulos e janelas de outros programas mudam o tempo todo: só redesenha se a dock mudou de tamanho ou lugar.
        object placed = (_win, _dockRect, sc, (Surface.Origin, Surface.BackMin, Surface.BackMax, Surface.Edge), (Surface.Icon, Surface.Spacing, Surface.Pad, Surface.Mag, Surface.Side));
        if (!placed.Equals(_placed)) { _placed = placed; Surface.InvalidateBack(); }
        ReserveSpace(edge + Surface.Thickness + 4);
        CheckObstruction();
    }

    private void ReserveSpace(double dip)
    {
        var bh = Nx.Settings.ActiveProfile.Behavior; bool want = bh.ReserveSpace && bh.Mode == VisibilityMode.AlwaysVisible && !UserHidden && !Suspended;
        int t = (int)Math.Round(dip * Monitor.Scale); var sig = want ? $"{Definition.Layout.Side}|{t}|{Monitor.Bounds.Left},{Monitor.Bounds.Top},{Monitor.Bounds.Right},{Monitor.Bounds.Bottom}" : "";
        if (sig == _barSig) return;
        _barSig = sig;
        if (!want) { _bar?.Release(); return; }
        _bar ??= new(_hwnd, 0x8000 + 77); var r = Monitor.Bounds;
        switch (Definition.Layout.Side) { case DockSide.Bottom: r.Top = r.Bottom - t; break; case DockSide.Top: r.Bottom = r.Top + t; break; case DockSide.Left: r.Right = r.Left + t; break; default: r.Left = r.Right - t; break; }
        _bar.Reserve(Definition.Layout.Side switch { DockSide.Left => 0u, DockSide.Top => 1u, DockSide.Right => 2u, _ => 3u }, r);
    }

    // ---- Visibilidade ----
    public void CheckObstruction()
    {
        var b = Nx.Settings.ActiveProfile.Behavior;
        bool full = b.HideOnFullscreen && WindowTracker.IsFullscreen(Nx.Tracker.Foreground, Monitor.Bounds);
        bool over = b.Mode switch { VisibilityMode.SmartHide => Nx.Tracker.OverlapsAny(_dockRect), VisibilityMode.FullscreenHide => Nx.Tracker.CoversMonitor(Monitor.Bounds), _ => false };
        _full = full; _overlap = over; EvaluateVisibility();
    }

    /// <summary>Nem toda janela avisa ao maximizar ou entrar em tela cheia; confere o estado e só age se ele mudou.</summary>
    public void PollObstruction() { if (_hwnd != 0 && Nx.Tracker.CoversMonitor(Monitor.Bounds) != _overlap) CheckObstruction(); }

    public void EvaluateVisibility()
    {
        _visTimer.Stop(); if (_hwnd == 0) return;
        if (_edgePointer || _pointer) SyncPointer();
        var i = new VisibilityInput { PointerOnDock = _pointer, PointerOnEdge = _edgePointer, Fullscreen = _full, WindowOverlaps = _overlap, UserHidden = UserHidden || Suspended, Held = _menu || _dragging || _keyboard || _external || (Flyout.IsAnyOpen && _flyoutHere) || _preview is { IsVisible: true } };
        int next = _vis.Update(Nx.Settings.ActiveProfile.Behavior, i, Environment.TickCount64);
        if (_vis.Visible != _shown)
        {
            _shown = _vis.Visible;
            if (_shown) { Native.ShowWindow(_hwnd, Native.SW_SHOWNOACTIVATE); Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE); _edge.Hide(); }
            else { Tip(null, null); _hoverTimer.Stop(); _backdrop?.Hide(); }
            Surface.Slide(_shown);
        }
        // Em tela cheia a borda também fica livre, para não atrapalhar jogos; no modo FullscreenHide o ponteiro na borda sempre traz a dock.
        if (!_shown) { if ((_full && Nx.Settings.ActiveProfile.Behavior.Mode != VisibilityMode.FullscreenHide) || UserHidden || Suspended || !Nx.Settings.ActiveProfile.Behavior.RevealOnEdge) _edge.Hide(); else if (Surface.SlideValue >= 1) _edge.ShowStrip(); }
        if (next < 0 && (_pointer || _edgePointer) && Nx.Settings.ActiveProfile.Behavior.Mode != VisibilityMode.AlwaysVisible) next = 200; // confere se o ponteiro saiu sem gerar evento
        if (next >= 0) { _visTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(15, next)); _visTimer.Start(); }
    }

    private void SyncPointer()
    {
        Native.GetCursorPos(out var p); bool In(RECT r, int g) => p.X >= r.Left - g && p.X < r.Right + g && p.Y >= r.Top - g && p.Y < r.Bottom + g;
        if (_edgePointer && !In(_edge.Bounds, 3)) _edgePointer = false;
        if (_pointer && !In(_win, 0)) _pointer = false;
    }
    public void OnEdge(bool on) { _edgePointer = on; EvaluateVisibility(); }
    public void OnPointer(bool on) { _pointer = on; EvaluateVisibility(); }
    public void OnSlide(double v, double target)
    {
        if (v >= 1 && target >= 1 && !_shown) { Native.ShowWindow(_hwnd, Native.SW_HIDE); EvaluateVisibility(); }
        if (v == 0) UpdateBackdrop(Surface.BackRect);
    }
    public bool IsDockVisible => _shown;
    public void ForceShow() { _vis.Force(true); EvaluateVisibility(); }
    public void ForceShowFromDrag() { _external = true; ForceShow(); }

    // ---- Desfoque ----
    public void OnBackground(Rect r) { if (_shown && Surface.SlideValue == 0) UpdateBackdrop(r); }
    private void UpdateBackdrop(Rect r)
    {
        var p = Nx.Theme.Current;
        if (p.Blur < 1 || !_shown || Nx.Settings.ActiveProfile.Frame == DockFrame.IconsOnly) { _backdrop?.Hide(); return; }
        double s = Monitor.Scale; int P(double v) => (int)Math.Round(v * s);
        (_backdrop ??= new()).Show(_hwnd, _win.Left + P(r.X) + 1, _win.Top + P(r.Y) + 1, P(r.Width) - 2, P(r.Height) - 2, P(Math.Min(p.Radius, Math.Min(r.Width, r.Height) / 2)), p.Blur);
    }

    // ---- Dica e miniaturas ----
    public void OnHot(ItemVisual? v)
    {
        _hot = v; _hoverTimer.Stop();
        if (v is null || _menu || v.Item.Kind == DockItemKind.Separator) { Tip(null, null); if (_preview is not null) { _hoverTimer.Interval = TimeSpan.FromMilliseconds(260); _hoverTimer.Start(); } return; }
        if (v.Windows.Count > 0 && Nx.Settings.General.ShowThumbnails) { _hoverTimer.Interval = TimeSpan.FromMilliseconds(_preview is { IsVisible: true } ? 90 : 420); _hoverTimer.Start(); }
        else ClosePreview();
        if (_preview is null && Nx.Settings.General.ShowLabels && Surface.Density != DockDensity.Expanded && !(Flyout.IsAnyOpen && _flyoutHere)) Tip(v.Widget is not null ? v.Widget.Tooltip : v.Item.Name, v); else Tip(null, null);
    }

    private void Tip(string? text, ItemVisual? v)
    {
        int i = v is null ? -1 : Surface.Visuals.ToList().IndexOf(v);
        if (string.IsNullOrEmpty(text) || i < 0) { _tip.IsOpen = false; return; }
        _tipText.Text = text; _tip.Child.Measure(new(600, 200)); var z = _tip.Child.DesiredSize; var r = Surface.ItemRect(i); double g = 8 + (Surface.Mag - 1) * Surface.Icon * .5;
        (_tip.HorizontalOffset, _tip.VerticalOffset) = Surface.Side switch
        { DockSide.Bottom => (r.X + (r.Width - z.Width) / 2, r.Y - z.Height - g), DockSide.Top => (r.X + (r.Width - z.Width) / 2, r.Bottom + g), DockSide.Left => (r.Right + g, r.Y + (r.Height - z.Height) / 2), _ => (r.X - z.Width - g, r.Y + (r.Height - z.Height) / 2) };
        _tip.IsOpen = true;
    }

    private PreviewWindow? _preview;
    private void ShowPreview()
    {
        if (_hot is { Windows.Count: > 0 } v && !_menu && !_dragging && !Flyout.IsAnyOpen && _shown) { Tip(null, null); (_preview ??= NewPreview()).Present(v, AnchorOf(v)); }
        else if (_preview is { IsMouseOver: false }) ClosePreview();
    }
    private PreviewWindow NewPreview() { var p = new PreviewWindow(); p.Closed += (_, _) => { _preview = null; EvaluateVisibility(); }; return p; }
    public void ClosePreview() => _preview?.Close();

    public Anchor AnchorOf(ItemVisual v)
    {
        int i = Surface.Visuals.ToList().IndexOf(v); var r = i < 0 ? Surface.BackRect : Surface.ItemRect(i); return AnchorOf(r);
    }
    private Anchor AnchorOf(Rect r)
    {
        double s = Monitor.Scale;
        return new(new() { Left = _win.Left + (int)(r.X * s), Top = _win.Top + (int)(r.Y * s), Right = _win.Left + (int)(r.Right * s), Bottom = _win.Top + (int)(r.Bottom * s) }, Surface.Side, Monitor.Bounds, s);
    }
    /// <summary>Onde abrir o launcher: no logotipo, na lupa ou, sem os dois, no centro da dock.</summary>
    public Anchor LauncherAnchor() => (Surface.Visuals.FirstOrDefault(v => v.Item.Kind == DockItemKind.Launcher) ?? Surface.Visuals.FirstOrDefault(v => v.Item.Kind == DockItemKind.Search)) is { } v ? AnchorOf(v) : AnchorOf(Surface.BackRect);

    // ---- Ações ----
    private bool _flyoutHere;
    private void ShowFlyout(ItemVisual v, UIElement content) { ClosePreview(); Tip(null, null); _flyoutHere = true; Flyout.Show(v.Item.Id, content, AnchorOf(v)); }

    public void Click(ItemVisual v, ModifierKeys mod)
    {
        var i = v.Item; ClosePreview(); Tip(null, null); _hoverTimer.Stop(); if (_keyboard) LeaveKeyboard();
        switch (i.Kind)
        {
            case DockItemKind.Separator: return;
            case DockItemKind.Launcher: Launcher.LauncherWindow.Toggle(AnchorOf(v)); return;
            case DockItemKind.Search: Launcher.LauncherWindow.ToggleSearch(AnchorOf(v)); return;
            case DockItemKind.RecycleBin: Nx.TryStart("explorer.exe", "shell:RecycleBinFolder"); Surface.PlayLaunch(i.Id, false); return;
            case DockItemKind.Group: ShowFlyout(v, new GroupPanel(i, this)); return;
            case DockItemKind.Recents: ShowFlyout(v, GroupPanel.Recents(this)); return;
            case DockItemKind.Widget: if (v.Widget!.Click(this, v) is { } c) ShowFlyout(v, c); return;
        }
        bool admin = mod.HasFlag(ModifierKeys.Control) && mod.HasFlag(ModifierKeys.Shift);
        if (v.Windows.Count == 0 || mod == ModifierKeys.Shift || admin) { Launch(i, admin); return; }
        if (v.Windows.Count == 1)
        {
            var w = v.Windows[0].Handle;
            if (v.Active && Nx.Settings.General.MinimizeOnClick) WindowTracker.Minimize(w); else WindowTracker.Activate(w);
            return;
        }
        if (Nx.Settings.General.ShowThumbnails) (_preview ??= NewPreview()).Present(v, AnchorOf(v));
        else
        { // alterna entre as janelas do aplicativo
            int k = v.Windows.FindIndex(w => w.Handle == Nx.Tracker.ActiveApp); WindowTracker.Activate(v.Windows[(k + 1) % v.Windows.Count].Handle);
        }
    }
    public void Launch(DockItem i, bool admin = false) { if (ItemActions.Launch(i, admin)) Surface.PlayLaunch(i.Id, i.Kind is DockItemKind.App or DockItemKind.StoreApp); }
    public void MiddleClick(ItemVisual v) { if (v.Item.IsLaunchable) Launch(v.Item); }
    public void Wheel(ItemVisual v, int delta)
    {
        if (v.Widget is not null) { if (v.Item.Widget == WidgetKind.Volume) Widgets.WidgetData.NudgeVolume(delta > 0 ? .02 : -.02); return; }
        if (v.Windows.Count > 1) { int k = v.Windows.FindIndex(w => w.Handle == Nx.Tracker.ActiveApp), n = v.Windows.Count; WindowTracker.Activate(v.Windows[((k + (delta > 0 ? -1 : 1)) % n + n) % n].Handle); }
    }

    public void ShowMenu(ItemVisual? v)
    {
        ClosePreview(); Tip(null, null); _hoverTimer.Stop(); _menu = true;
        var m = DockMenu.Build(this, v); m.PlacementTarget = Surface;
        if (v is not null)
        {
            var r = Surface.ItemRect(Surface.Visuals.ToList().IndexOf(v)); m.PlacementRectangle = r;
            m.Placement = Surface.Side switch { DockSide.Bottom => PlacementMode.Top, DockSide.Top => PlacementMode.Bottom, DockSide.Left => PlacementMode.Right, _ => PlacementMode.Left };
        }
        else m.Placement = PlacementMode.MousePoint;
        m.Closed += (_, _) => { _menu = false; EvaluateVisibility(); };
        Native.SetForegroundWindow(_hwnd); // sem isto o menu não fecharia ao clicar fora
        m.IsOpen = true; EvaluateVisibility();
    }

    public void FocusKeyboard() { _keyboard = true; ForceShow(); WindowTracker.Activate(_hwnd); Activate(); Surface.BeginKeyboard(); }
    public void LeaveKeyboard() { _keyboard = false; Surface.EndKeyboard(); if (Nx.Tracker.ActiveApp != 0) Native.SetForegroundWindow(Nx.Tracker.ActiveApp); EvaluateVisibility(); }

    // ---- Reordenação ----
    public void OnDragStart() { _dragging = true; ClosePreview(); Tip(null, null); _hoverTimer.Stop(); }
    public void OnDragHint(string? t, ItemVisual v) => Tip(t, v);
    public void OnDragEnd(ItemVisual d, List<(DockItem item, bool pinned)>? order, bool remove, ItemVisual? group)
    {
        _dragging = false; Tip(null, null); var items = Definition.Items; var it = d.Item;
        if (order is null) { RefreshItems(); return; }
        if (remove) { items.Remove(it); return; }
        if (group is not null) { items.Remove(it); group.Item.Children.Add(d.Pinned ? it : Pinned(it)); return; }
        if (!d.Pinned) { if (it.Kind == DockItemKind.Separator || it.Id.StartsWith("sep:", StringComparison.Ordinal)) { RefreshItems(); return; } }
        int idx = order.Where(o => o.pinned).ToList().FindIndex(o => o.item == it);
        if (d.Pinned) { int cur = items.IndexOf(it); if (cur >= 0 && cur != idx && idx >= 0 && idx < items.Count) items.Move(cur, idx); else RefreshItems(); }
        else items.Insert(Math.Clamp(idx, 0, items.Count), Pinned(it)); // arrastar um aplicativo aberto o fixa
    }
    /// <summary>Cópia permanente de um item transitório.</summary>
    public static DockItem Pinned(DockItem i) => new() { Kind = i.Kind, Name = i.Name, Target = i.Target, Arguments = i.Arguments, WorkingDirectory = i.WorkingDirectory, AppUserModelId = i.AppUserModelId, IconPath = i.IconPath, Glyph = i.Glyph, Color = i.Color, RunAsAdmin = i.RunAsAdmin };

    // ---- Soltar arquivos, pastas, atalhos e endereços ----
    private static List<DockItem> Parse(IDataObject d)
    {
        var l = new List<DockItem>();
        try
        {
            if (d.GetData(DataFormats.FileDrop) is string[] f) l.AddRange(f.Take(30).Select(x => ItemActions.FromPath(x)));
            else if (d.GetDataPresent("Shell IDList Array") && d.GetData("Shell IDList Array") is MemoryStream ms)
                foreach (var (name, parse) in ShellProps.FromShellIdList(ms)) l.Add(Nx.Apps.Find(parse) is { } a ? AppIndex.ToItem(a) : parse.Contains('!') ? new() { Kind = DockItemKind.StoreApp, Name = name, AppUserModelId = parse } : ItemActions.FromPath(parse, name));
            else if (d.GetData(DataFormats.UnicodeText) is string t && t.Length < 2048 && Uri.TryCreate(t.Trim(), UriKind.Absolute, out _)) l.Add(ItemActions.FromPath(t.Trim()));
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or IOException) { Log.Warn("Dados arrastados ilegíveis: " + e.Message); }
        return l;
    }
    private static bool Accepts(IDataObject d) => d.GetDataPresent(DataFormats.FileDrop) || d.GetDataPresent("Shell IDList Array") || d.GetDataPresent(DataFormats.UnicodeText);

    private void OnDrag(object s, DragEventArgs e)
    {
        e.Handled = true; if (!Accepts(e.Data)) { e.Effects = DragDropEffects.None; return; }
        _external = true; ForceShow(); var (_, over) = Surface.DropTarget(e.GetPosition(Surface)); bool files = e.Data.GetDataPresent(DataFormats.FileDrop);
        bool bin = files && over?.Item.Kind == DockItemKind.RecycleBin, openWith = files && over?.Item.Kind == DockItemKind.App && e.KeyStates.HasFlag(DragDropKeyStates.ControlKey);
        e.Effects = bin ? DragDropEffects.Move & e.AllowedEffects : (DragDropEffects.Link | DragDropEffects.Copy) & e.AllowedEffects; if (e.Effects.HasFlag(DragDropEffects.Link)) e.Effects = DragDropEffects.Link;
        Surface.ExternalDrag(e.GetPosition(Surface), over?.Item.Kind is DockItemKind.Group or DockItemKind.RecycleBin || openWith ? over : null);
        Tip(bin ? "Mover para a Lixeira" : openWith ? $"Abrir com {over!.Item.Name}" : over?.Item.Kind == DockItemKind.Group ? $"Adicionar a {over.Item.Name}" : "Fixar aqui", over ?? Surface.Visuals.FirstOrDefault());
    }

    private void OnDrop(object s, DragEventArgs e)
    {
        e.Handled = true; _external = false; Surface.ExternalDrag(null, null); Tip(null, null); var (idx, over) = Surface.DropTarget(e.GetPosition(Surface));
        if (e.Data.GetData(DataFormats.FileDrop) is string[] f)
        {
            if (over?.Item.Kind == DockItemKind.RecycleBin) { Dispatcher.BeginInvoke(() => { if (RecycleBin.Send(f)) Nx.Docks.PollRecycle(); }); return; }
            if (over?.Item.Kind == DockItemKind.App && e.KeyStates.HasFlag(DragDropKeyStates.ControlKey)) { foreach (var x in f.Take(5)) ItemActions.Launch(over.Item, openFile: x); return; }
        }
        foreach (var i in Parse(e.Data))
        {
            var v = TargetValidator.Validate(i); if (!v.Ok) { Toast.Show($"{i.Name}: {v.Problem}", "warning"); continue; }
            if (v.Warning is not null) Toast.Show(v.Warning, "warning");
            if (over?.Item.Kind == DockItemKind.Group) over.Item.Children.Add(i); else Definition.Items.Insert(Math.Clamp(idx++, 0, Definition.Items.Count), i);
        }
        EvaluateVisibility();
    }

    protected override void OnClosed(EventArgs e) { _visTimer.Stop(); _hoverTimer.Stop(); _preview?.Close(); _tip.IsOpen = false; _bar?.Dispose(); _backdrop?.Dispose(); _edge.Close(); base.OnClosed(e); }
}

/// <summary>Faixa de 2 px na borda da tela que revela a dock oculta. Substitui a leitura contínua da posição do mouse.</summary>
public sealed class EdgeTrigger : Window
{
    private readonly DockWindow _w; private nint _h; private bool _on;
    public RECT Bounds { get; private set; }
    public EdgeTrigger(DockWindow w)
    {
        _w = w; Title = "Nexo Dock (borda)"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)); ShowInTaskbar = false; ShowActivated = false; Topmost = true; ResizeMode = ResizeMode.NoResize; AllowDrop = true; Left = Top = -20000; Width = Height = 4; MinWidth = MinHeight = 0;
        MouseEnter += (_, _) => _w.OnEdge(true); MouseLeave += (_, _) => _w.OnEdge(false); DragEnter += (_, _) => _w.ForceShowFromDrag(); 
    }
    public void Place(DockSide s, RECT m, double scale)
    {
        int t = Math.Max(2, (int)(2 * scale));
        Bounds = s switch { DockSide.Bottom => m with { Top = m.Bottom - t }, DockSide.Top => m with { Bottom = m.Top + t }, DockSide.Left => m with { Right = m.Left + t }, _ => m with { Left = m.Right - t } };
        if (_on) Move();
    }
    private void Move() => Native.SetWindowPos(_h, Native.HWND_TOPMOST, Bounds.Left, Bounds.Top, Bounds.Width, Bounds.Height, Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW);
    public void ShowStrip() { if (_on) return; _on = true; if (_h == 0) { WindowFx.HideFromSwitcher(this, true); _h = new WindowInteropHelper(this).Handle; Show(); } Move(); }
    public new void Hide() { if (!_on) return; _on = false; Native.ShowWindow(_h, Native.SW_HIDE); }
}
