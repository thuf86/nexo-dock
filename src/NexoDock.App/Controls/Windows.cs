using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using NexoDock.App.Services;
using NexoDock.Core.Models;
using NexoDock.Platform;

namespace NexoDock.App.Controls;

public static class WindowFx
{
    public static void HideFromSwitcher(Window w, bool noActivate)
    {
        var h = new WindowInteropHelper(w).EnsureHandle();
        long ex = Native.GetWindowLongPtr(h, Native.GWL_EXSTYLE);
        ex = (ex | Native.WS_EX_TOOLWINDOW) & ~Native.WS_EX_APPWINDOW;
        if (noActivate) ex |= Native.WS_EX_NOACTIVATE;
        Native.SetWindowLongPtr(h, Native.GWL_EXSTYLE, (nint)ex);
    }

    /// <summary>Barra de título escura e cantos arredondados quando o Windows oferece suporte.</summary>
    public static void Chrome(Window w)
    {
        var h = new WindowInteropHelper(w).EnsureHandle();
        void Update() { int d = Nx.Theme.Current.IsDark ? 1 : 0, r = 2; try { Native.DwmSetWindowAttribute(h, 20, ref d, 4); Native.DwmSetWindowAttribute(h, 33, ref r, 4); } catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { } }
        Update(); Nx.Theme.Changed += Update; w.Closed += (_, _) => Nx.Theme.Changed -= Update;
    }

    /// <summary>Encosta uma janela no item de origem, sempre dentro do monitor. Coordenadas em pixels físicos.</summary>
    public static void PlaceNear(Window w, RECT anchor, DockSide side, RECT monitor, double scale, double gap = 10)
    {
        w.UpdateLayout();
        int cx = (int)Math.Ceiling(w.ActualWidth * scale), cy = (int)Math.Ceiling(w.ActualHeight * scale), g = (int)(gap * scale), x, y;
        int mx = (anchor.Left + anchor.Right - cx) / 2, my = (anchor.Top + anchor.Bottom - cy) / 2;
        (x, y) = side switch { DockSide.Bottom => (mx, anchor.Top - cy - g), DockSide.Top => (mx, anchor.Bottom + g), DockSide.Left => (anchor.Right + g, my), _ => (anchor.Left - cx - g, my) };
        x = Math.Clamp(x, monitor.Left + 6, Math.Max(monitor.Left + 6, monitor.Right - cx - 6)); y = Math.Clamp(y, monitor.Top + 6, Math.Max(monitor.Top + 6, monitor.Bottom - cy - 6));
        Native.SetWindowPos(new WindowInteropHelper(w).Handle, Native.HWND_TOPMOST, x, y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
    }

    public static void Enter(FrameworkElement e, DockSide side)
    {
        if (Nx.Motion == AnimationLevel.Off) return;
        double d = 12; var t = new TranslateTransform(); e.RenderTransform = t;
        var dur = TimeSpan.FromMilliseconds(190 / Nx.Speed); var ease = new CubicEase();
        var a = new DoubleAnimation(side is DockSide.Bottom or DockSide.Right ? d : -d, 0, dur) { EasingFunction = ease };
        t.BeginAnimation(side is DockSide.Bottom or DockSide.Top ? TranslateTransform.YProperty : TranslateTransform.XProperty, a);
        e.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, dur) { EasingFunction = ease });
    }
}

/// <summary>Painel flutuante ancorado à dock. Fecha ao perder o foco ou com Esc.</summary>
public class Flyout : Window
{
    private static Flyout? _open;
    public static bool IsAnyOpen => _open is not null;
    public static event Action? OpenChanged;
    public object? OwnerKey { get; private set; }
    private readonly Border _root;
    private bool _closing;
    /// <summary>Evita fechar enquanto um menu ou diálogo filho está aberto.</summary>
    public bool Hold { get; set; }

