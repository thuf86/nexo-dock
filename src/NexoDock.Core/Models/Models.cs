using System.Collections.ObjectModel;
using System.Text.Json.Serialization;

namespace NexoDock.Core.Models;

public sealed class DockItem : ObservableObject
{
    public string Id { get; set => Set(ref field, value); } = Guid.NewGuid().ToString("N");
    public DockItemKind Kind { get; set => Set(ref field, value); }
    public string Name { get; set => Set(ref field, value); } = "";
    public string Target { get; set => Set(ref field, value); } = "";
    public string Arguments { get; set => Set(ref field, value); } = "";
    public string WorkingDirectory { get; set => Set(ref field, value); } = "";
    public string AppUserModelId { get; set => Set(ref field, value); } = "";
    /// <summary>Ícone personalizado (png, jpg, ico ou "arquivo.dll,índice"). Vazio usa o ícone do destino.</summary>
    public string IconPath { get; set => Set(ref field, value); } = "";
    public bool RunAsAdmin { get; set => Set(ref field, value); }

    // Grupo
    public string Color { get; set => Set(ref field, value); } = "";
    public string Glyph { get; set => Set(ref field, value); } = "";
    public GroupOpenMode OpenMode { get; set => Set(ref field, value); }
    public bool CloseOnLaunch { get; set => Set(ref field, value); } = true;
    public ObservableCollection<DockItem> Children { get; set => Set(ref field, value); } = [];

    // Widget
    public WidgetKind Widget { get; set => Set(ref field, value); }
    public WidgetOptions? Options { get; set => Set(ref field, value); }

    [JsonIgnore] public bool IsLaunchable => Kind is DockItemKind.App or DockItemKind.File or DockItemKind.Folder
        or DockItemKind.Url or DockItemKind.StoreApp or DockItemKind.Network or DockItemKind.Command;
}

public sealed class WidgetOptions : ObservableObject
{
    public bool ShowLabel { get; set => Set(ref field, value); } = true;
    public bool ShowSeconds { get; set => Set(ref field, value); }
    public bool Use24Hours { get; set => Set(ref field, value); } = true;
    public string Drive { get; set => Set(ref field, value); } = "C:\\";
    public int RefreshSeconds { get; set => Set(ref field, Math.Clamp(value, 1, 60)); } = 2;
    public string Color { get; set => Set(ref field, value); } = "";
}

public sealed class LayoutSettings : ObservableObject
{
    public DockSide Side { get; set => Set(ref field, value); }
    public DockAlignment Alignment { get; set => Set(ref field, value); } = DockAlignment.Center;
    public double IconSize { get; set => Set(ref field, Limit.To(value, 24, 128)); } = 48;
    public double Spacing { get; set => Set(ref field, Limit.To(value, 0, 40)); } = 8;
    public double Padding { get; set => Set(ref field, Limit.To(value, 2, 40)); } = 9;
    /// <summary>Comprimento mínimo em DIPs (0 = automático conforme os itens).</summary>
    public double MinLength { get; set => Set(ref field, Limit.To(value, 0, 7680)); }
    public double EdgeMargin { get; set => Set(ref field, Limit.To(value, 0, 80)); } = 10;
    public double EndMargin { get; set => Set(ref field, Limit.To(value, 0, 400)); } = 10;
    public double Magnification { get; set => Set(ref field, Limit.To(value, 1, 2.5)); } = 1.5;
    public double MagnificationRange { get; set => Set(ref field, Limit.To(value, 1, 5)); } = 2.6;
    public DockDensity Density { get; set => Set(ref field, value); } = DockDensity.Normal;
    public bool AdaptToResolution { get; set => Set(ref field, value); } = true;
}

public sealed class BehaviorSettings : ObservableObject
{
    public VisibilityMode Mode { get; set => Set(ref field, value); } = VisibilityMode.FullscreenHide;
    public bool RevealOnEdge { get; set => Set(ref field, value); } = true;
    public bool HideOnFullscreen { get; set => Set(ref field, value); } = true;
    public bool ReserveSpace { get; set => Set(ref field, value); }
    public int ShowDelayMs { get; set => Set(ref field, Math.Clamp(value, 0, 3000)); } = 120;
    public int HideDelayMs { get; set => Set(ref field, Math.Clamp(value, 0, 5000)); } = 450;
    public int SmartHideDelayMs { get; set => Set(ref field, Math.Clamp(value, 0, 5000)); } = 200;
    public int FullscreenDelayMs { get; set => Set(ref field, Math.Clamp(value, 0, 5000)); } = 150;
}

