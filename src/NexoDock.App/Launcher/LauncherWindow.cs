using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using NexoDock.App.Controls;
using NexoDock.App.Dock;
using NexoDock.App.Services;
using NexoDock.Core;
using NexoDock.Core.Models;
using NexoDock.Core.Services;
using NexoDock.Platform;

namespace NexoDock.App.Launcher;

/// <summary>Resultado exibido: aplicativo, arquivo, configuração do Windows ou ação.</summary>
public sealed class Entry(string id, string name, string sub, DockItem? item, Action? run = null, string? glyph = null) : ObservableObject
{
    public string Id => id; public string Name => name; public string Sub => sub; public DockItem? Item => item; public Action? Run => run;
    public bool IsApp { get; init; } public string Section { get; init; } = "";
    private bool _asked; private ImageSource? _icon;
    public ImageSource? Icon
    {
        // Só carrega quando o item entra na tela.
        get { if (!_asked) { _asked = true; if (glyph is not null) _icon = IconService.Tile(glyph, Color.FromRgb(0x47, 0x51, 0x63)); else if (item is not null) Nx.Icons.LoadFor(item, s => Icon = s); } return _icon; }
        set => Set(ref _icon, value);
    }
}

public sealed class LauncherWindow : Window
{
    private static LauncherWindow? _instance; private static long _closedAt;
    public static bool IsShown => _instance is not null;

    /// <summary>Abre ou fecha. A janela é criada sob demanda e descartada ao fechar, para não reter memória.</summary>
    public static void Toggle(Anchor? a = null) => Toggle(a, false);
    /// <summary>Painel reduzido da lupa: só os programas instalados.</summary>
    public static void ToggleSearch(Anchor? a = null) => Toggle(a, true);
    private static void Toggle(Anchor? a, bool only)
    {
        if (_instance is { } w) { w.CloseAnimated(); return; }
        if (Environment.TickCount64 - _closedAt < 220) return; // o clique no ícone já o fechou ao tirar o foco
        Flyout.DismissAll();
        _instance = new(Nx.Docks.Current, a ?? Nx.Docks.Current?.LauncherAnchor(), only); _instance.Open();
    }

    private readonly TextBox _search = new(); private readonly ListBox _list = new(), _cats = new(); private readonly TextBlock _title = new(), _empty = new(); private readonly Border _root; private readonly DockWindow? _dock; private readonly Anchor? _anchor; private readonly DispatcherTimer _debounce;
    private CancellationTokenSource? _cts; private TextBlock? _hint; private bool _closing, _hold; private string _cat = "Início";
    private static LauncherSettings L => Nx.Settings.Launcher; private bool Expanded => L.Mode == LauncherMode.Expanded && !_only;

    private readonly bool _only;
    private LauncherWindow(DockWindow? dock, Anchor? a, bool only)
    {
        _only = only; _dock = dock; _anchor = a; SetResourceReference(StyleProperty, "Nx.Window"); Title = "Nexo Launcher"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; Left = Top = -20000;
        _root = new Border { BorderThickness = new(1) }.Themed(Border.BorderBrushProperty, "Nx.StrokeStrong"); Content = _root;
        _debounce = new() { Interval = TimeSpan.FromMilliseconds(180) }; _debounce.Tick += (_, _) => { _debounce.Stop(); _ = SearchFiles(); };
        _search.TextChanged += (_, _) => { if (_hint is not null) _hint.Visibility = _search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; Refresh(); _debounce.Stop(); _debounce.Start(); }; _search.Tag = "busca"; System.Windows.Automation.AutomationProperties.SetName(_search, Prompt);
        _list.MouseLeftButtonUp += (_, e) => { if (Hit(e) is { } x) Run(x, false); }; _list.MouseRightButtonUp += (_, e) => { if (Hit(e) is { } x) { _list.SelectedItem = x; Menu(x); e.Handled = true; } };
        _cats.SelectionChanged += (_, _) => { if (_cats.SelectedItem is ListBoxItem { Tag: string c }) { _cat = c; if (_search.Text.Length > 0) _search.Clear(); else Refresh(); } };
        PreviewKeyDown += OnKeys; Deactivated += (_, _) => { if (!_hold && IsLoaded) CloseAnimated(); }; Closed += (_, _) => { Nx.Apps.Changed -= OnApps; _cts?.Cancel(); _debounce.Stop(); Nx.Icons.TrimLater(); }; Nx.Apps.Changed += OnApps; Build();
    }
    private string Prompt => _only ? "Pesquisar programas instalados" : "Pesquisar aplicativos, arquivos e configurações";
    private void OnApps() { BuildCategories(); Refresh(); }