    // O AdornerDecorator interno faz o anel de foco acompanhar a animação de entrada.
    private Flyout(UIElement content, double padding)
    {
        SetResourceReference(StyleProperty, "Nx.Window");
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; SizeToContent = SizeToContent.WidthAndHeight; Title = "Nexo Dock"; Left = Top = -20000;
        _root = new Border { CornerRadius = new(16), BorderThickness = new(1), Padding = new(padding), Child = new System.Windows.Documents.AdornerDecorator { Child = content } }.Themed(Border.BackgroundProperty, "Nx.Surface").Themed(Border.BorderBrushProperty, "Nx.StrokeStrong");
        Content = _root;
        Deactivated += (_, _) => { if (!Hold) Dismiss(); };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; Dismiss(); } };
    }

    public static Flyout? Show(object key, UIElement content, Dock.Anchor a, double padding = 14)
    {
        // Clicar de novo no mesmo item fecha o painel (o Deactivated já o fechou neste caso).
        if (_lastKey is not null && Equals(_lastKey, key) && Environment.TickCount64 - _lastClosed < 250) { _lastKey = null; return null; }
        _open?.Dismiss();
        var f = new Flyout(content, padding) { OwnerKey = key };
        _open = f; OpenChanged?.Invoke();
        WindowFx.HideFromSwitcher(f, false);
        ((Window)f).Show();
        WindowFx.PlaceNear(f, a.Rect, a.Side, a.Monitor, a.Scale);
        f.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => { if (!f._closing) WindowFx.PlaceNear(f, a.Rect, a.Side, a.Monitor, a.Scale); });
        WindowFx.Enter(f._root, a.Side);
        f.Activate(); WindowTracker.Activate(new WindowInteropHelper(f).Handle);
        f.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        return f;
    }

    private static object? _lastKey; private static long _lastClosed;
    public static void DismissAll() => _open?.Dismiss();
    public void Dismiss()
    {
        if (_closing) return;
        _closing = true; if (_open == this) _open = null;
        _lastKey = OwnerKey; _lastClosed = Environment.TickCount64;
        Close(); OpenChanged?.Invoke();
    }
}

/// <summary>Aviso breve que não rouba o foco.</summary>
public static class Toast
{
    private static Window? _w; private static DispatcherTimer? _t;
    public static void Show(string text, string glyph = "info")
    {
        if (Application.Current is null || Nx.ShuttingDown) return;
        _t?.Stop(); _w?.Close();
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(16, 12, 20, 12) };
        sp.Children.Add(new NxIcon { Glyph = glyph, Margin = new(0, 0, 12, 0) }.Themed(NxIcon.ForegroundProperty, "Nx.Accent"));
        sp.Children.Add(Ui.Text(text, w: FontWeights.Medium).With(t => { t.MaxWidth = 420; t.VerticalAlignment = VerticalAlignment.Center; }));
        var b = new Border { CornerRadius = new(14), BorderThickness = new(1), Child = sp }.Themed(Border.BackgroundProperty, "Nx.Card").Themed(Border.BorderBrushProperty, "Nx.StrokeStrong");
        _w = new Window { WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ShowInTaskbar = false, Topmost = true, ShowActivated = false, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize, Content = b, Left = -20000, Top = -20000, Title = "Aviso do Nexo Dock" };
        _w.SetResourceReference(FrameworkElement.StyleProperty, "Nx.Window"); _w.Background = Brushes.Transparent;
        WindowFx.HideFromSwitcher(_w, true); _w.Show();
        var m = Monitors.All().FirstOrDefault(x => x.Primary);
        if (m is not null)
        {
            int cx = (m.Bounds.Left + m.Bounds.Right) / 2, y = m.Bounds.Top + (int)(m.Bounds.Height * .1);
            WindowFx.PlaceNear(_w, new() { Left = cx, Right = cx, Top = y, Bottom = y }, DockSide.Top, m.Bounds, m.Scale);
        }
        WindowFx.Enter(b, DockSide.Top);
        _t = new(TimeSpan.FromSeconds(3.2 + text.Length / 40.0), DispatcherPriority.Background, (_, _) => { _t!.Stop(); _w?.Close(); _w = null; }, Application.Current.Dispatcher);
    }
}

