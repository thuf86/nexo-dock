using System.IO;
using System.Net.NetworkInformation;
using System.Windows;
using System.Windows.Threading;
using NexoDock.App.Services;
using NexoDock.Core.Models;
using NexoDock.Core.Services;
using NexoDock.Platform;
using Windows.Media.Control;

namespace NexoDock.App.Widgets;

public sealed record MediaInfo(string Title, string Artist, bool Playing);

/// <summary>Coleta dados só para os widgets presentes na dock. Sem widgets, nenhum temporizador fica ativo.</summary>
public static class WidgetData
{
    public static double Cpu, MemPct, MemUsed, MemTotal; public static (double Level, bool Muted)? Volume; public static (bool Present, int Percent, bool Charging, int MinutesLeft) Battery;
    public static bool Online; public static string NetName = "", NetType = ""; public static double Down, Up; public static MediaInfo? Media; public static readonly Dictionary<string, (double Pct, double Free, double Total)> Disks = [];
    public static readonly LinkedList<string> Clips = new(); public static event Action? Updated;

    private static DispatcherTimer? _timer; private static HashSet<WidgetKind> _kinds = []; private static CpuMeter? _cpu; private static long _rx, _tx, _netAt; private static bool _busy, _clipHook; private static GlobalSystemMediaTransportControlsSessionManager? _smtc; private static GlobalSystemMediaTransportControlsSession? _session; private static bool _smtcTried; private static int _period = 1; private static long _tick; private static bool _seconds; private static string[] _drives = [];

    public static void Configure(List<DockItem> w)
    {
        _kinds = w.Select(i => i.Widget).ToHashSet(); _drives = w.Where(i => i.Widget == WidgetKind.Disk).Select(i => i.Options?.Drive ?? "C:\\").Distinct().ToArray(); _seconds = w.Any(i => i.Widget == WidgetKind.Clock && i.Options?.ShowSeconds == true);
        var measured = w.Where(i => i.Widget is WidgetKind.Cpu or WidgetKind.Memory or WidgetKind.Network or WidgetKind.Volume or WidgetKind.Battery or WidgetKind.Disk).ToList(); _period = measured.Count > 0 ? measured.Min(i => i.Options?.RefreshSeconds ?? 2) : 60;
        if (_kinds.Contains(WidgetKind.Cpu)) _cpu ??= new();
        if (_kinds.Contains(WidgetKind.Media) && !_smtcTried) { _smtcTried = true; _ = StartMedia(); }
        bool clip = _kinds.Contains(WidgetKind.Clipboard); Nx.Messages.WatchClipboard(clip); if (clip && !_clipHook) { _clipHook = true; Nx.Messages.ClipboardChanged += OnClipboard; } if (!clip) Clips.Clear();
        _timer ??= new(DispatcherPriority.Background); _timer.Stop(); _timer.Tick -= Tick; if (w.Count == 0) return; _timer.Tick += Tick; Schedule(); _timer.Start(); _ = Collect();
    }

    private static void Schedule()
    {
        // Acorda alinhado ao relógio: a cada segundo só se houver segundos na tela; senão na virada do minuto ou no período pedido.
        var now = DateTime.Now; double toMinute = 60_000 - now.Second * 1000 - now.Millisecond + 15; double ms = _seconds ? 1000 - now.Millisecond + 5 : Math.Min(_period * 1000, _kinds.Contains(WidgetKind.Clock) || _kinds.Contains(WidgetKind.Calendar) ? toMinute : 60_000); _timer!.Interval = TimeSpan.FromMilliseconds(Math.Max(100, ms));
    }
    private static void Tick(object? s, EventArgs e) { Schedule(); if (Environment.TickCount64 - _tick >= _period * 1000 - 300) _ = Collect(); else Updated?.Invoke(); }