    private static Entry? Hit(MouseButtonEventArgs e) { var d = e.OriginalSource as DependencyObject; while (d is not null and not ListBoxItem) d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d); return (d as ListBoxItem)?.DataContext as Entry; }

    // ---- Montagem ----
    private void Build()
    {
        bool x = Expanded; _root.CornerRadius = new(x ? 0 : 18); if (x) { var c = Nx.Theme.Current.Surface.WithOpacity(.965); _root.Background = c.ToBrush(); _root.BorderThickness = new(0); } else { _root.SetResourceReference(Border.BackgroundProperty, "Nx.Surface"); _root.BorderThickness = new(1); }
        foreach (var e in new FrameworkElement[] { _search, _list, _cats, _title, _empty }) switch (e.Parent) { case Panel p: p.Children.Remove(e); break; case Decorator d: d.Child = null; break; }
        var g = new Grid { Margin = x ? new(0, 40, 0, 26) : new(18, 18, 18, 12), MaxWidth = x ? 1320 : double.PositiveInfinity }; g.RowDefinitions.Add(new() { Height = GridLength.Auto }); g.RowDefinitions.Add(new()); g.RowDefinitions.Add(new() { Height = GridLength.Auto });

        _search.Style = null; _search.FontSize = x ? 18 : 15; _search.BorderThickness = new(0); _search.Background = Brushes.Transparent; _search.Padding = new(4, 0, 0, 0); _search.VerticalContentAlignment = VerticalAlignment.Center; _search.SetResourceReference(ForegroundProperty, "Nx.Text"); _search.SetResourceReference(TextBox.CaretBrushProperty, "Nx.Accent"); _search.FocusVisualStyle = null;
        var hint = Ui.Text(Prompt, x ? 18 : 15, true); hint.IsHitTestVisible = false; hint.VerticalAlignment = VerticalAlignment.Center; hint.Margin = new(7, 0, 0, 0); hint.TextWrapping = TextWrapping.NoWrap; _hint = hint; hint.Visibility = _search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        var bar = new DockPanel(); bar.Children.Add(new NxIcon { Glyph = "search", Margin = new(2, 0, 10, 0) }.Themed(NxIcon.ForegroundProperty, "Nx.Muted")); var toggle = Ui.IconButton(x ? "minimize" : "maximize", x ? "Painel compacto (F11)" : "Tela expandida (F11)", SwitchMode, 16); DockPanel.SetDock(toggle, System.Windows.Controls.Dock.Right); if (!_only) bar.Children.Add(toggle); var cell = new Grid(); cell.Children.Add(hint); cell.Children.Add(_search); bar.Children.Add(cell);
        var box = new Border { CornerRadius = new(12), BorderThickness = new(1.5), Padding = new(12, 6, 6, 6), Height = x ? 56 : 48, Child = bar, MaxWidth = x ? 720 : double.PositiveInfinity, Width = x ? 720 : double.NaN }.Themed(Border.BackgroundProperty, "Nx.Card").Themed(Border.BorderBrushProperty, "Nx.StrokeStrong"); g.Children.Add(box);

        var mid = new Grid { Margin = new(0, x ? 30 : 14, 0, 10) }; mid.ColumnDefinitions.Add(new() { Width = new(_only ? 0 : x ? 240 : 198) }); mid.ColumnDefinitions.Add(new()); Grid.SetRow(mid, 1); g.Children.Add(mid);
        _cats.Margin = new(0, 0, 12, 0); KeyboardNavigation.SetTabNavigation(_cats, KeyboardNavigationMode.Once); if (!_only) { mid.Children.Add(_cats); BuildCategories(); }
        var right = new DockPanel(); Grid.SetColumn(right, 1); _title.FontSize = x ? 20 : 14; _title.FontWeight = FontWeights.SemiBold; _title.Margin = new(10, 4, 0, 10); DockPanel.SetDock(_title, System.Windows.Controls.Dock.Top); right.Children.Add(_title); var area = new Grid(); area.Children.Add(_list); _empty.HorizontalAlignment = HorizontalAlignment.Center; _empty.VerticalAlignment = VerticalAlignment.Center; _empty.SetResourceReference(TextBlock.ForegroundProperty, "Nx.Muted"); _empty.TextAlignment = TextAlignment.Center; area.Children.Add(_empty); right.Children.Add(area); mid.Children.Add(right);
        KeyboardNavigation.SetTabNavigation(_list, KeyboardNavigationMode.Once); KeyboardNavigation.SetDirectionalNavigation(_list, KeyboardNavigationMode.Contained); if (!_only) g.Children.Add(Footer(x)); _root.Child = new System.Windows.Documents.AdornerDecorator { Child = g }; Refresh();
    }

    private UIElement Footer(bool x)
    {
        var d = new DockPanel { Margin = new(x ? 0 : 4, 4, 0, 0) }; Grid.SetRow(d, 2); var r = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; DockPanel.SetDock(r, System.Windows.Controls.Dock.Right);
        void B(string gl, string tip, Action a, bool confirm = false) => r.Children.Add(Ui.IconButton(gl, tip, () => { _hold = true; Close_(); a(); }, 17).With(b => b.Margin = new(4, 0, 0, 0)));
        B("settings", "Configurações do Windows", () => Nx.TryStart("ms-settings:")); B("lock", "Bloquear sessão", PowerActions.Lock); B("moon", "Suspender", PowerActions.Sleep); B("restart", "Reiniciar", () => DockMenu.Ask("Reiniciar o computador?", "Reiniciar", PowerActions.Restart)); B("power", "Desligar", () => DockMenu.Ask("Desligar o computador?", "Desligar", PowerActions.Shutdown)); d.Children.Add(r);
        var u = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; u.Children.Add(new Image { Source = IconService.Logo, Width = 24, Height = 24, Margin = new(0, 0, 10, 0) }); u.Children.Add(Ui.Text(Environment.UserName, 13, w: FontWeights.Medium).With(t => t.VerticalAlignment = VerticalAlignment.Center)); u.Children.Add(Ui.IconButton("palette", "Configurações do Nexo Dock", () => { Close_(); Settings.SettingsWindow.Open(); }, 15).With(b => b.Margin = new(8, 0, 0, 0))); d.Children.Add(u); return d;
    }

    private void BuildCategories()
    {
        var keep = _cat; _cats.Items.Clear(); void Add(string key, string name, string glyph) { var sp = new DockPanel(); sp.Children.Add(new NxIcon { Glyph = glyph, Width = 15, Height = 15, Margin = new(0, 0, 10, 0) }); sp.Children.Add(new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis }); _cats.Items.Add(new ListBoxItem { Tag = key, Content = sp, IsSelected = key == keep, ToolTip = name.Length > 18 ? name : null }); }
        Add("Início", "Início", "star"); Add("Recentes", "Recentes", "history"); Add("Todos", "Todos os aplicativos", "grid");
        foreach (var c in L.Categories) Add("p:" + c.Id, c.Name, "folder"); foreach (var c in AppCategorizer.All) if (Nx.Apps.All.Any(a => a.Category == c)) Add("c:" + c, c, Glyph(c)); Add("Sistema:", "Ajustes do Windows", "settings");
        static string Glyph(string c) => c switch { "Desenvolvimento" => "code", "Escritório" => "briefcase", "Internet" => "globe", "Comunicação" => "mail", "Mídia" => "music", "Gráficos" => "image", "Jogos" => "gamepad", "Segurança" => "shield", "Redes e acesso remoto" => "network", "Sistema" => "wrench", _ => "apps" };
    }

    // ---- Conteúdo ----
    private static Entry App(AppEntry a) => new(a.Id, a.Name, a.Category, AppIndex.ToItem(a)) { IsApp = true };
    private static Entry Sys((string Name, string Uri, string Words) s) => new(s.Uri, s.Name, "Configurações do Windows", null, () => Nx.TryStart(s.Uri), "settings");
    private List<Entry> _files = []; private string _filesFor = "";

    private void Refresh()
    {
        var q = _search.Text.Trim(); IEnumerable<Entry> r; bool grid;
        if (_only)
        {
            grid = false; _title.Text = q.Length > 0 ? "Resultados" : $"Programas instalados ({Nx.Apps.All.Count})";
            r = (q.Length > 0 ? TextSearch.Rank(Nx.Apps.All, q, a => a.Key, a => Nx.Usage.Boost(a.Id), 40) : Nx.Apps.All.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).AsEnumerable()).Select(App);
        }
        else if (q.Length > 0)
        {
            _title.Text = "Resultados"; grid = false; var apps = TextSearch.Rank(Nx.Apps.All, q, a => a.Key, a => Nx.Usage.Boost(a.Id) + (L.Favorites.Contains(a.Id) ? 20 : 0), Expanded ? 24 : 12).Select(App);
            var sys = L.SearchSettings ? TextSearch.Rank(AppIndex.SystemSettings, q, s => TextSearch.Fold(s.Name + " " + s.Words), _ => 0, 5).Select(Sys) : [];
            var f = _filesFor.Length > 0 && q.Contains(_filesFor, StringComparison.CurrentCultureIgnoreCase) ? _files.Where(e => TextSearch.Fold(e.Name).Contains(TextSearch.Fold(q))) : []; r = apps.Concat(sys).Concat(f).Concat(Direct(q));
        }
        else
        {
            grid = true; var all = Nx.Apps.All;
            switch (_cat)
            {
                case "Início": _title.Text = "Favoritos"; var fav = L.Favorites.Select(Nx.Apps.Find).OfType<AppEntry>().ToList(); if (fav.Count == 0) { _title.Text = "Mais usados e sugestões"; fav = all.OrderByDescending(a => Nx.Usage.Boost(a.Id)).ThenBy(a => a.Category is "Sistema" or "Outros").Take(Expanded ? 28 : 16).ToList(); } r = fav.Select(App); break;
                case "Recentes": _title.Text = "Recentes"; r = Nx.Usage.Recent(24).Select(u => (u, i: ItemActions.FromUsage(u))).Where(t => t.i is not null).Select(t => new Entry(t.u.Id, t.i!.Name, $"{t.u.Last:dd/MM HH:mm}", t.i) { IsApp = Nx.Apps.Find(t.u.Id) is not null }); break;
                case "Todos": _title.Text = $"Todos os aplicativos ({all.Count})"; r = all.Select(App); break;
                case "Sistema:": _title.Text = "Ajustes do Windows"; r = AppIndex.SystemSettings.Select(Sys); grid = false; break;
                case var c when c.StartsWith("p:", StringComparison.Ordinal): var cat = L.Categories.FirstOrDefault(k => k.Id == c[2..]); _title.Text = cat?.Name ?? ""; r = (cat?.AppIds ?? []).Select(Nx.Apps.Find).OfType<AppEntry>().Select(App); break;
                default: _title.Text = _cat[2..]; r = all.Where(a => a.Category == _cat[2..]).Select(App); break;
            }
        }
        var list = r.ToList(); SetView(grid); var sel = (_list.SelectedItem as Entry)?.Id; _list.ItemsSource = list; _list.SelectedItem = list.FirstOrDefault(e => e.Id == sel) ?? (q.Length > 0 ? list.FirstOrDefault() : null); if (q.Length > 0 && list.Count > 0) { _list.SelectedIndex = 0; _list.ScrollIntoView(list[0]); }
        _empty.Text = list.Count > 0 ? "" : !Nx.Apps.Ready ? "Indexando aplicativos…" : q.Length > 0 ? _only ? "Nenhum programa encontrado." : "Nada encontrado." : _cat == "Recentes" ? "Os aplicativos que você abrir aparecerão aqui." : "Nenhum aplicativo nesta categoria.\nClique com o botão direito em um aplicativo para adicioná-lo.";
    }

    /// <summary>Caminhos e endereços digitados podem ser abertos diretamente.</summary>
    private static IEnumerable<Entry> Direct(string q)
    {
        bool path = TargetValidator.IsRooted(q) && (File.Exists(q) || Directory.Exists(q)) || TargetValidator.IsNetwork(q), url = q.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || q.StartsWith("https://", StringComparison.OrdinalIgnoreCase); if (path || url) { var i = ItemActions.FromPath(q); yield return new(q, $"Abrir {q}", path ? "Caminho" : "Endereço", i); }
    }

    private async Task SearchFiles()
    {
        var q = _search.Text.Trim(); _cts?.Cancel(); if (_only || !L.SearchFiles || q.Length < 2) return; var cts = _cts = new();
        try { var f = await AppIndex.SearchFilesAsync(q, cts.Token); if (cts.IsCancellationRequested || _closing) return; _files = f.Select(p => new Entry(p, Path.GetFileName(p), Path.GetDirectoryName(p) ?? "", ItemActions.FromPath(p, Path.GetFileName(p)))).ToList(); _filesFor = q; if (_files.Count > 0) Refresh(); }
        catch (OperationCanceledException) { } catch (Exception e) { Log.Error("Pesquisa de arquivos falhou", e); }
    }

    private bool? _grid; private bool _gridX;
    private void SetView(bool grid)
    {
        if (_grid == grid && _gridX == Expanded) return; _grid = grid; _gridX = Expanded; bool x = Expanded; double ic = x ? 56 : 40; var img = new FrameworkElementFactory(typeof(Image)); img.SetBinding(Image.SourceProperty, new Binding("Icon")); img.SetValue(WidthProperty, grid ? ic : 30.0); img.SetValue(HeightProperty, grid ? ic : 30.0); img.SetValue(RenderOptions.BitmapScalingModeProperty, BitmapScalingMode.HighQuality);
        var name = new FrameworkElementFactory(typeof(TextBlock)); name.SetBinding(TextBlock.TextProperty, new Binding("Name")); name.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis); FrameworkElementFactory p;
        if (grid) { p = new(typeof(StackPanel)); p.SetValue(WidthProperty, x ? 112.0 : 82.0); p.SetValue(HeightProperty, x ? 104.0 : 80.0); name.SetValue(TextBlock.TextAlignmentProperty, TextAlignment.Center); name.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap); name.SetValue(MarginProperty, new Thickness(0, 7, 0, 0)); name.SetValue(MaxHeightProperty, 32.0); name.SetValue(TextBlock.FontSizeProperty, x ? 12.5 : 11.5); p.AppendChild(img); p.AppendChild(name); }
        else { p = new(typeof(DockPanel)); img.SetValue(DockPanel.DockProperty, System.Windows.Controls.Dock.Left); img.SetValue(MarginProperty, new Thickness(0, 0, 12, 0)); p.AppendChild(img); var s = new FrameworkElementFactory(typeof(StackPanel)); s.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center); name.SetValue(TextBlock.FontWeightProperty, FontWeights.Medium); var sub = new FrameworkElementFactory(typeof(TextBlock)); sub.SetBinding(TextBlock.TextProperty, new Binding("Sub")); sub.SetValue(TextBlock.FontSizeProperty, 11.5); sub.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis); sub.SetResourceReference(TextBlock.ForegroundProperty, "Nx.Muted"); s.AppendChild(name); s.AppendChild(sub); p.AppendChild(s); }
        _list.ItemTemplate = new DataTemplate { VisualTree = p }; var panel = new FrameworkElementFactory(grid ? typeof(WrapPanel) : typeof(VirtualizingStackPanel)); _list.ItemsPanel = new ItemsPanelTemplate(panel); _list.SetValue(TextSearchEnabled, false);
        var st = new Style(typeof(ListBoxItem), (Style)FindResource(typeof(ListBoxItem))); st.Setters.Add(new Setter(System.Windows.Automation.AutomationProperties.NameProperty, new Binding("Name"))); st.Setters.Add(new Setter(ToolTipProperty, new Binding("Name"))); if (grid) st.Setters.Add(new Setter(PaddingProperty, new Thickness(x ? 8 : 5, 9, x ? 8 : 5, 5))); _list.ItemContainerStyle = st;
    }
    private static readonly DependencyProperty TextSearchEnabled = ItemsControl.IsTextSearchEnabledProperty;

    // ---- Teclado ----
    private void OnKeys(object s, KeyEventArgs e)
    {
        bool inSearch = _search.IsKeyboardFocused, inList = _list.IsKeyboardFocusWithin;
        switch (e.Key)
        {
            case Key.Escape: e.Handled = true; if (_search.Text.Length > 0) { _search.Clear(); _search.Focus(); } else CloseAnimated(); return;
            case Key.F11: e.Handled = true; SwitchMode(); return;
            case Key.Enter when _list.SelectedItem is Entry x && (inSearch || inList): e.Handled = true; Run(x, Keyboard.Modifiers.HasFlag(ModifierKeys.Control)); return;
            case Key.Apps when _list.SelectedItem is Entry y: e.Handled = true; Menu(y); return;
            case Key.Down or Key.Up when inSearch && _list.Items.Count > 0: e.Handled = true; if ((_only || _search.Text.Length > 0) && _grid == false) _list.SelectedIndex = Math.Clamp(_list.SelectedIndex + (e.Key == Key.Down ? 1 : -1), 0, _list.Items.Count - 1); else if (_list.SelectedIndex < 0) _list.SelectedIndex = 0; _list.ScrollIntoView(_list.SelectedItem); if (_grid == true) FocusSelected(); return;
            case Key.Up when inList && FirstRow(): e.Handled = true; _search.Focus(); return;
        }
        // Digitar em qualquer lugar volta para a pesquisa.
        if (!inSearch && Keyboard.Modifiers is ModifierKeys.None or ModifierKeys.Shift && (e.Key is >= Key.A and <= Key.Z or >= Key.D0 and <= Key.D9 or Key.Back)) { _search.Focus(); _search.CaretIndex = _search.Text.Length; }
    }
    private bool FirstRow() { if (_list.ItemContainerGenerator.ContainerFromIndex(_list.SelectedIndex) is not FrameworkElement c || _list.ItemContainerGenerator.ContainerFromIndex(0) is not FrameworkElement f) return _list.SelectedIndex <= 0; return Math.Abs(c.TranslatePoint(new(), _list).Y - f.TranslatePoint(new(), _list).Y) < 2; }
    private void FocusSelected() { _list.UpdateLayout(); (_list.ItemContainerGenerator.ContainerFromIndex(_list.SelectedIndex) as ListBoxItem)?.Focus(); }

    // ---- Ações ----
    private void Run(Entry x, bool admin)
    {
        _hold = true; Close_(); if (x.Run is not null) { x.Run(); return; }
        if (x.Item is { } i) { if (Nx.Settings.ActiveProfile.Main.Items.FirstOrDefault(d => d.IsLaunchable && (d.AppUserModelId.Length > 0 && d.AppUserModelId == i.AppUserModelId || d.Target.Length > 0 && d.Target.Equals(i.Target, StringComparison.OrdinalIgnoreCase))) is { } pinned && _dock is not null && !admin) _dock.Launch(pinned); else ItemActions.Launch(i, admin); }
    }

    private void Menu(Entry x)
    {
        var m = new ContextMenu(); m.Items.Add(Ui.Menu("Abrir", "external", () => Run(x, false)));
        if (x.Item is { } i)
        {
            if (ItemActions.CanElevate(i)) m.Items.Add(Ui.Menu("Executar como administrador", "shield", () => Run(x, true))); if (ItemActions.LocationOf(i) is { } loc) m.Items.Add(Ui.Menu("Abrir localização do arquivo", "folder", () => { Close_(); ItemActions.OpenLocation(loc); })); m.Items.Add(new Separator());
            m.Items.Add(Ui.Menu("Fixar na dock", "pin", () => { var d = Nx.Settings.ActiveProfile.Main.Items; int at = d.ToList().FindLastIndex(k => k.IsLaunchable || k.Kind == DockItemKind.Group) + 1; d.Insert(at == 0 ? d.Count : at, DockWindow.Pinned(i)); Toast.Show($"{i.Name} fixado na dock.", "pin"); }));
            if (x.IsApp)
            {
                bool f = L.Favorites.Contains(x.Id); m.Items.Add(Ui.Menu(f ? "Remover dos favoritos" : "Adicionar aos favoritos", "star", () => { if (f) L.Favorites.Remove(x.Id); else L.Favorites.Add(x.Id); Refresh(); }));
                var c = Ui.Menu("Categorias personalizadas", "folder", null); foreach (var k in L.Categories) c.Items.Add(Ui.Menu(k.Name, null, () => { if (!k.AppIds.Remove(x.Id)) k.AppIds.Add(x.Id); Refresh(); }).With(o => o.IsChecked = k.AppIds.Contains(x.Id))); if (c.Items.Count > 0) c.Items.Add(new Separator());
                c.Items.Add(Ui.Menu("Nova categoria…", "plus", () => { _hold = true; if (Dialogs.Prompt("Nova categoria", "Nome da categoria", "Minha categoria") is { } n) { L.Categories.Add(new() { Name = n, AppIds = [x.Id] }); BuildCategories(); } _hold = false; Activate(); })); if (_cat.StartsWith("p:", StringComparison.Ordinal)) c.Items.Add(Ui.Menu("Excluir esta categoria", "trash", () => { if (L.Categories.FirstOrDefault(k => "p:" + k.Id == _cat) is { } del) L.Categories.Remove(del); _cat = "Início"; BuildCategories(); Refresh(); })); m.Items.Add(c);
            }
        }
        _hold = true; m.Closed += (_, _) => { _hold = false; if (!_closing) { Activate(); _search.Focus(); } }; m.PlacementTarget = this; m.IsOpen = true;
    }

    private void SwitchMode() { if (_only) return; L.Mode = Expanded ? LauncherMode.Compact : LauncherMode.Expanded; _grid = null; Build(); Position(); _search.Focus(); }

    private void Open() { WindowFx.HideFromSwitcher(this, false); Position(); Show(); Position(); WindowFx.Enter(_root, _anchor?.Side ?? DockSide.Bottom); Activate(); WindowTracker.Activate(new WindowInteropHelper(this).Handle); _search.Focus(); Keyboard.Focus(_search); }

    private void Position()
    {
        var m = _dock?.Monitor ?? Monitors.All().First(k => k.Primary); double s = m.Scale; var h = new WindowInteropHelper(this).EnsureHandle(); var b = m.Bounds;
        if (Expanded) { Native.SetWindowPos(h, Native.HWND_TOPMOST, b.Left, b.Top, b.Width, b.Height, Native.SWP_NOACTIVATE); return; }
        Width = Math.Min(_only ? 480 : 720, b.Width / s - 24); Height = Math.Min(_only ? 500 : 620, b.Height / s - 130); int cx = (int)(Width * s), cy = (int)(Height * s); var a = _anchor ?? new(new() { Left = (b.Left + b.Right) / 2, Right = (b.Left + b.Right) / 2, Top = b.Bottom, Bottom = b.Bottom }, DockSide.Bottom, b, s); var r = a.Rect; int g = (int)(12 * s), px = (r.Left + r.Right - cx) / 2, py = (r.Top + r.Bottom - cy) / 2, x, y;
        (x, y) = a.Side switch { DockSide.Bottom => (px, r.Top - cy - g), DockSide.Top => (px, r.Bottom + g), DockSide.Left => (r.Right + g, py), _ => (r.Left - cx - g, py) }; x = Math.Clamp(x, b.Left + 8, Math.Max(b.Left + 8, b.Right - cx - 8)); y = Math.Clamp(y, b.Top + 8, Math.Max(b.Top + 8, b.Bottom - cy - 8)); Native.SetWindowPos(h, Native.HWND_TOPMOST, x, y, cx, cy, Native.SWP_NOACTIVATE);
    }

    private void Close_() { if (_closing) return; _closing = true; _instance = null; _closedAt = Environment.TickCount64; Close(); }
    private void CloseAnimated()
    {
        if (_closing) return; if (Nx.Motion == AnimationLevel.Off) { Close_(); return; }
        _closing = true; _instance = null; _closedAt = Environment.TickCount64; var f = new DoubleAnimation(0, TimeSpan.FromMilliseconds(110 / Nx.Speed)); f.Completed += (_, _) => Close(); _root.BeginAnimation(OpacityProperty, f);
    }
}
