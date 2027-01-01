using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using NexoDock.Core;

namespace NexoDock.App.Controls;

/// <summary>Ícone de linha vetorial, sempre nítido em qualquer DPI.</summary>
public sealed class NxIcon : FrameworkElement
{
    public static readonly DependencyProperty GlyphProperty = DependencyProperty.Register(nameof(Glyph), typeof(string), typeof(NxIcon), new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty ForegroundProperty = System.Windows.Documents.TextElement.ForegroundProperty.AddOwner(typeof(NxIcon), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsRender));
    public string Glyph { get => (string)GetValue(GlyphProperty); set => SetValue(GlyphProperty, value); }
    public Brush Foreground { get => (Brush)GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }

    protected override void OnRender(DrawingContext dc) => Glyphs.Draw(dc, Glyph, Foreground, new Rect(0, 0, ActualWidth, ActualHeight));
}

public static class Glyphs
{
    public static Geometry? Find(string key) => Application.Current?.TryFindResource("i." + key) as Geometry;
    public static void Draw(DrawingContext dc, string key, Brush brush, Rect r, double weight = 1.9)
    {
        if (Find(key) is not { } g || r.Width <= 0) return;
        double s = Math.Min(r.Width, r.Height) / 24;
        dc.PushTransform(new MatrixTransform(s, 0, 0, s, r.X + (r.Width - 24 * s) / 2, r.Y + (r.Height - 24 * s) / 2));
        dc.DrawGeometry(null, new Pen(brush, weight) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, g);
        dc.Pop();
    }
    /// <summary>Glifos oferecidos ao usuário para grupos, perfis e atalhos.</summary>
    public static readonly string[] Choices = ["briefcase", "code", "shield", "user", "gamepad", "network", "server", "monitor", "sparkles", "wrench", "globe", "terminal", "folder", "file", "image", "music", "star", "heart", "rocket", "database", "book", "mail", "camera", "settings", "drive", "apps", "disk", "lock", "calendar", "cpu"];
}

/// <summary>Cartão com título, descrição e um controle à direita.</summary>
public sealed class SettingRow : ContentControl
{
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(nameof(Title), typeof(string), typeof(SettingRow), new(""));
    public static readonly DependencyProperty DescriptionProperty = DependencyProperty.Register(nameof(Description), typeof(string), typeof(SettingRow), new(""));
    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string Description { get => (string)GetValue(DescriptionProperty); set => SetValue(DescriptionProperty, value); }
    protected override void OnContentChanged(object o, object n)
    {
        base.OnContentChanged(o, n);
        // Leitores de tela anunciam o título da linha ao focar o controle.
        if (n is FrameworkElement f && System.Windows.Automation.AutomationProperties.GetName(f).Length == 0)
            f.SetBinding(System.Windows.Automation.AutomationProperties.NameProperty, new Binding(nameof(Title)) { Source = this });
    }
}

public static class Ui
{
    public static Color ToColor(this Rgba c) => Color.FromArgb(c.A, c.R, c.G, c.B);
    public static SolidColorBrush ToBrush(this Rgba c) { var b = new SolidColorBrush(c.ToColor()); b.Freeze(); return b; }
    public static Color Hex(string s, Color fallback = default) => Rgba.TryParse(s, out var c) ? c.ToColor() : fallback;

    public static T With<T>(this T e, Action<T> f) { f(e); return e; }
    public static T Themed<T>(this T e, DependencyProperty p, string key) where T : FrameworkElement { e.SetResourceReference(p, key); return e; }
    public static TextBlock Text(string s, double size = 13, bool muted = false, FontWeight? w = null) =>
        new TextBlock { Text = s, FontSize = size, FontWeight = w ?? FontWeights.Normal, TextWrapping = TextWrapping.Wrap }.Themed(TextBlock.ForegroundProperty, muted ? "Nx.Muted" : "Nx.Text");
    public static Button Button(string text, Action click, string? style = null, string? glyph = null)
    {
        var b = new Button();
        if (style is not null) b.Style = (Style)Application.Current.FindResource(style);
        if (text.Length > 0) System.Windows.Automation.AutomationProperties.SetName(b, text); // com ícone, o leitor de tela não acha o texto sozinho
        object content = text;
        if (glyph is not null)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            var ic = new NxIcon { Glyph = glyph, Width = 15, Height = 15, Margin = new Thickness(0, 0, text.Length > 0 ? 8 : 0, 0) };
            ic.SetBinding(NxIcon.ForegroundProperty, new Binding("Foreground") { Source = b });
            sp.Children.Add(ic);
            if (text.Length > 0) sp.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
            content = sp;
        }
        b.Content = content; b.Click += (_, _) => click();
        return b;
    }
    public static Button IconButton(string glyph, string tip, Action click, double size = 16)
    {
        var b = new Button { Style = (Style)Application.Current.FindResource("Ghost"), Content = new NxIcon { Glyph = glyph, Width = size, Height = size }, ToolTip = tip };
        System.Windows.Automation.AutomationProperties.SetName(b, tip);
        b.Click += (_, _) => click();
        return b;
    }
    public static MenuItem Menu(string header, string? glyph, Action? click, bool enabled = true)
    {
        var m = new MenuItem { Header = header.Replace("_", "__"), IsEnabled = enabled };
        if (glyph is not null) m.Icon = new NxIcon { Glyph = glyph, Width = 16, Height = 16 };
        if (click is not null) m.Click += (_, e) => { e.Handled = true; click(); };
        return m;
    }
}
