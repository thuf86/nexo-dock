using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NexoDock.App.Controls;
using NexoDock.App.Dock;
using NexoDock.App.Services;
using NexoDock.Core;
using NexoDock.Core.Models;

namespace NexoDock.App.Widgets;

public static class WidgetCatalog
{
    public static readonly (WidgetKind Kind, (string Name, string Glyph) Info)[] All = [(WidgetKind.Clock, ("Relógio", "clock")), (WidgetKind.Calendar, ("Calendário", "calendar")), (WidgetKind.Battery, ("Bateria", "battery")), (WidgetKind.Volume, ("Volume", "volume")), (WidgetKind.Network, ("Rede", "wifi")), (WidgetKind.Cpu, ("Uso da CPU", "cpu")), (WidgetKind.Memory, ("Uso da memória", "memory")), (WidgetKind.Disk, ("Espaço em disco", "disk")), (WidgetKind.Media, ("Controle de mídia", "music")), (WidgetKind.Clipboard, ("Área de transferência", "clipboard")), (WidgetKind.Notifications, ("Notificações", "bell")), (WidgetKind.SystemTray, ("Bandeja do sistema", "tray"))];
    public static (string Name, string Glyph) Info(WidgetKind k) => All.First(a => a.Kind == k).Info;
}

/// <summary>Estado, desenho e clique de um widget. O desenho só é refeito quando o conteúdo muda.</summary>
public sealed class WidgetView(DockItem item)
{
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR"); private string _sig = ""; private string _main = "", _sub = "", _glyph = ""; private double? _ratio;
    private WidgetOptions O => item.Options ??= new(); private bool Label => O.ShowLabel;
    public string Tooltip { get; private set; } = item.Name;

    public bool Update()
    {
        var n = DateTime.Now; _ratio = null; _sub = ""; _main = ""; _glyph = WidgetCatalog.Info(item.Widget).Glyph;
        switch (item.Widget)
        {
            case WidgetKind.Clock: _main = n.ToString((O.Use24Hours ? "HH:mm" : "h:mm") + (O.ShowSeconds ? ":ss" : ""), Br); _sub = Label ? n.ToString("ddd, d MMM", Br).Replace(".", "") : ""; Tooltip = Cap(n.ToString("D", Br)); break;
            case WidgetKind.Calendar: _main = n.Day.ToString(Br); _sub = n.ToString("MMM", Br).Replace(".", "").ToUpper(Br); Tooltip = Cap(n.ToString("D", Br)); break;
            case WidgetKind.Battery: var b = WidgetData.Battery; _ratio = b.Present ? b.Percent / 100.0 : null; _main = b.Present ? $"{b.Percent}%" : "CA"; _glyph = b.Charging || !b.Present ? "charging" : "battery"; Tooltip = b.Present ? $"Bateria: {b.Percent}%{(b.Charging ? ", carregando" : b.MinutesLeft > 0 ? $", {b.MinutesLeft / 60} h {b.MinutesLeft % 60:00} min restantes" : "")}" : "Sem bateria: ligado na tomada"; break;
            case WidgetKind.Volume: var v = WidgetData.Volume; _glyph = v is null || v.Value.Muted || v.Value.Level < .005 ? "mute" : v.Value.Level < .5 ? "volumelow" : "volume"; Tooltip = v is null ? "Nenhum dispositivo de áudio" : v.Value.Muted ? "Volume: mudo" : $"Volume: {v.Value.Level:P0}"; break;
            case WidgetKind.Network: _glyph = !WidgetData.Online ? "wifioff" : WidgetData.NetType == "wifi" ? "wifi" : "ethernet"; Tooltip = WidgetData.Online ? $"{WidgetData.NetName}: ↓ {Rate(WidgetData.Down)}  ↑ {Rate(WidgetData.Up)}" : "Sem conexão de rede"; break;
            case WidgetKind.Cpu: _ratio = WidgetData.Cpu / 100; _main = $"{WidgetData.Cpu:0}%"; Tooltip = $"CPU: {_main}"; break;
            case WidgetKind.Memory: _ratio = WidgetData.MemPct / 100; _main = $"{WidgetData.MemPct:0}%"; Tooltip = $"Memória: {WidgetData.MemUsed:0.0} de {WidgetData.MemTotal:0.0} GB"; break;
            case WidgetKind.Disk: lock (WidgetData.Disks) if (WidgetData.Disks.TryGetValue(O.Drive, out var d)) { _ratio = d.Pct / 100; _main = $"{d.Pct:0}%"; Tooltip = $"{O.Drive} {d.Free:0} GB livres de {d.Total:0} GB"; } else { _main = "—"; Tooltip = $"Unidade {O.Drive} indisponível"; } break;
            case WidgetKind.Media: var m = WidgetData.Media; _glyph = m is null ? "music" : m.Playing ? "pause" : "play"; _main = m is null ? "" : m.Title; _sub = m?.Artist ?? ""; Tooltip = m is null ? "Nada em reprodução" : $"{m.Title}{(m.Artist.Length > 0 ? " — " + m.Artist : "")}"; break;
            case WidgetKind.Clipboard: Tooltip = $"Área de transferência: {WidgetData.Clips.Count} {(WidgetData.Clips.Count == 1 ? "item" : "itens")}"; break;
            case WidgetKind.Notifications: Tooltip = "Central de notificações"; break;
            case WidgetKind.SystemTray: Tooltip = "Mostrar bandeja do Windows"; break;
        }
        var sig = $"{_main}|{_sub}|{_glyph}|{_ratio:0.00}|{Label}|{O.Color}"; if (sig == _sig) return false; _sig = sig; return true;
    }
    private static string Cap(string s) => char.ToUpper(s[0], Br) + s[1..];
    public static string Rate(double b) => b >= 1048576 ? $"{b / 1048576:0.0} MB/s" : $"{b / 1024:0} KB/s";
    private bool Gauge => item.Widget is WidgetKind.Cpu or WidgetKind.Memory or WidgetKind.Disk or WidgetKind.Battery;