public sealed class DockDefinition : ObservableObject
{
    public string Id { get; set => Set(ref field, value); } = Guid.NewGuid().ToString("N");
    /// <summary>Nome do dispositivo do monitor (ex.: \\.\DISPLAY2). Vazio representa o monitor principal.</summary>
    public string Monitor { get; set => Set(ref field, value); } = "";
    public bool Enabled { get; set => Set(ref field, value); } = true;
    public LayoutSettings Layout { get; set => Set(ref field, value); } = new();
    public ObservableCollection<DockItem> Items { get; set => Set(ref field, value); } = [];
}

public sealed class DockProfile : ObservableObject
{
    public string Id { get; set => Set(ref field, value); } = Guid.NewGuid().ToString("N");
    public string Name { get; set => Set(ref field, value); } = "Perfil";
    public string Glyph { get; set => Set(ref field, value); } = "briefcase";
    public string ThemeId { get; set => Set(ref field, value); } = "nexo-dark";
    public MonitorMode MonitorMode { get; set => Set(ref field, value); }
    public bool ShowRunningApps { get; set => Set(ref field, value); } = true;
    public bool SeparateRunningApps { get; set => Set(ref field, value); } = true;
    /// <summary>Separador automático entre os itens fixados. Não altera a lista de itens.</summary>
    public bool SeparatePinned { get; set => Set(ref field, value); }
    public DockFrame Frame { get; set => Set(ref field, value); }
    public BehaviorSettings Behavior { get; set => Set(ref field, value); } = new();
    /// <summary>A primeira dock é a principal; as demais só valem no modo Independente.</summary>
    public ObservableCollection<DockDefinition> Docks { get; set => Set(ref field, value); } = [];
    [JsonIgnore] public DockDefinition Main => Docks[0];
}

public sealed class ThemeDefinition : ObservableObject
{
    public string Id { get; set => Set(ref field, value); } = "";
    public string Name { get; set => Set(ref field, value); } = "";
    public string Description { get; set => Set(ref field, value); } = "";
    [JsonIgnore] public bool BuiltIn { get; init; }
    public bool IsDark { get; set => Set(ref field, value); } = true;
    public string Background { get; set => Set(ref field, value); } = "#1B1E24";
    public double BackgroundOpacity { get; set => Set(ref field, Limit.To(value, 0, 1)); } = 0.9;
    public double DockOpacity { get; set => Set(ref field, Limit.To(value, 0.2, 1)); } = 1;
    public double Blur { get; set => Set(ref field, Limit.To(value, 0, 100)); }
    public double CornerRadius { get; set => Set(ref field, Limit.To(value, 0, 48)); } = 18;
    public string Accent { get; set => Set(ref field, value); } = "#4FD1C5";
    public string AccentSecondary { get; set => Set(ref field, value); } = "#7C8CFF";
    public string Text { get; set => Set(ref field, value); } = "#F2F4F8";
    public string Surface { get; set => Set(ref field, value); } = "#15171C";
    public string Card { get; set => Set(ref field, value); } = "#1E2128";
    public string BorderColor { get; set => Set(ref field, value); } = "#FFFFFF";
    public double BorderOpacity { get; set => Set(ref field, Limit.To(value, 0, 1)); } = 0.1;
    public double BorderThickness { get; set => Set(ref field, Limit.To(value, 0, 4)); } = 1;
    public double ShadowOpacity { get; set => Set(ref field, Limit.To(value, 0, 1)); } = 0.35;
    public double ShadowSize { get; set => Set(ref field, Limit.To(value, 0, 30)); } = 14;
    public double Glow { get; set => Set(ref field, Limit.To(value, 0, 1)); }
    public IndicatorStyle Indicator { get; set => Set(ref field, value); } = IndicatorStyle.Pill;
}

