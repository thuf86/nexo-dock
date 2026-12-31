using System.Windows;
using System.Windows.Controls;
using NexoDock.App.Controls;
using NexoDock.App.Services;
using NexoDock.App.Settings;
using NexoDock.Core.Models;
using NexoDock.Core.Services;
using NexoDock.Platform;

namespace NexoDock.App.Dock;

/// <summary>Menus de contexto. Só aparecem opções que fazem sentido para o item.</summary>
public static class DockMenu
{
    public static ContextMenu Build(DockWindow w, ItemVisual? v)
    {
        var m = new ContextMenu();
        if (v is not null) ForItem(m, w, v); else ForDock(m, w);
        return m;
    }

    private static void ForItem(ContextMenu m, DockWindow w, ItemVisual v)
    {
        var i = v.Item; var items = w.Definition.Items; void Add(object o) => m.Items.Add(o); void Sep() { if (m.Items.Count > 0 && m.Items[^1] is not Separator) Add(new Separator()); }
        if (i.IsLaunchable)
        {
            Add(Ui.Menu(v.Windows.Count > 0 ? "Alternar para" : "Abrir", "external", () => { if (v.Windows.Count > 0) WindowTracker.Activate(v.Windows[0].Handle); else w.Launch(i); }));
            if (i.Kind is DockItemKind.App or DockItemKind.StoreApp && v.Windows.Count > 0) Add(Ui.Menu("Abrir nova janela", "window", () => w.Launch(i)));
            if (ItemActions.CanElevate(i)) Add(Ui.Menu("Executar como administrador", "shield", () => w.Launch(i, true)));
            if (v.Windows.Count > 0)
            {
                Sep(); var sub = Ui.Menu($"Janelas abertas ({v.Windows.Count})", "copy", null);
                foreach (var x in v.Windows) sub.Items.Add(Ui.Menu(x.Title.Length > 48 ? x.Title[..48] + "…" : x.Title, "window", () => WindowTracker.Activate(x.Handle)));
                sub.Items.Add(new Separator());
                sub.Items.Add(Ui.Menu("Minimizar todas", "minimize", () => { foreach (var x in v.Windows) WindowTracker.Minimize(x.Handle); }));
                sub.Items.Add(Ui.Menu("Restaurar todas", "maximize", () => { foreach (var x in v.Windows) WindowTracker.Activate(x.Handle); }));
                Add(sub); Add(Ui.Menu(v.Windows.Count > 1 ? $"Fechar aplicativo ({v.Windows.Count} janelas)" : "Fechar aplicativo", "close", () => ItemActions.CloseAll(i)));
            }
            Sep();
        }
        switch (i.Kind)
        {
            case DockItemKind.Launcher: Add(Ui.Menu("Abrir o Nexo Launcher", "grid", () => Launcher.LauncherWindow.Toggle(w.AnchorOf(v)))); Add(Ui.Menu("Configurações do Nexo Dock", "settings", () => SettingsWindow.Open())); Sep(); Power(m); Sep(); break;
            case DockItemKind.Search: Add(Ui.Menu("Pesquisar programas", "search", () => Launcher.LauncherWindow.ToggleSearch(w.AnchorOf(v)))); Add(Ui.Menu("Abrir o Nexo Launcher", "grid", () => Launcher.LauncherWindow.Toggle(w.AnchorOf(v)))); Sep(); break;
            case DockItemKind.RecycleBin:
                var (n, bytes) = RecycleBin.Query(); Add(Ui.Menu("Abrir", "external", () => Nx.TryStart("explorer.exe", "shell:RecycleBinFolder")));
                Add(Ui.Menu(n == 0 ? "A Lixeira está vazia" : $"Esvaziar Lixeira ({n} {(n == 1 ? "item" : "itens")}, {bytes / 1048576.0:0.#} MB)", "trash", () => { RecycleBin.Empty(Nx.Messages.Handle); Nx.Docks.PollRecycle(); }, n > 0)); Sep(); break;
            case DockItemKind.Group: Add(Ui.Menu("Abrir grupo", "external", () => w.Click(v, System.Windows.Input.ModifierKeys.None))); Add(Ui.Menu("Abrir todos os itens", "copy", () => { foreach (var c in i.Children.Where(c => c.IsLaunchable).ToList()) ItemActions.Launch(c); }, i.Children.Count is > 0 and <= 12)); Add(Ui.Menu("Editar grupo…", "edit", () => ItemEditor.Edit(i))); Sep(); break;
            case DockItemKind.Widget: Add(Ui.Menu("Personalizar widget…", "settings", () => ItemEditor.Edit(i))); Sep(); break;
        }
        if (v.Pinned)
        {
            if (i.IsLaunchable)
            {
                Add(Ui.Menu("Renomear…", "edit", () => { if (Dialogs.Prompt("Renomear", "Nome exibido", i.Name) is { } s) i.Name = s; }));
                Add(Ui.Menu("Editar atalho…", "settings", () => ItemEditor.Edit(i)));
            }
            if (i.Kind is not (DockItemKind.Separator or DockItemKind.Widget))
            {
                Add(Ui.Menu("Alterar ícone…", "image", () => { if (Dialogs.PickIcon() is { } p) { i.IconPath = p; } }));
                if (i.IconPath.Length > 0) Add(Ui.Menu("Restaurar ícone original", "restart", () => i.IconPath = ""));
            }
            if (i.IsLaunchable)
            {
                if (ItemActions.LocationOf(i) is { } loc) Add(Ui.Menu("Abrir localização do arquivo", "folder", () => ItemActions.OpenLocation(loc)));
                var g = Ui.Menu("Adicionar a um grupo", "folder", null);
                foreach (var gr in items.Where(x => x.Kind == DockItemKind.Group)) g.Items.Add(Ui.Menu(gr.Name, gr.Glyph.Length > 0 ? gr.Glyph : "folder", () => { items.Remove(i); gr.Children.Add(i); }));
                if (g.Items.Count > 0) g.Items.Add(new Separator());
                g.Items.Add(Ui.Menu("Novo grupo…", "plus", () => { if (Dialogs.Prompt("Novo grupo", "Nome do grupo", "Novo grupo") is { } s) { int at = items.IndexOf(i); items.Remove(i); items.Insert(Math.Clamp(at, 0, items.Count), new() { Kind = DockItemKind.Group, Name = s, Children = [i] }); } }));
                Add(g);
            }
            Sep(); Add(Ui.Menu(i.Kind is DockItemKind.Separator or DockItemKind.Widget or DockItemKind.Group or DockItemKind.Launcher or DockItemKind.Search or DockItemKind.Recents or DockItemKind.RecycleBin ? i.Kind == DockItemKind.Separator ? "Remover separador" : "Remover da dock" : "Desafixar da dock", "unpin", () => { if (i.Kind != DockItemKind.Group || i.Children.Count == 0 || Dialogs.Confirm("Remover grupo?", $"O grupo \"{i.Name}\" e seus {i.Children.Count} atalhos serão removidos da dock. Os programas não são desinstalados.", "Remover", danger: true)) items.Remove(i); }));
        }
        else if (i.IsLaunchable)
        {
            if (ItemActions.LocationOf(i) is { } loc) Add(Ui.Menu("Abrir localização do arquivo", "folder", () => ItemActions.OpenLocation(loc)));
            Add(Ui.Menu("Fixar na dock", "pin", () => { int at = items.ToList().FindLastIndex(x => x.IsLaunchable || x.Kind == DockItemKind.Group) + 1; items.Insert(at == 0 ? items.Count : at, DockWindow.Pinned(i)); }));
        }
        if (m.Items.Count > 0 && m.Items[^1] is Separator s0) m.Items.Remove(s0);
        if (!v.Pinned && !i.IsLaunchable) ForDock(m, w);
        if (v.Pinned && !i.IsLaunchable && i.Kind != DockItemKind.Group)
        {
            Sep(); Add(ShowMenu(items)); if (i.Kind != DockItemKind.Launcher) Add(Ui.Menu("Configurações do Nexo Dock", "settings", () => SettingsWindow.Open()));
        }
    }