    public double Measure(double s, bool horizontal)
    {
        if (_sig.Length == 0) Update(); if (!horizontal) return item.Widget is WidgetKind.Clock ? s * .86 : Gauge && Label ? s * 1.12 : s * .9;
        return Math.Ceiling(item.Widget switch
        {
            // Largura calculada com dígitos fixos para a dock não "respirar" a cada minuto.
            WidgetKind.Clock => Math.Max(T(O.ShowSeconds ? "00:00:00" : "00:00", s * .33, true).Width, Label ? T("Qua, 30 mmm", s * .23, false).Width : 0) + 14,
            WidgetKind.Media when Label && _main.Length > 0 => s * .8 + Math.Min(120, Math.Max(T(_main, s * .25, true).Width, T(_sub, s * .22, false).Width)) + 10,
            _ when Gauge && Label => s * .66 + T("100%", s * .27, true).Width + 10,
            _ => s * .8
        });
    }
    private static FormattedText T(string t, double size, bool bold, Brush? b = null, double dpi = 1) => DockSurface.Text(t, size, b ?? Brushes.White, bold ? FontWeights.SemiBold : FontWeights.Medium, dpi);

    public void Draw(DrawingContext dc, double len, double s, bool horiz, Palette p, double dpi)
    {
        if (_sig.Length == 0) Update(); var text = p.Text.ToBrush(); var soft = p.Text.WithOpacity(.68).ToBrush(); var acc = O.Color.Length > 0 && Rgba.TryParse(O.Color, out var c) ? c : p.Accent; var accent = acc.ToBrush(); void Center(FormattedText t, double x, double y) => dc.DrawText(t, new Point(x - t.Width / 2, y - t.Height / 2));
        switch (item.Widget)
        {
            case WidgetKind.Clock:
                double z = horiz ? s * .33 : Math.Min(s * .33, s * .94 / Math.Max(1, _main.Length) * 1.75); if (_sub.Length > 0) { Center(T(_main, z, true, text, dpi), 0, -s * .16); var sub = horiz ? _sub : _sub.Split(", ")[^1]; Center(T(sub, s * .23, false, soft, dpi), 0, s * .2); } else Center(T(_main, z * 1.12, true, text, dpi), 0, 0); break;
            case WidgetKind.Calendar:
                double w = s * .74; var r = new Rect(-w / 2, -w / 2, w, w); double k = w * .2; dc.DrawRoundedRectangle(p.Text.WithOpacity(.1).ToBrush(), null, r, k, k); dc.PushClip(new RectangleGeometry(r, k, k)); dc.DrawRectangle(accent, null, new Rect(r.X, r.Y, w, w * .34)); dc.Pop(); Center(T(_sub, s * .17, true, acc.ReadableOn().ToBrush(), dpi), 0, r.Y + w * .17); Center(T(_main, s * .33, true, text, dpi), 0, r.Y + w * .67); break;
            case WidgetKind.Media when horiz && Label && _main.Length > 0:
                double x0 = -len / 2 + s * .36; Round(x0, s * .6); Glyphs.Draw(dc, _glyph, accent, new Rect(x0 - s * .15, -s * .15, s * .3, s * .3), 2.2); foreach (var (t, y) in new[] { (T(_main, s * .25, true, text, dpi), _sub.Length > 0 ? -s * .15 : 0), (T(_sub, s * .22, false, soft, dpi), s * .17) }) { if (t.Text.Length == 0) continue; t.MaxTextWidth = Math.Max(20, len - s * .8); t.MaxLineCount = 1; t.Trimming = TextTrimming.CharacterEllipsis; dc.DrawText(t, new Point(x0 + s * .4, y - t.Height / 2)); } break;
            default:
                if (Gauge)
                {
                    double d = s * .6, cx = horiz && Label ? -len / 2 + d / 2 + 3 : 0, cy = !horiz && Label ? -s * .17 : 0, th = Math.Max(2.5, s * .065); dc.DrawEllipse(null, new Pen(p.Text.WithOpacity(.16).ToBrush(), th), new Point(cx, cy), d / 2, d / 2);
                    if (_ratio is { } q && q > .005) { q = Math.Min(q, .9999); double a = q * 2 * Math.PI - Math.PI / 2; var g = new StreamGeometry(); using (var o = g.Open()) { o.BeginFigure(new Point(cx, cy - d / 2), false, false); o.ArcTo(new Point(cx + Math.Cos(a) * d / 2, cy + Math.Sin(a) * d / 2), new Size(d / 2, d / 2), 0, q > .5, SweepDirection.Clockwise, true, false); } bool warn = item.Widget == WidgetKind.Battery ? q < .16 : q > .9; dc.DrawGeometry(null, new Pen(warn ? new SolidColorBrush(Color.FromRgb(0xF8, 0x71, 0x71)) : accent, th) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, g); }
                    Glyphs.Draw(dc, _glyph, text, new Rect(cx - d * .25, cy - d * .25, d * .5, d * .5), 2); if (Label) { var t = T(_main, horiz ? s * .27 : s * .23, true, text, dpi); if (horiz) dc.DrawText(t, new Point(cx + d / 2 + 6, -t.Height / 2)); else Center(t, 0, cy + d / 2 + t.Height * .55 + 1); }
                }
                else { double g = s * .46; Glyphs.Draw(dc, _glyph, O.Color.Length > 0 ? accent : text, new Rect(-g / 2, -g / 2, g, g), 1.9); if (item.Widget == WidgetKind.Volume && WidgetData.Volume is { Muted: false } v) { double bw = s * .44; dc.DrawRoundedRectangle(p.Text.WithOpacity(.18).ToBrush(), null, new Rect(-bw / 2, s * .34, bw, 2.5), 1.2, 1.2); dc.DrawRoundedRectangle(accent, null, new Rect(-bw / 2, s * .34, Math.Max(2.5, bw * v.Level), 2.5), 1.2, 1.2); } }
                break;
        }
        void Round(double cx, double d) => dc.DrawEllipse(p.Text.WithOpacity(.1).ToBrush(), null, new Point(cx, 0), d / 2, d / 2);
    }