public sealed class GeneralSettings : ObservableObject
{
    public bool StartWithWindows { get; set => Set(ref field, value); }
    public bool ReplaceTaskbar { get; set => Set(ref field, value); }
    public bool ReplaceStartKey { get; set => Set(ref field, value); }
    public bool ConfirmAdmin { get; set => Set(ref field, value); } = true;
    public bool ConfirmPower { get; set => Set(ref field, value); } = true;
    public bool FollowWindowsTheme { get; set => Set(ref field, value); }
    public string LightThemeId { get; set => Set(ref field, value); } = "nexo-light";
    public string DarkThemeId { get; set => Set(ref field, value); } = "nexo-dark";
    public bool TrackRecents { get; set => Set(ref field, value); } = true;
    public bool ShowLabels { get; set => Set(ref field, value); } = true;
    public bool ShowThumbnails { get; set => Set(ref field, value); } = true;
    public bool AutoRestart { get; set => Set(ref field, value); } = true;
    public bool MinimizeOnClick { get; set => Set(ref field, value); } = true;
}

public sealed class AnimationSettings : ObservableObject
{
    public AnimationLevel Level { get; set => Set(ref field, value); } = AnimationLevel.Default;
    public double Speed { get; set => Set(ref field, Limit.To(value, 0.4, 2.5)); } = 1;
    public LaunchEffect LaunchEffect { get; set => Set(ref field, value); } = LaunchEffect.Bounce;
    public bool RespectWindows { get; set => Set(ref field, value); } = true;
    public bool AnimateIndicators { get; set => Set(ref field, value); } = true;
}

public sealed class LauncherCategory : ObservableObject
{
    public string Id { get; set => Set(ref field, value); } = Guid.NewGuid().ToString("N");
    public string Name { get; set => Set(ref field, value); } = "";
    public ObservableCollection<string> AppIds { get; set => Set(ref field, value); } = [];
}

public sealed class LauncherSettings : ObservableObject
{
    public LauncherMode Mode { get; set => Set(ref field, value); }
    public bool SearchFiles { get; set => Set(ref field, value); } = true;
    public bool SearchSettings { get; set => Set(ref field, value); } = true;
    public ObservableCollection<string> Favorites { get; set => Set(ref field, value); } = [];
    public ObservableCollection<LauncherCategory> Categories { get; set => Set(ref field, value); } = [];
}

public sealed class HotkeySettings : ObservableObject
{
    public string OpenLauncher { get; set => Set(ref field, value); } = "Ctrl+Alt+Space";
    public string ToggleDock { get; set => Set(ref field, value); } = "Ctrl+Alt+D";
    public string FocusDock { get; set => Set(ref field, value); } = "Ctrl+Alt+F";
    public string NextProfile { get; set => Set(ref field, value); } = "Ctrl+Alt+P";
    public string OpenSettings { get; set => Set(ref field, value); } = "Ctrl+Alt+N";
    public string PeekTaskbar { get; set => Set(ref field, value); } = "Ctrl+Alt+T";
    public string EmergencyRestore { get; set => Set(ref field, value); } = "Ctrl+Alt+Shift+R";
}

public sealed class UpdateSettings : ObservableObject
{
    /// <summary>Endereço HTTPS do manifesto. Vazio = nenhuma conexão de rede é feita.</summary>
    public string ManifestUrl { get; set => Set(ref field, value); } = "";
    public string LastCheck { get; set => Set(ref field, value); } = "";
}

public sealed class AppSettings : ObservableObject
{
    public const int CurrentSchema = 3;
    public int Schema { get; set => Set(ref field, value); } = CurrentSchema;
    public bool FirstRunDone { get; set => Set(ref field, value); }
    public string ActiveProfileId { get; set => Set(ref field, value); } = "";
    public GeneralSettings General { get; set => Set(ref field, value); } = new();
    public AnimationSettings Animation { get; set => Set(ref field, value); } = new();
    public LauncherSettings Launcher { get; set => Set(ref field, value); } = new();
    public HotkeySettings Hotkeys { get; set => Set(ref field, value); } = new();
    public UpdateSettings Updates { get; set => Set(ref field, value); } = new();
    public ObservableCollection<DockProfile> Profiles { get; set => Set(ref field, value); } = [];
    public ObservableCollection<ThemeDefinition> CustomThemes { get; set => Set(ref field, value); } = [];

    [JsonIgnore] public DockProfile ActiveProfile => Profiles.FirstOrDefault(p => p.Id == ActiveProfileId) ?? Profiles[0];
}

public static class Limit
{
    public static double To(double v, double min, double max) => double.IsFinite(v) ? Math.Clamp(v, min, max) : min;
}
