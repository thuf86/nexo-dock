using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NexoDock.App.Controls;
using NexoDock.App.Services;
using NexoDock.App.Settings;
using NexoDock.Core.Models;
using NexoDock.Platform;

namespace NexoDock.App.Dock;

/// <summary>Painel flutuante de um grupo, em grade ou lista.</summary>
public sealed class GroupPanel : StackPanel
{
    public GroupPanel(DockItem g, DockWindow w)
    {
        var head = new DockPanel { Margin = new(6, 2, 2, 10) }; var edit = Ui.IconButton("edit", "Editar grupo", () => { Flyout.DismissAll(); ItemEditor.Edit(g); }, 14); DockPanel.SetDock(edit, System.Windows.Controls.Dock.Right); head.Children.Add(edit);
        var dot = new Border { Width = 10, Height = 10, CornerRadius = new(5), Background = new SolidColorBrush(IconService.TileColor(g)), Margin = new(0, 0, 9, 0) }; head.Children.Add(dot); head.Children.Add(Ui.Text(g.Name, 14, w: FontWeights.SemiBold).With(t => t.VerticalAlignment = VerticalAlignment.Center)); Children.Add(head);
        if (g.Children.Count == 0) { Children.Add(Ui.Text("Grupo vazio. Arraste ícones da dock ou arquivos para o grupo.", 12, true).With(t => { t.Margin = new(6, 4, 6, 8); t.MaxWidth = 230; })); return; }
        bool grid = g.OpenMode == GroupOpenMode.Grid; Panel p = grid ? new WrapPanel { MaxWidth = 92 * Math.Clamp((int)Math.Ceiling(Math.Sqrt(g.Children.Count * 1.4)), 3, 6) } : new StackPanel { MinWidth = 230 };
        foreach (var c in g.Children) p.Children.Add(Entry(c, grid, g, w));
        Children.Add(new ScrollViewer { Content = p, MaxHeight = 480 });
    }

    private GroupPanel(string title, IEnumerable<DockItem> items, DockWindow w)
    {
        Children.Add(Ui.Text(title, 14, w: FontWeights.SemiBold).With(t => t.Margin = new(6, 2, 6, 10))); var p = new StackPanel { MinWidth = 250 }; foreach (var i in items) p.Children.Add(Entry(i, false, null, w));
        if (p.Children.Count == 0) p.Children.Add(Ui.Text(Nx.Settings.General.TrackRecents ? "Os aplicativos que você abrir aparecerão aqui." : "O registro de recentes está desligado em Configurações → Geral.", 12, true).With(t => { t.Margin = new(6, 0, 6, 6); t.MaxWidth = 240; }));
        else { var b = Ui.Button("Limpar lista", () => { Nx.Usage.Clear(); Flyout.DismissAll(); }, "Ghost", "trash"); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new(0, 8, 0, 0); p.Children.Add(b); }
        Children.Add(p);
    }
    public static GroupPanel Recents(DockWindow w) => new("Aplicativos recentes", Nx.Usage.Recent(20).Select(ItemActions.FromUsage).OfType<DockItem>().Take(10), w);