    // ---- Clique: devolve o painel a exibir, ou nulo se a ação for direta ----
    public UIElement? Click(DockWindow w, ItemVisual v)
    {
        switch (item.Widget)
        {
            case WidgetKind.SystemTray: Nx.Integration.Peek(); return null;
            case WidgetKind.Notifications: Nx.TryStart("ms-actioncenter:"); return null;
            case WidgetKind.Clock or WidgetKind.Calendar: return new CalendarPanel();
            case WidgetKind.Volume: return Volume();
            case WidgetKind.Media: return Media();
            case WidgetKind.Clipboard: return Clipboard();
            case WidgetKind.Network: return Info("Rede", WidgetData.Online ? [("Conexão", WidgetData.NetName), ("Endereço IP", WidgetData.IpAddress()), ("Recebendo", Rate(WidgetData.Down)), ("Enviando", Rate(WidgetData.Up))] : [("Estado", "Desconectado")], "Configurações de rede", "ms-settings:network-status");
            case WidgetKind.Battery: return Info("Energia", [("Estado", Tooltip)], "Configurações de energia", "ms-settings:powersleep");
            case WidgetKind.Cpu or WidgetKind.Memory: return Info("Desempenho", [("CPU", $"{(WidgetData.Cpu > 0 ? WidgetData.Cpu : new Platform.CpuMeter().Read()):0}%"), ("Memória", $"{Platform.SystemStats.Memory().UsedGb:0.0} de {Platform.SystemStats.Memory().TotalGb:0.0} GB"), ("Processadores lógicos", Environment.ProcessorCount.ToString(Br)), ("Ligado há", $"{TimeSpan.FromMilliseconds(Environment.TickCount64):d' d 'hh' h 'mm' min'}")], "Gerenciador de Tarefas", "taskmgr.exe");
            default: return Info("Armazenamento", System.IO.DriveInfo.GetDrives().Where(d => { try { return d.IsReady && d.TotalSize > 0; } catch (System.IO.IOException) { return false; } }).Take(8).Select(d => ($"{d.Name} {d.VolumeLabel}".Trim(), $"{d.AvailableFreeSpace / 1073741824.0:0} GB livres de {d.TotalSize / 1073741824.0:0} GB")).ToArray(), "Configurações de armazenamento", "ms-settings:storagesense");
        }
    }

