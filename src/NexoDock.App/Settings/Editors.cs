using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using NexoDock.App.Controls;
using NexoDock.App.Services;
using NexoDock.App.Widgets;
using NexoDock.Core;
using NexoDock.Core.Models;
using NexoDock.Core.Services;

namespace NexoDock.App.Settings;

public static class Bind
{
    public static T To<T>(this T e, DependencyProperty p, object src, string path, BindingMode mode = BindingMode.TwoWay) where T : FrameworkElement { e.SetBinding(p, new Binding(path) { Source = src, Mode = mode, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged }); return e; }
    public static CheckBox Toggle(object src, string path) => new CheckBox().To(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, src, path);
    public static UIElement Slider(object src, string path, double min, double max, double step, Func<double, string> fmt)
    {
        var s = new StackPanel { Orientation = Orientation.Horizontal }; var v = Ui.Text("", 12.5, true); v.Width = 80; v.TextAlignment = TextAlignment.Right; v.VerticalAlignment = VerticalAlignment.Center;
        var sl = new System.Windows.Controls.Slider { Minimum = min, Maximum = max, SmallChange = step, LargeChange = step * 5, TickFrequency = step, IsSnapToTickEnabled = true, Width = 210 }.To(System.Windows.Controls.Primitives.RangeBase.ValueProperty, src, path); void U() => v.Text = fmt(sl.Value); sl.ValueChanged += (_, _) => U(); U(); s.Children.Add(sl); s.Children.Add(v); return s;
    }
    public static ComboBox Combo<T>(object src, string path, params (T Value, string Name)[] o) where T : notnull { var c = new ComboBox { ItemsSource = o.Select(x => new KeyValuePair<T, string>(x.Value, x.Name)).ToList(), DisplayMemberPath = "Value", SelectedValuePath = "Key" }; return c.To(System.Windows.Controls.Primitives.Selector.SelectedValueProperty, src, path); }
}

/// <summary>Seletor de cor: matiz, saturação e brilho, com campo hexadecimal.</summary>
public static class ColorPicker
{
    public static Button Swatch(object src, string path, bool allowEmpty = false)
    {
        var p = src.GetType().GetProperty(path)!; var chip = new Border { Width = 22, Height = 22, CornerRadius = new(6), BorderThickness = new(1) }.Themed(Border.BorderBrushProperty, "Nx.StrokeStrong"); var t = Ui.Text("", 12.5); t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new(10, 0, 0, 0); var s = new StackPanel { Orientation = Orientation.Horizontal, MinWidth = 104 }; s.Children.Add(chip); s.Children.Add(t);
        void U() { var v = (string)p.GetValue(src)!; bool ok = Rgba.TryParse(v, out var c); chip.Background = ok ? c.ToBrush() : Brushes.Transparent; t.Text = ok ? v.ToUpperInvariant() : "Automática"; } U(); var b = new Button { Content = s, Padding = new(8, 6, 12, 6) };
        if (src is System.ComponentModel.INotifyPropertyChanged n) { System.ComponentModel.PropertyChangedEventHandler h = (_, e) => { if (e.PropertyName == path) U(); }; b.Loaded += (_, _) => { n.PropertyChanged -= h; n.PropertyChanged += h; }; b.Unloaded += (_, _) => n.PropertyChanged -= h; }
        b.Click += (_, _) => Pick((string)p.GetValue(src)!, v => p.SetValue(src, v), allowEmpty); return b;
    }

