namespace NexoDock.Core.Models;

public enum DockSide { Bottom, Top, Left, Right }
public enum DockAlignment { Start, Center, End, Fill }
public enum DockDensity { Compact, Normal, Expanded }
/// <summary>O que aparece atrás dos ícones: fundo com borda, fundo sem borda ou nada.</summary>
public enum DockFrame { Full, NoBorder, IconsOnly }
/// <summary>FullscreenHide: visível, menos quando há um programa maximizado ou em tela cheia; aí só aparece com o ponteiro na borda.</summary>
public enum VisibilityMode { AlwaysVisible, AutoHide, SmartHide, FullscreenHide }
public enum MonitorMode { Primary, All, Independent }
public enum AnimationLevel { Off, Soft, Default, Dynamic }
public enum LaunchEffect { None, Bounce, Pulse, Zoom }
public enum IndicatorStyle { Dots, Line, Pill, Glow, None, Highlight }
public enum LauncherMode { Compact, Expanded }
public enum GroupOpenMode { Grid, List }

public enum DockItemKind
{
    App, File, Folder, Url, StoreApp, Network, Command, Separator, Group,
    Launcher, RecycleBin, Recents, Widget, Search
}

public enum WidgetKind
{
    Clock, Calendar, Battery, Volume, Network, Cpu, Memory, Disk, Media, Clipboard, Notifications, SystemTray
}