    private static Button Entry(DockItem i, bool grid, DockItem? group, DockWindow w)
    {
        var img = new Image { Width = grid ? 42 : 24, Height = grid ? 42 : 24 }; RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality); Nx.Icons.LoadFor(i, s => img.Source = s);
        var t = Ui.Text(i.Name, grid ? 11.5 : 13); t.TextTrimming = TextTrimming.CharacterEllipsis; t.TextWrapping = grid ? TextWrapping.Wrap : TextWrapping.NoWrap; Panel c;
        if (grid) { t.TextAlignment = TextAlignment.Center; t.MaxHeight = 30; t.Margin = new(0, 7, 0, 0); c = new StackPanel { Width = 76 }; } else { t.Margin = new(11, 0, 0, 0); t.VerticalAlignment = VerticalAlignment.Center; t.MaxWidth = 260; c = new StackPanel { Orientation = Orientation.Horizontal }; }
        c.Children.Add(img); c.Children.Add(t);
        var b = new Button { Style = (Style)Application.Current.FindResource("Ghost"), Content = c, ToolTip = i.Name, HorizontalContentAlignment = grid ? HorizontalAlignment.Center : HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        System.Windows.Automation.AutomationProperties.SetName(b, i.Name);
        void Go(bool admin) { if (group?.CloseOnLaunch != false) Flyout.DismissAll(); var win = ItemActions.WindowsOf(i); if (win.Count > 0 && !admin && Keyboard.Modifiers != ModifierKeys.Shift) WindowTracker.Activate(win[0].Handle); else if (ItemActions.Launch(i, admin) && group is not null) w.Surface.PlayLaunch(group.Id, false); }
        b.Click += (_, _) => Go(false);
        var m = new ContextMenu(); m.Items.Add(Ui.Menu("Abrir", "external", () => Go(false))); if (ItemActions.CanElevate(i)) m.Items.Add(Ui.Menu("Executar como administrador", "shield", () => Go(true))); if (ItemActions.LocationOf(i) is { } loc) m.Items.Add(Ui.Menu("Abrir localização do arquivo", "folder", () => { Flyout.DismissAll(); ItemActions.OpenLocation(loc); }));
        m.Items.Add(new Separator());
        if (group is not null)
        {
            m.Items.Add(Ui.Menu("Editar atalho…", "edit", () => { Flyout.DismissAll(); ItemEditor.Edit(i); }));
            int k = group.Children.IndexOf(i);
            m.Items.Add(Ui.Menu("Mover para antes", "left", () => { Flyout.DismissAll(); group.Children.Move(k, k - 1); }, k > 0)); m.Items.Add(Ui.Menu("Mover para depois", "right", () => { Flyout.DismissAll(); group.Children.Move(k, k + 1); }, k < group.Children.Count - 1));
            m.Items.Add(Ui.Menu("Mover para a dock", "pin", () => { Flyout.DismissAll(); group.Children.Remove(i); w.Definition.Items.Insert(w.Definition.Items.IndexOf(group) + 1, i); })); m.Items.Add(Ui.Menu("Remover do grupo", "unpin", () => { Flyout.DismissAll(); group.Children.Remove(i); }));
        }
        else m.Items.Add(Ui.Menu("Fixar na dock", "pin", () => { Flyout.DismissAll(); w.Definition.Items.Add(DockWindow.Pinned(i)); }));
        // O menu tira o foco do painel; sem isto ele fecharia junto.
        m.Opened += (_, _) => { if (Window.GetWindow(b) is Flyout f) f.Hold = true; }; m.Closed += (_, _) => { if (Window.GetWindow(b) is Flyout f) { f.Hold = false; f.Activate(); } };
        b.ContextMenu = m; return b;
    }
}

/// <summary>
/// Miniaturas ao vivo fornecidas pelo DWM. É uma janela sem transparência porque o DWM compõe a miniatura
/// diretamente nela; sem DWM (ou com a janela minimizada antes da captura) mostra o ícone.
/// </summary>
public sealed class PreviewWindow : Window
{
    private readonly StackPanel _row = new() { Margin = new(8) }; private readonly List<nint> _thumbs = []; private readonly DispatcherTimer _leave; private string _shown = ""; private bool _closing;
    public PreviewWindow()
    {
        SetResourceReference(StyleProperty, "Nx.Window"); Title = "Miniaturas"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Topmost = true; SizeToContent = SizeToContent.WidthAndHeight; Left = Top = -20000;
        Content = new Border { BorderThickness = new(1), Child = _row }.Themed(Border.BorderBrushProperty, "Nx.StrokeStrong"); WindowFx.HideFromSwitcher(this, true); WindowFx.Chrome(this);
        _leave = new() { Interval = TimeSpan.FromMilliseconds(320) }; _leave.Tick += (_, _) => { _leave.Stop(); if (!IsMouseOver) Close(); }; MouseLeave += (_, _) => _leave.Start(); MouseEnter += (_, _) => _leave.Stop();
        Closing += (_, _) => { _closing = true; Release(); _leave.Stop(); };
    }