    public static readonly string[] Presets = ["#4FD1C5", "#38BDF8", "#7C8CFF", "#A78BFA", "#E879F9", "#F472B6", "#F87171", "#FB923C", "#FBBF24", "#34D399", "#94A3B8", "#FFFFFF", "#1A1D23", "#0D0B1A"];
    public static void Pick(string current, Action<string> live, bool allowEmpty)
    {
        var c = Rgba.Parse(current, new(255, 0x4F, 0xD1, 0xC5)); var (h, s, v) = ToHsv(c); var original = current; bool ok = false, busy = false; var sp = new StackPanel(); var show = new Border { Height = 46, CornerRadius = new(10), Margin = new(0, 0, 0, 14) }; sp.Children.Add(show); var hex = new TextBox { Width = 120, MaxLength = 7 };
        System.Windows.Controls.Slider S(string n, double max, double val) { sp.Children.Add(Ui.Text(n, 12, true)); var x = new System.Windows.Controls.Slider { Maximum = max, Value = val, Margin = new(0, 2, 0, 8) }; System.Windows.Automation.AutomationProperties.SetName(x, n); x.ValueChanged += (_, _) => FromSliders(); sp.Children.Add(x); return x; } System.Windows.Controls.Slider sh = null!, ss = null!, sv = null!; sh = S("Matiz", 359, h); ss = S("Saturação", 100, s * 100); sv = S("Brilho", 100, v * 100);
        void Apply(Rgba r) { show.Background = r.ToBrush(); hex.Text = r.ToString(); live(r.ToString()); } void FromSliders() { if (busy || sv is null) return; busy = true; Apply(FromHsv(sh.Value, ss.Value / 100, sv.Value / 100)); busy = false; } void FromHex(Rgba r) { busy = true; (sh.Value, var a, var b) = ToHsv(r); ss.Value = a * 100; sv.Value = b * 100; Apply(r); busy = false; }
        var w = new WrapPanel { Margin = new(0, 4, 0, 12) }; foreach (var p in Presets) { var b = Ui.IconButton("", p, () => FromHex(Rgba.Parse(p))); b.Content = new Border { Width = 24, Height = 24, CornerRadius = new(12), Background = Rgba.Parse(p).ToBrush(), BorderThickness = new(1) }.Themed(Border.BorderBrushProperty, "Nx.StrokeStrong"); b.Padding = new(3); w.Children.Add(b); } sp.Children.Add(w);
        var row = new StackPanel { Orientation = Orientation.Horizontal }; row.Children.Add(Ui.Text("Hexadecimal", 12.5, true).With(t => { t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new(0, 0, 10, 0); })); row.Children.Add(hex); sp.Children.Add(row); hex.TextChanged += (_, _) => { if (!busy && hex.Text.Length == 7 && Rgba.TryParse(hex.Text, out var r)) FromHex(r); }; show.Background = c.ToBrush(); hex.Text = c.ToString(); Window d = null!; var bt = new List<Button>(); if (allowEmpty) bt.Add(Ui.Button("Automática", () => { ok = true; live(""); d.Close(); })); bt.Add(Ui.Button("Cancelar", () => d.Close())); bt.Add(Ui.Button("Aplicar", () => { ok = true; d.Close(); }, "Primary")); sp.Children.Add(Dialogs.Buttons([.. bt])); d = Dialogs.Create("Escolher cor", sp, 400); d.Closed += (_, _) => { if (!ok) live(original); }; d.ShowDialog();
    }
    private static (double, double, double) ToHsv(Rgba c) { double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0, mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), d = mx - mn, h = d == 0 ? 0 : mx == r ? 60 * (((g - b) / d % 6 + 6) % 6) : mx == g ? 60 * ((b - r) / d + 2) : 60 * ((r - g) / d + 4); return (h, mx == 0 ? 0 : d / mx, mx); }
    private static Rgba FromHsv(double h, double s, double v) { double c = v * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = v - c; var (r, g, b) = ((int)(h / 60) % 6) switch { 0 => (c, x, 0.0), 1 => (x, c, 0.0), 2 => (0.0, c, x), 3 => (0.0, x, c), 4 => (x, 0.0, c), _ => (c, 0.0, x) }; byte B(double z) => (byte)Math.Round((z + m) * 255); return new(255, B(r), B(g), B(b)); }
}

