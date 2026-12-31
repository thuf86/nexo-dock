using System.Windows.Threading;
using NexoDock.App.Controls;
using NexoDock.App.Services;
using NexoDock.Core.Models;
using NexoDock.Core.Services;
using NexoDock.Platform;

namespace NexoDock.App.Dock;

/// <summary>Cria uma dock por monitor conforme o modo do perfil e reage a mudanças de tela, janelas e tema.</summary>
public sealed class DockManager : IDisposable
{
    private readonly List<DockWindow> _docks = [];
    private readonly DispatcherTimer _poll = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(600) };
    private readonly DispatcherTimer _display; private string _screens = ""; private long _binAt;
    public IReadOnlyList<DockWindow> Docks => _docks;
    public List<MonitorInfo> Monitors { get; private set; } = Platform.Monitors.All();

    public DockManager()
    {
        // Trocas de monitor geram várias mensagens em sequência: espera estabilizar.
        _display = new(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(500) }; _display.Tick += (_, _) => { _display.Stop(); var s = Signature(); if (s != _screens) { Log.Info("Monitores alterados: " + s); Rebuild(); } };
        Nx.Tracker.Changed += () => { foreach (var d in _docks) d.RefreshItems(); };
        Nx.Tracker.ForegroundChanged += () => { foreach (var d in _docks) { d.RefreshItems(); d.CheckObstruction(); } if (Environment.TickCount64 - _binAt > 3000 && _docks.Any(d => d.Definition.Items.Any(i => i.Kind == DockItemKind.RecycleBin))) { _binAt = Environment.TickCount64; PollRecycle(); } };
        _poll.Tick += (_, _) => { foreach (var d in _docks) d.PollObstruction(); };
        Nx.Tracker.Moved += () => { foreach (var d in _docks) d.CheckObstruction(); };
        Nx.Theme.Changed += () => { foreach (var d in _docks) d.Surface.InvalidateBack(); };
        Flyout.OpenChanged += () => { foreach (var d in _docks) d.EvaluateVisibility(); };
        Widgets.WidgetData.Updated += () => { foreach (var d in _docks) d.Surface.RefreshWidgets(); };
    }

    private string Signature() => string.Join(';', Platform.Monitors.All().Select(m => $"{m.Device}:{m.Bounds.Left},{m.Bounds.Top},{m.Bounds.Right},{m.Bounds.Bottom}@{m.Scale}:{string.Join(',', Enum.GetValues<DockSide>().Select(s => TaskbarInset(m, s)))}"));

    /// <summary>Espaço ocupado pela barra de tarefas original, quando ela continua visível no mesmo lado.</summary>
    public static int TaskbarInset(MonitorInfo m, DockSide side)
    {
        if (Nx.Integration is { TaskbarReplaced: true } || (TaskbarController.GetState() & 1) != 0) return 0;
        foreach (var h in TaskbarController.FindTaskbars())
        {
            if (!Native.IsWindowVisible(h)) continue;
            Native.GetWindowRect(h, out var r); var b = m.Bounds; if (!r.Intersects(b)) continue;
            bool wide = r.Width > b.Width / 2 && r.Height < b.Height / 4, tall = r.Height > b.Height / 2 && r.Width < b.Width / 4;
            if (side == DockSide.Bottom && wide && r.Bottom >= b.Bottom && r.Top > b.Top) return b.Bottom - r.Top;
            if (side == DockSide.Top && wide && r.Top <= b.Top) return r.Bottom - b.Top;
            if (side == DockSide.Left && tall && r.Left <= b.Left) return r.Right - b.Left;
            if (side == DockSide.Right && tall && r.Right >= b.Right && r.Left > b.Left) return b.Right - r.Left;
        }
        return 0;
    }

    private IEnumerable<(DockDefinition, MonitorInfo)> Wanted()
    {
        var p = Nx.Settings.ActiveProfile; var primary = Monitors.FirstOrDefault(m => m.Primary) ?? Monitors.FirstOrDefault(); if (primary is null) yield break;
        if (p.MonitorMode == MonitorMode.All) { foreach (var m in Monitors) yield return (p.Main, m); yield break; }
        yield return (p.Main, Monitors.FirstOrDefault(m => p.MonitorMode == MonitorMode.Primary && m.Device == p.Main.Monitor) ?? primary);
        if (p.MonitorMode != MonitorMode.Independent) yield break;
        // Um monitor desconectado mantém sua dock salva e ela volta ao reconectá-lo.
        foreach (var d in p.Docks.Skip(1).Where(d => d.Enabled)) if (Monitors.FirstOrDefault(m => m.Device == d.Monitor && m != primary) is { } m) yield return (d, m);
    }

    public void Rebuild()
    {
        Monitors = Platform.Monitors.All(); _screens = Signature(); Flyout.DismissAll();
        foreach (var d in _docks) d.Close(); _docks.Clear(); Sync();
    }

    public void Sync()
    {
        var want = Wanted().ToList();
        for (int i = _docks.Count - 1; i >= want.Count; i--) { _docks[i].Close(); _docks.RemoveAt(i); }
        for (int i = 0; i < want.Count; i++)
        {
            if (i < _docks.Count) { _docks[i].Update(want[i].Item1, want[i].Item2); continue; }
            var w = new DockWindow(want[i].Item1, want[i].Item2); _docks.Add(w); w.Show(); w.RefreshItems();
        }
        _poll.IsEnabled = Nx.Settings.ActiveProfile.Behavior.Mode == VisibilityMode.FullscreenHide;
        Nx.Tracker.TrackMoves = Nx.Settings.ActiveProfile.Behavior.Mode is VisibilityMode.SmartHide or VisibilityMode.FullscreenHide || Nx.Settings.ActiveProfile.Behavior.HideOnFullscreen;
        Widgets.WidgetData.Configure(want.SelectMany(x => x.Item1.Items).Where(i => i.Kind == DockItemKind.Widget).ToList());
        if (want.Any(x => x.Item1.Items.Any(i => i.Kind == DockItemKind.RecycleBin))) PollRecycle();
        foreach (var d in _docks) { d.Surface.InvalidateAll(); d.CheckObstruction(); }
    }

    public void PollRecycle() => Task.Run(() => RecycleBin.Query().Items > 0).ContinueWith(t => App.Current?.Dispatcher.BeginInvoke(() => { if (t.IsCompletedSuccessfully && RecycleState.Full != t.Result) { RecycleState.Full = t.Result; foreach (var d in _docks) d.Surface.RefreshRecycle(); } }), TaskScheduler.Default);

    public void OnDisplayChanged() { _display.Stop(); _display.Start(); }
    public void ToggleUserHidden() { bool h = !_docks.Any(d => d.UserHidden); foreach (var d in _docks) { d.UserHidden = h; d.EvaluateVisibility(); d.Relayout(); } }
    public void SetSuspended(bool s) { foreach (var d in _docks) { d.Suspended = s; d.EvaluateVisibility(); } }
    public void FocusMain() { if (_docks.Count > 0) { _docks[0].UserHidden = false; _docks[0].FocusKeyboard(); } }

    /// <summary>Dock do monitor onde está o ponteiro, ou a principal.</summary>
    public DockWindow? Current { get { Native.GetCursorPos(out var p); return _docks.FirstOrDefault(d => p.X >= d.Monitor.Bounds.Left && p.X < d.Monitor.Bounds.Right && p.Y >= d.Monitor.Bounds.Top && p.Y < d.Monitor.Bounds.Bottom) ?? _docks.FirstOrDefault(); } }
    public void Dispose() { _display.Stop(); _poll.Stop(); foreach (var d in _docks) d.Close(); _docks.Clear(); }
}