    public static void Power(ItemsControl m)
    {
        m.Items.Add(Ui.Menu("Bloquear", "lock", PowerActions.Lock)); m.Items.Add(Ui.Menu("Suspender", "moon", PowerActions.Sleep));
        m.Items.Add(Ui.Menu("Sair da conta", "logout", () => Ask("Sair da conta?", "Sair", PowerActions.SignOut))); m.Items.Add(Ui.Menu("Reiniciar", "restart", () => Ask("Reiniciar o computador?", "Reiniciar", PowerActions.Restart))); m.Items.Add(Ui.Menu("Desligar", "power", () => Ask("Desligar o computador?", "Desligar", PowerActions.Shutdown)));
    }
    public static void Ask(string title, string yes, Action run) { if (!Nx.Settings.General.ConfirmPower || Dialogs.Confirm(title, "Salve seu trabalho antes de continuar. Os aplicativos abertos serão encerrados.", yes)) { Nx.SaveNow(); run(); } }

    /// <summary>Tudo o que pode ser ligado e desligado na dock, na ordem em que as listas mostram.</summary>
    public static readonly (DockItemKind Kind, WidgetKind Widget, string Name, string Glyph)[] Extras =
    [
        (DockItemKind.Search, default, "Pesquisar programas", "search"), (DockItemKind.Launcher, default, "Nexo Launcher", "grid"),
        (DockItemKind.Recents, default, "Recentes", "history"), (DockItemKind.RecycleBin, default, "Lixeira", "trash"),
        .. Widgets.WidgetCatalog.All.Select(a => (DockItemKind.Widget, a.Kind, a.Info.Name, a.Info.Glyph))
    ];