    private static StackPanel Info(string title, (string, string)[] rows, string action, string uri)
    {
        var s = new StackPanel { Width = 290, Margin = new(4) }; s.Children.Add(Ui.Text(title, 15, w: FontWeights.SemiBold).With(t => t.Margin = new(0, 0, 0, 10)));
        foreach (var (a, b) in rows) { var d = new DockPanel { Margin = new(0, 5, 0, 5) }; var l = Ui.Text(a, 12.5, true); DockPanel.SetDock(l, System.Windows.Controls.Dock.Left); d.Children.Add(l); d.Children.Add(Ui.Text(b, 12.5, w: FontWeights.Medium).With(t => { t.TextAlignment = TextAlignment.Right; t.Margin = new(16, 0, 0, 0); })); s.Children.Add(d); }
        s.Children.Add(Ui.Button(action, () => { Flyout.DismissAll(); Nx.TryStart(uri); }, glyph: "external").With(b => b.Margin = new(0, 12, 0, 0))); return s;
    }

    private static UIElement Volume()
    {
        if (WidgetData.Volume is not { } v) return Info("Volume", [("Estado", "Nenhum dispositivo de áudio")], "Configurações de som", "ms-settings:sound");
        var s = new StackPanel { Width = 290, Margin = new(4) }; var pct = Ui.Text($"{v.Level:P0}", 13, w: FontWeights.SemiBold); pct.Width = 44; pct.TextAlignment = TextAlignment.Right; pct.VerticalAlignment = VerticalAlignment.Center; s.Children.Add(Ui.Text("Volume", 15, w: FontWeights.SemiBold).With(t => t.Margin = new(0, 0, 0, 8))); var d = new DockPanel(); Button mute = null!; void Icon() => ((NxIcon)mute.Content).Glyph = WidgetData.Volume is { Muted: false } ? "volume" : "mute"; mute = Ui.IconButton("volume", "Ativar ou desativar mudo", () => { WidgetData.ToggleMute(); Icon(); }, 18); Icon(); DockPanel.SetDock(mute, System.Windows.Controls.Dock.Left); DockPanel.SetDock(pct, System.Windows.Controls.Dock.Right); d.Children.Add(mute); d.Children.Add(pct);
        var sl = new Slider { Maximum = 1, Value = v.Level, SmallChange = .02, LargeChange = .1, VerticalAlignment = VerticalAlignment.Center, Margin = new(6, 0, 0, 0) }; System.Windows.Automation.AutomationProperties.SetName(sl, "Volume"); sl.ValueChanged += (_, e) => { WidgetData.SetVolume(e.NewValue); pct.Text = $"{e.NewValue:P0}"; Icon(); }; d.Children.Add(sl); s.Children.Add(d); s.Children.Add(Ui.Button("Configurações de som", () => { Flyout.DismissAll(); Nx.TryStart("ms-settings:sound"); }, glyph: "external").With(b => b.Margin = new(0, 12, 0, 0))); return s;
    }

    private static UIElement Media()
    {
        var s = new StackPanel { Width = 290, Margin = new(4) }; var m = WidgetData.Media; s.Children.Add(Ui.Text(m is { Title.Length: > 0 } ? m.Title : "Nada em reprodução", 15, w: FontWeights.SemiBold).With(t => t.TextAlignment = TextAlignment.Center)); s.Children.Add(Ui.Text(m is { Artist.Length: > 0 } ? m.Artist : m is null ? "Os botões enviam os comandos multimídia do Windows." : "", 12.5, true).With(t => { t.TextAlignment = TextAlignment.Center; t.Margin = new(0, 3, 0, 12); }));
        var r = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; r.Children.Add(Ui.IconButton("previous", "Faixa anterior", WidgetData.Previous, 20)); r.Children.Add(Ui.IconButton(m is { Playing: true } ? "pause" : "play", "Reproduzir ou pausar", WidgetData.PlayPause, 26).With(b => b.Margin = new(12, 0, 12, 0))); r.Children.Add(Ui.IconButton("next", "Próxima faixa", WidgetData.Next, 20)); s.Children.Add(r); return s;
    }