/// <summary>Editor de atalhos, grupos e widgets. Valida o destino antes de aceitar.</summary>
public static class ItemEditor
{
    private static UIElement Field(string label, FrameworkElement c) { System.Windows.Automation.AutomationProperties.SetName(c, label); var s = new StackPanel { Margin = new(0, 0, 0, 12) }; s.Children.Add(Ui.Text(label, 12, true).With(t => t.Margin = new(0, 0, 0, 5))); s.Children.Add(c); return s; }
    private static UIElement Row(string label, UIElement c) { var d = new DockPanel { Margin = new(0, 0, 0, 12) }; DockPanel.SetDock(c, System.Windows.Controls.Dock.Right); if (c is FrameworkElement f) System.Windows.Automation.AutomationProperties.SetName(f, label); d.Children.Add(c); d.Children.Add(Ui.Text(label).With(t => t.VerticalAlignment = VerticalAlignment.Center)); return d; }

    public static WrapPanel GlyphGrid(Func<string> get, Action<string> set, bool auto = true)
    {
        var w = new WrapPanel(); void Fill() { w.Children.Clear(); foreach (var g in auto ? Glyphs.Choices.Prepend("") : Glyphs.Choices) { var b = Ui.IconButton(g.Length == 0 ? "close" : g, g.Length == 0 ? "Automático" : g, () => { set(g); Fill(); }, 17); b.Padding = new(8); if (get() == g) b.SetResourceReference(Control.BackgroundProperty, "Nx.AccentSoft"); w.Children.Add(b); } } Fill(); return w;
    }