public static class Dialogs
{
    /// <summary>Janela modal padrão do aplicativo.</summary>
    public static Window Create(string title, UIElement body, double width = 460)
    {
        var w = new Window { Title = title, Width = width, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterScreen, ShowInTaskbar = false, Topmost = true, WindowStyle = WindowStyle.None, AllowsTransparency = true };
        w.SetResourceReference(FrameworkElement.StyleProperty, "Nx.Window"); w.Background = Brushes.Transparent;
        var head = new DockPanel { Margin = new(24, 20, 14, 0), Background = Brushes.Transparent };
        var x = Ui.IconButton("close", "Fechar", () => w.Close()); DockPanel.SetDock(x, System.Windows.Controls.Dock.Right); head.Children.Add(x);
        head.Children.Add(Ui.Text(title, 18, w: FontWeights.SemiBold).With(t => t.VerticalAlignment = VerticalAlignment.Center));
        head.MouseLeftButtonDown += (_, _) => { try { w.DragMove(); } catch (InvalidOperationException) { } };
        var sp = new StackPanel(); sp.Children.Add(head); sp.Children.Add(new Border { Padding = new(24, 14, 24, 22), Child = body });
        w.Content = new Border { CornerRadius = new(16), BorderThickness = new(1), Child = new System.Windows.Documents.AdornerDecorator { Child = sp } }.Themed(Border.BackgroundProperty, "Nx.Surface").Themed(Border.BorderBrushProperty, "Nx.StrokeStrong");
        w.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape && e.OriginalSource is not TextBox { Tag: "tecla" }) w.Close(); };
        var owner = Application.Current.Windows.OfType<Window>().FirstOrDefault(o => o.IsActive && o is not Flyout && o != w && o.ShowInTaskbar);
        if (owner is not null) { w.Owner = owner; w.WindowStartupLocation = WindowStartupLocation.CenterOwner; }
        w.Loaded += (_, _) => { WindowTracker.Activate(new WindowInteropHelper(w).Handle); WindowFx.Enter((FrameworkElement)w.Content, DockSide.Bottom); };
        return w;
    }

    public static StackPanel Buttons(params Button[] b)
    {
        var s = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new(0, 22, 0, 0) };
        foreach (var x in b) { x.Margin = new(8, 0, 0, 0); x.MinWidth = 96; s.Children.Add(x); }
        return s;
    }

    public static bool Confirm(string title, string text, string yes = "Confirmar", string no = "Cancelar", bool danger = false)
    {
        bool ok = false; Window w = null!;
        var sp = new StackPanel(); sp.Children.Add(Ui.Text(text, muted: true).With(t => t.LineHeight = 20));
        var y = Ui.Button(yes, () => { ok = true; w.Close(); }, danger ? "Danger" : "Primary"); y.IsDefault = true;
        sp.Children.Add(Buttons(Ui.Button(no, () => w.Close()), y));
        w = Create(title, sp); w.Loaded += (_, _) => y.Focus(); w.ShowDialog();
        return ok;
    }

    public static string? Prompt(string title, string label, string value)
    {
        string? r = null; Window w = null!;
        var box = new TextBox { Text = value, MaxLength = 80 }; var sp = new StackPanel();
        sp.Children.Add(Ui.Text(label, 12, true).With(t => t.Margin = new(0, 0, 0, 6))); sp.Children.Add(box);
        var ok = Ui.Button("Salvar", () => { if (box.Text.Trim().Length > 0) { r = box.Text.Trim(); w.Close(); } }, "Primary"); ok.IsDefault = true;
        sp.Children.Add(Buttons(Ui.Button("Cancelar", () => w.Close()), ok));
        w = Create(title, sp, 400); w.Loaded += (_, _) => { box.Focus(); box.SelectAll(); }; w.ShowDialog();
        return r;
    }

    public static string? PickIcon()
    {
        var d = new Microsoft.Win32.OpenFileDialog { Title = "Escolher ícone", Filter = "Imagens e ícones|*.png;*.ico;*.jpg;*.jpeg;*.bmp;*.exe;*.dll|Todos os arquivos|*.*" };
        if (d.ShowDialog() != true) return null;
        var ext = System.IO.Path.GetExtension(d.FileName).ToLowerInvariant();
        if (ext is ".exe" or ".dll") return d.FileName + ",0";
        try
        {
            // Copia para a pasta do aplicativo: o ícone continua funcionando se o original for apagado e entra no backup.
            System.IO.Directory.CreateDirectory(Core.Services.AppPaths.CustomIconDir);
            var dest = System.IO.Path.Combine(Core.Services.AppPaths.CustomIconDir, Guid.NewGuid().ToString("N")[..12] + ext);
            System.IO.File.Copy(d.FileName, dest); return dest;
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { Core.Services.Log.Error("Falha ao copiar ícone", e); return d.FileName; }
    }
}