    private static async Task Collect()
    {
        if (_busy) return; _busy = true; _tick = Environment.TickCount64;
        try { await Task.Run(() => { if (_kinds.Contains(WidgetKind.Cpu)) Cpu = _cpu!.Read(); if (_kinds.Contains(WidgetKind.Memory)) (MemPct, MemUsed, MemTotal) = SystemStats.Memory(); if (_kinds.Contains(WidgetKind.Battery)) Battery = SystemStats.Battery(); if (_kinds.Contains(WidgetKind.Volume)) Volume = AudioVolume.Get(); foreach (var d in _drives) try { var i = new DriveInfo(d); if (i.IsReady) lock (Disks) Disks[d] = (100.0 * (i.TotalSize - i.TotalFreeSpace) / i.TotalSize, i.AvailableFreeSpace / 1073741824.0, i.TotalSize / 1073741824.0); else lock (Disks) Disks.Remove(d); } catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException) { lock (Disks) Disks.Remove(d); } if (_kinds.Contains(WidgetKind.Network)) Net(); }); }
        catch (Exception e) { Log.Once("widgets", "Falha ao coletar dados dos widgets", e); }
        finally { _busy = false; } Updated?.Invoke();
    }

    private static void Net()
    {
        NetworkInterface[] all; try { all = NetworkInterface.GetAllNetworkInterfaces(); } catch (NetworkInformationException e) { Log.Once("rede", "Informações de rede indisponíveis", e); Online = false; return; }
        NetworkInterface? best = null; foreach (var n in all) if (n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)) { bool gw = false; try { gw = n.GetIPProperties().GatewayAddresses.Count > 0; } catch (NetworkInformationException) { } if (gw) { best = n; break; } best ??= n; }
        Online = best is not null && NetworkInterface.GetIsNetworkAvailable(); if (best is null) { NetName = NetType = ""; Down = Up = 0; return; }
        NetName = best.Name; NetType = best.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "wifi" : "ethernet"; var s = best.GetIPStatistics(); long now = Environment.TickCount64; double dt = (now - _netAt) / 1000.0; if (_netAt > 0 && dt > .2) { Down = Math.Max(0, (s.BytesReceived - _rx) / dt); Up = Math.Max(0, (s.BytesSent - _tx) / dt); } (_rx, _tx, _netAt) = (s.BytesReceived, s.BytesSent, now);
    }
    public static string IpAddress() => NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n => n.Name == NetName)?.GetIPProperties().UnicastAddresses.FirstOrDefault(a => a.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)?.Address.ToString() ?? "—";

    public static void SetVolume(double v) { Volume = (Math.Clamp(v, 0, 1), false); Task.Run(() => AudioVolume.Set(v)); Updated?.Invoke(); }
    public static void NudgeVolume(double d) { if (Volume is { } v) SetVolume(v.Level + d); }
    public static void ToggleMute() { if (Volume is not { } v) return; Volume = (v.Level, !v.Muted); Task.Run(() => AudioVolume.SetMuted(!v.Muted)); Updated?.Invoke(); }

    // ---- Mídia (System Media Transport Controls) ----
    private static async Task StartMedia()
    {
        try { _smtc = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync(); _smtc.CurrentSessionChanged += (_, _) => Attach(); Attach(); }
        catch (Exception e) { Log.Warn("Controles de mídia do Windows indisponíveis; usando as teclas multimídia. " + e.Message); }
    }
    private static void Attach()
    {
        var s = _smtc?.GetCurrentSession(); if (_session is not null) { _session.MediaPropertiesChanged -= M; _session.PlaybackInfoChanged -= P; } _session = s; if (s is null) { Media = null; Post(); return; } s.MediaPropertiesChanged += M; s.PlaybackInfoChanged += P; _ = ReadMedia();
        static void M(GlobalSystemMediaTransportControlsSession a, MediaPropertiesChangedEventArgs b) => _ = ReadMedia(); static void P(GlobalSystemMediaTransportControlsSession a, PlaybackInfoChangedEventArgs b) => _ = ReadMedia();
    }
    private static async Task ReadMedia() { try { if (_session is not { } s) return; var p = await s.TryGetMediaPropertiesAsync(); Media = new(p?.Title ?? "", p?.Artist ?? "", s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing); } catch (Exception e) { Log.Once("midia", "Falha ao ler mídia", e); Media = null; } Post(); }
    private static void Post() => App.Current?.Dispatcher.BeginInvoke(() => Updated?.Invoke());
    public static void MediaKey(ushort vk) => Native.SendKeys((vk, false), (vk, true));
    public static async void PlayPause() { try { if (_session is { } s && await s.TryTogglePlayPauseAsync()) return; } catch (Exception e) { Log.Warn(e.Message); } MediaKey(0xB3); }
    public static async void Next() { try { if (_session is { } s && await s.TrySkipNextAsync()) return; } catch (Exception e) { Log.Warn(e.Message); } MediaKey(0xB0); }
    public static async void Previous() { try { if (_session is { } s && await s.TrySkipPreviousAsync()) return; } catch (Exception e) { Log.Warn(e.Message); } MediaKey(0xB1); }

    // ---- Área de transferência: apenas em memória, nunca gravada em disco ----
    private static void OnClipboard()
    {
        try
        {
            // Gerenciadores de senhas marcam o conteúdo para não ser registrado.
            if (Clipboard.ContainsData("ExcludeClipboardContentFromMonitorProcessing") || Clipboard.ContainsData("Clipboard Viewer Ignore") || !Clipboard.ContainsText()) return;
            var t = Clipboard.GetText(); if (string.IsNullOrWhiteSpace(t) || t.Length > 100_000) return; Clips.Remove(t); Clips.AddFirst(t); while (Clips.Count > 15) Clips.RemoveLast(); Updated?.Invoke();
        }
        catch (System.Runtime.InteropServices.COMException) { /* outro programa está usando a área de transferência */ }
    }
}