    public static bool Edit(DockItem item)
    {
        // Edita uma cópia: cancelar não deixa vestígios.
        var i = new DockItem { Kind = item.Kind, Name = item.Name, Target = item.Target, Arguments = item.Arguments, WorkingDirectory = item.WorkingDirectory, AppUserModelId = item.AppUserModelId, IconPath = item.IconPath, RunAsAdmin = item.RunAsAdmin, Color = item.Color, Glyph = item.Glyph, OpenMode = item.OpenMode, CloseOnLaunch = item.CloseOnLaunch, Widget = item.Widget };
        var o = new WidgetOptions(); if (item.Options is { } s0) { o.ShowLabel = s0.ShowLabel; o.ShowSeconds = s0.ShowSeconds; o.Use24Hours = s0.Use24Hours; o.Drive = s0.Drive; o.RefreshSeconds = s0.RefreshSeconds; o.Color = s0.Color; }
        bool ok = false; Window w = null!; var sp = new StackPanel(); var error = Ui.Text("", 12.5).Themed(TextBlock.ForegroundProperty, "Nx.Danger"); error.Visibility = Visibility.Collapsed;
        if (i.Kind == DockItemKind.Widget)
        {
            var k = i.Widget; if (k is WidgetKind.Clock or WidgetKind.Cpu or WidgetKind.Memory or WidgetKind.Disk or WidgetKind.Battery or WidgetKind.Media) sp.Children.Add(Row(k == WidgetKind.Clock ? "Mostrar data" : "Mostrar texto", Bind.Toggle(o, nameof(o.ShowLabel)))); if (k == WidgetKind.Clock) { sp.Children.Add(Row("Mostrar segundos", Bind.Toggle(o, nameof(o.ShowSeconds)))); sp.Children.Add(Row("Formato de 24 horas", Bind.Toggle(o, nameof(o.Use24Hours)))); }
            if (k == WidgetKind.Disk) sp.Children.Add(Row("Unidade", Bind.Combo(o, nameof(o.Drive), System.IO.DriveInfo.GetDrives().Select(d => (d.Name, d.Name)).DefaultIfEmpty(("C:\\", "C:\\")).ToArray()))); if (k is WidgetKind.Cpu or WidgetKind.Memory or WidgetKind.Disk or WidgetKind.Network or WidgetKind.Battery or WidgetKind.Volume) sp.Children.Add(Row("Atualizar a cada", Bind.Slider(o, nameof(o.RefreshSeconds), 1, 60, 1, v => $"{v:0} s"))); sp.Children.Add(Row("Cor de destaque", ColorPicker.Swatch(o, nameof(o.Color), true)));
        }
        else
        {
            sp.Children.Add(Field("Nome", new TextBox { MaxLength = 80 }.To(TextBox.TextProperty, i, nameof(i.Name))));
            if (i.Kind == DockItemKind.Group)
            {
                sp.Children.Add(Row("Cor", ColorPicker.Swatch(i, nameof(i.Color), true))); sp.Children.Add(Row("Exibição", Bind.Combo(i, nameof(i.OpenMode), (GroupOpenMode.Grid, "Grade"), (GroupOpenMode.List, "Lista")))); sp.Children.Add(Row("Fechar o painel ao abrir um item", Bind.Toggle(i, nameof(i.CloseOnLaunch)))); if (item.Children.Count == 0) { var m = new WrapPanel(); foreach (var (n, g, c) in DefaultSettings.GroupTemplates) { var b = Ui.Button(n, () => { i.Name = n; i.Glyph = g; i.Color = c; }, glyph: g); b.Margin = new(0, 0, 6, 6); b.Padding = new(10, 6, 10, 6); b.FontSize = 12; m.Children.Add(b); } sp.Children.Add(Field("Modelos", m)); } sp.Children.Add(Field("Ícone (automático mostra os itens do grupo)", GlyphGrid(() => i.Glyph, g => i.Glyph = g)));
            }
            else if (i.IsLaunchable)
            {
                var kinds = Bind.Combo(i, nameof(i.Kind), new[] { (DockItemKind.App, "Aplicativo"), (DockItemKind.File, "Arquivo"), (DockItemKind.Folder, "Pasta"), (DockItemKind.Url, "Endereço (URL)"), (DockItemKind.Network, "Atalho de rede"), (DockItemKind.Command, "Comando"), (DockItemKind.StoreApp, "Aplicativo do Windows") }.Where(k => k.Item1 != DockItemKind.StoreApp || i.Kind == DockItemKind.StoreApp).ToArray()); sp.Children.Add(Row("Tipo", kinds));
                if (i.Kind != DockItemKind.StoreApp) { var t = new TextBox().To(TextBox.TextProperty, i, nameof(i.Target)); var d = new DockPanel(); var b = Ui.Button("Procurar…", () => { if (i.Kind is DockItemKind.Folder or DockItemKind.Network) { var f = new Microsoft.Win32.OpenFolderDialog(); if (f.ShowDialog() == true) i.Target = f.FolderName; } else { var f = new Microsoft.Win32.OpenFileDialog { Filter = "Todos os arquivos|*.*" }; if (f.ShowDialog() == true) i.Target = f.FileName; } }); b.Margin = new(8, 0, 0, 0); DockPanel.SetDock(b, System.Windows.Controls.Dock.Right); d.Children.Add(b); d.Children.Add(t); sp.Children.Add(Field("Destino", d)); System.Windows.Automation.AutomationProperties.SetName(t, "Destino"); sp.Children.Add(Field("Argumentos", new TextBox().To(TextBox.TextProperty, i, nameof(i.Arguments)))); sp.Children.Add(Field("Iniciar em", new TextBox().To(TextBox.TextProperty, i, nameof(i.WorkingDirectory)))); }
                sp.Children.Add(Row("Sempre executar como administrador", Bind.Toggle(i, nameof(i.RunAsAdmin)))); if (i.Kind != DockItemKind.StoreApp) { sp.Children.Add(Field("Ícone desenhado (opcional)", GlyphGrid(() => i.Glyph, g => i.Glyph = g))); sp.Children.Add(Row("Cor do ícone desenhado", ColorPicker.Swatch(i, nameof(i.Color), true))); }
            }
            var im = Ui.Button("Escolher imagem…", () => { if (Dialogs.PickIcon() is { } p) i.IconPath = p; }, glyph: "image"); var cl = Ui.Button("Padrão", () => i.IconPath = ""); cl.Margin = new(8, 0, 0, 0); var pr = new StackPanel { Orientation = Orientation.Horizontal }; pr.Children.Add(im); pr.Children.Add(cl); sp.Children.Add(Row("Imagem do ícone", pr));
        }
        sp.Children.Add(error); sp.Children.Add(Dialogs.Buttons(Ui.Button("Cancelar", () => w.Close()), Ui.Button("Salvar", () =>
        {
            if (i.Kind == DockItemKind.Url && i.Target.Length > 3 && !i.Target.Contains(':') && i.Target.Contains('.')) i.Target = "https://" + i.Target.Trim(); if (i.Kind != DockItemKind.Widget && i.Name.Trim().Length == 0) i.Name = i.IsLaunchable && i.Target.Length > 0 ? ItemActions.FromPath(i.Target).Name : "Sem nome"; var v = TargetValidator.Validate(i); if (!v.Ok) { error.Text = v.Problem; error.Visibility = Visibility.Visible; return; }
            if (v.Warning is not null && i.Target != item.Target && !Dialogs.Confirm("Confirmar atalho", v.Warning, "Continuar")) return; item.Kind = i.Kind; item.Name = i.Name.Trim(); item.Target = i.Target.Trim(); item.Arguments = i.Arguments; item.WorkingDirectory = i.WorkingDirectory; item.IconPath = i.IconPath; item.RunAsAdmin = i.RunAsAdmin; item.Color = i.Color; item.Glyph = i.Glyph; item.OpenMode = i.OpenMode; item.CloseOnLaunch = i.CloseOnLaunch; if (i.Kind == DockItemKind.Widget) item.Options = o; ok = true; w.Close();
        }, "Primary").With(b => b.IsDefault = true)));
        w = Dialogs.Create(i.Kind switch { DockItemKind.Widget => WidgetCatalog.Info(i.Widget).Name, DockItemKind.Group => "Grupo", _ => "Atalho" }, new ScrollViewer { Content = sp, MaxHeight = 640, Padding = new(0, 0, 8, 0) }, 540); w.ShowDialog(); return ok;
    }
}