    private static MenuItem ShowMenu(System.Collections.ObjectModel.ObservableCollection<DockItem> items)
    {
        var show = Ui.Menu("Mostrar na dock", "eye", null);
        foreach (var (k, wk, name, gl) in Extras)
        {
            if (k == DockItemKind.Widget && wk == Extras.First(x => x.Kind == DockItemKind.Widget).Widget) show.Items.Add(new Separator());
            bool on = DockExtras.Has(items, k, wk); show.Items.Add(Ui.Menu(name, gl, () => DockExtras.Set(items, !on, name, k, wk)).With(x => x.IsChecked = on));
        }
        return show;
    }

    private static void ForDock(ContextMenu m, DockWindow w)
    {
        var add = Ui.Menu("Adicionar", "plus", null); var items = w.Definition.Items;
        add.Items.Add(Ui.Menu("Aplicativo ou arquivo…", "apps", () => { var d = new Microsoft.Win32.OpenFileDialog { Title = "Adicionar à dock", Filter = "Programas e atalhos|*.exe;*.lnk;*.bat;*.cmd;*.msc|Todos os arquivos|*.*", DereferenceLinks = false, Multiselect = true }; if (d.ShowDialog() == true) foreach (var f in d.FileNames) items.Add(ItemActions.FromPath(f)); }));
        add.Items.Add(Ui.Menu("Pasta…", "folder", () => { var d = new Microsoft.Win32.OpenFolderDialog { Title = "Adicionar pasta à dock" }; if (d.ShowDialog() == true) items.Add(ItemActions.FromPath(d.FolderName)); }));
        add.Items.Add(Ui.Menu("Endereço, rede ou comando…", "link", () => { var i = new DockItem { Kind = DockItemKind.Url }; if (ItemEditor.Edit(i)) items.Add(i); }));
        add.Items.Add(new Separator());
        add.Items.Add(Ui.Menu("Grupo…", "folder", () => { var i = new DockItem { Kind = DockItemKind.Group, Name = "Novo grupo" }; if (ItemEditor.Edit(i)) items.Add(i); }));
        add.Items.Add(Ui.Menu("Separador", "separator", () => items.Add(new() { Kind = DockItemKind.Separator })));
        m.Items.Add(add);
        m.Items.Add(ShowMenu(items));
        var pr = Ui.Menu("Perfil", "profiles", null); foreach (var p in Nx.Settings.Profiles) pr.Items.Add(Ui.Menu(p.Name, p.Glyph, () => Nx.SwitchProfile(p.Id)).With(x => x.IsChecked = p.Id == Nx.Settings.ActiveProfileId)); m.Items.Add(pr);
        var th = Ui.Menu("Tema", "palette", null); foreach (var t in ThemeCatalog.BuiltIn.Concat(Nx.Settings.CustomThemes)) th.Items.Add(Ui.Menu(t.Name, null, () => { Nx.Settings.General.FollowWindowsTheme = false; Nx.Settings.ActiveProfile.ThemeId = t.Id; }).With(x => x.IsChecked = t.Id == Nx.Theme.Definition.Id)); m.Items.Add(th);
        var ps = Ui.Menu("Posição", "move", null); foreach (var (s, n) in new[] { (DockSide.Bottom, "Inferior"), (DockSide.Top, "Superior"), (DockSide.Left, "Esquerda"), (DockSide.Right, "Direita") }) ps.Items.Add(Ui.Menu(n, null, () => w.Definition.Layout.Side = s).With(x => x.IsChecked = w.Definition.Layout.Side == s)); m.Items.Add(ps);
        m.Items.Add(new Separator());
        m.Items.Add(Ui.Menu("Mostrar bandeja do Windows", "tray", () => Nx.Integration.Peek())); m.Items.Add(Ui.Menu("Gerenciador de Tarefas", "motion", () => Nx.TryStart("taskmgr.exe")));
        var en = Ui.Menu("Energia", "power", null); Power(en); m.Items.Add(en);
        m.Items.Add(new Separator());
        m.Items.Add(Ui.Menu("Configurações do Nexo Dock", "settings", () => SettingsWindow.Open())); m.Items.Add(Ui.Menu("Sair do Nexo Dock", "logout", Nx.Shutdown));
    }
}