    public void Present(ItemVisual v, Anchor a)
    {
        if (_closing) return; var wins = v.Windows.Take(6).ToList(); var sig = string.Join(',', wins.Select(w => w.Handle + w.Title)); if (sig == _shown && IsVisible) return; _shown = sig;
        Release(); _row.Children.Clear(); _row.Orientation = a.Side is DockSide.Left or DockSide.Right ? Orientation.Vertical : Orientation.Horizontal; var hosts = new List<(Border host, AppWindow w)>();
        foreach (var w in wins)
        {
            var host = new Border { Width = 208, Height = 124, CornerRadius = new(6), Child = new Image { Width = 48, Height = 48 }.With(im => Nx.Icons.LoadFor(v.Item, s => im.Source = s)) }.Themed(Border.BackgroundProperty, "Nx.Input"); hosts.Add((host, w));
            var top = new DockPanel { Margin = new(2, 0, 0, 6) }; var x = Ui.IconButton("close", "Fechar janela", () => { WindowTracker.Close(w.Handle); if (_row.Children.Count <= 1) Close(); else { _shown = ""; Dispatcher.BeginInvoke(DispatcherPriority.Background, Close); } }, 12); x.Padding = new(5); DockPanel.SetDock(x, System.Windows.Controls.Dock.Right); top.Children.Add(x);
            top.Children.Add(Ui.Text(w.Title, 12).With(t => { t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; t.VerticalAlignment = VerticalAlignment.Center; t.MaxWidth = 176; }));
            var c = new StackPanel(); c.Children.Add(top); c.Children.Add(host); var card = new Border { CornerRadius = new(8), Padding = new(8), Child = c, Background = Brushes.Transparent, Cursor = Cursors.Hand };
            card.MouseEnter += (_, _) => card.SetResourceReference(Border.BackgroundProperty, "Nx.Hover"); card.MouseLeave += (_, _) => card.Background = Brushes.Transparent; card.MouseLeftButtonUp += (_, _) => { Close(); WindowTracker.Activate(w.Handle); }; card.MouseDown += (_, e) => { if (e.ChangedButton == MouseButton.Middle) { WindowTracker.Close(w.Handle); Close(); } }; _row.Children.Add(card);
        }
        if (!IsVisible) Show(); WindowFx.PlaceNear(this, a.Rect, a.Side, a.Monitor, a.Scale, 8);
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => { if (_closing) return; WindowFx.PlaceNear(this, a.Rect, a.Side, a.Monitor, a.Scale, 8); foreach (var (h, w) in hosts) Thumb(h, w.Handle, a.Scale); });
    }

    private void Thumb(Border host, nint src, double scale)
    {
        try
        {
            if (Native.IsIconic(src) || Native.DwmRegisterThumbnail(new WindowInteropHelper(this).Handle, src, out var id) != 0 || id == 0) return;
            _thumbs.Add(id); if (Native.DwmQueryThumbnailSourceSize(id, out var z) != 0 || z.X <= 0 || z.Y <= 0) return;
            var o = host.TransformToAncestor(this).Transform(new(0, 0)); double k = Math.Min((host.Width - 8) / z.X, (host.Height - 8) / z.Y), w = z.X * k, h = z.Y * k, x = o.X + (host.Width - w) / 2, y = o.Y + (host.Height - h) / 2;
            var p = new Native.THUMBPROPS { Flags = 1 | 4 | 8 | 16, Dest = new() { Left = (int)(x * scale), Top = (int)(y * scale), Right = (int)((x + w) * scale), Bottom = (int)((y + h) * scale) }, Opacity = 255, Visible = 1, ClientOnly = 0 };
            if (Native.DwmUpdateThumbnailProperties(id, ref p) == 0) host.Child.Visibility = Visibility.Hidden;
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { }
    }
    private void Release() { foreach (var t in _thumbs) Native.DwmUnregisterThumbnail(t); _thumbs.Clear(); }
}