/// <summary>Campo que captura a combinação pressionada.</summary>
public sealed class HotkeyBox : TextBox
{
    public HotkeyBox(HotkeySettings s, string prop)
    {
        SetResourceReference(StyleProperty, typeof(TextBox)); var p = typeof(HotkeySettings).GetProperty(prop)!; Width = 210; IsReadOnly = true; Tag = "tecla"; Cursor = Cursors.Hand; TextAlignment = TextAlignment.Center; void U() => Text = (string)p.GetValue(s)! is { Length: > 0 } v ? v.Replace("Space", "Espaço").Replace("+", " + ") : "Desativado"; U(); ToolTip = "Clique e pressione a combinação. Backspace desativa."; GotKeyboardFocus += (_, _) => Text = "Pressione as teclas…"; LostKeyboardFocus += (_, _) => U();
        PreviewKeyDown += (_, e) =>
        {
            var k = e.Key == Key.System ? e.SystemKey : e.Key; if (k == Key.Tab) return; e.Handled = true; if (k is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) return; if (k == Key.Escape) { U(); Keyboard.ClearFocus(); return; } if (k is Key.Back or Key.Delete && Keyboard.Modifiers == ModifierKeys.None) { p.SetValue(s, ""); U(); Keyboard.ClearFocus(); return; }
            var m = Keyboard.Modifiers; var name = k switch { >= Key.D0 and <= Key.D9 => ((int)k - (int)Key.D0).ToString(), Key.Prior => "PageUp", Key.Next => "PageDown", Key.Return => "Enter", _ => k.ToString() }; var t = (m.HasFlag(ModifierKeys.Control) ? "Ctrl+" : "") + (m.HasFlag(ModifierKeys.Alt) ? "Alt+" : "") + (m.HasFlag(ModifierKeys.Shift) ? "Shift+" : "") + (m.HasFlag(ModifierKeys.Windows) ? "Win+" : "") + name;
            if (!Hotkey.TryParse(t, out var h)) { Text = "Use Ctrl, Alt ou Win"; return; } foreach (var q in typeof(HotkeySettings).GetProperties()) if (q.Name != prop && q.PropertyType == typeof(string) && Hotkey.TryParse((string)q.GetValue(s)!, out var other) && other == h) { Text = "Já usado em outra ação"; return; } p.SetValue(s, t); U(); Keyboard.ClearFocus();
        };
    }
}