    private static UIElement Clipboard()
    {
        var s = new StackPanel { Width = 320, Margin = new(4) }; s.Children.Add(Ui.Text("Área de transferência", 15, w: FontWeights.SemiBold)); s.Children.Add(Ui.Text("Guardada só na memória e apagada ao fechar o Nexo Dock.", 11.5, true).With(t => t.Margin = new(0, 3, 0, 10)));
        var l = new StackPanel(); foreach (var c in WidgetData.Clips) { var one = c.Trim().ReplaceLineEndings(" "); var b = new Button { Style = (Style)Application.Current.FindResource("Ghost"), HorizontalContentAlignment = HorizontalAlignment.Left, Content = Ui.Text(one.Length > 110 ? one[..110] + "…" : one, 12.5).With(t => t.MaxHeight = 36) }; b.Click += (_, _) => { try { System.Windows.Clipboard.SetText(c); Toast.Show("Copiado.", "check"); } catch (System.Runtime.InteropServices.COMException) { Toast.Show("A área de transferência está em uso por outro programa.", "warning"); } Flyout.DismissAll(); }; l.Children.Add(b); }
        if (l.Children.Count == 0) l.Children.Add(Ui.Text("Os textos que você copiar aparecerão aqui.", 12.5, true)); s.Children.Add(new ScrollViewer { Content = l, MaxHeight = 340 }); if (WidgetData.Clips.Count > 0) s.Children.Add(Ui.Button("Limpar", () => { WidgetData.Clips.Clear(); Flyout.DismissAll(); }, "Ghost", "trash").With(b => b.HorizontalAlignment = HorizontalAlignment.Left)); return s;
    }
}

public sealed class CalendarPanel : StackPanel
{
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR"); private DateTime _m = new(DateTime.Today.Year, DateTime.Today.Month, 1); private readonly StackPanel _b = new();
    public CalendarPanel() { Width = 280; Margin = new(4); var d = DateTime.Now.ToString("dddd, d 'de' MMMM", Br); Children.Add(Ui.Text(DateTime.Now.ToString("HH:mm", Br), 30, w: FontWeights.SemiBold)); Children.Add(Ui.Text(char.ToUpper(d[0], Br) + d[1..], 13, true).With(t => t.Margin = new(0, 0, 0, 12))); Children.Add(_b); Build(); MouseWheel += (_, e) => { _m = _m.AddMonths(e.Delta > 0 ? -1 : 1); Build(); }; }
    private void Build()
    {
        _b.Children.Clear(); var h = new DockPanel { Margin = new(0, 0, 0, 6) }; var n = Ui.IconButton("right", "Próximo mês", () => { _m = _m.AddMonths(1); Build(); }, 14); var p = Ui.IconButton("left", "Mês anterior", () => { _m = _m.AddMonths(-1); Build(); }, 14); DockPanel.SetDock(n, System.Windows.Controls.Dock.Right); DockPanel.SetDock(p, System.Windows.Controls.Dock.Right); h.Children.Add(n); h.Children.Add(p); var t = _m.ToString("MMMM 'de' yyyy", Br); h.Children.Add(Ui.Text(char.ToUpper(t[0], Br) + t[1..], 13.5, w: FontWeights.SemiBold).With(x => x.VerticalAlignment = VerticalAlignment.Center)); _b.Children.Add(h);
        var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 7 }; foreach (var d in "DSTQQSS") g.Children.Add(Ui.Text(d.ToString(), 11, true).With(x => { x.TextAlignment = TextAlignment.Center; x.Margin = new(0, 4, 0, 6); })); var f = _m.AddDays(-(int)_m.DayOfWeek);
        for (int i = 0; i < 42; i++) { var d = f.AddDays(i); bool today = d == DateTime.Today; var x = Ui.Text(d.Day.ToString(Br), 12.5, d.Month != _m.Month, today ? FontWeights.Bold : null); x.HorizontalAlignment = HorizontalAlignment.Center; x.VerticalAlignment = VerticalAlignment.Center; if (d.Month != _m.Month) x.Opacity = .5; var c = new Border { Width = 32, Height = 32, CornerRadius = new(16), Child = x }; if (today) { c.SetResourceReference(Border.BackgroundProperty, "Nx.Accent"); x.SetResourceReference(TextBlock.ForegroundProperty, "Nx.OnAccent"); } g.Children.Add(c); } _b.Children.Add(g);
    }
}
