using NexoDock.Core.Models;

namespace NexoDock.Core.Services;

public struct VisibilityInput
{
    public bool PointerOnDock, PointerOnEdge, WindowOverlaps, Fullscreen, Held, UserHidden;
}

/// <summary>
/// Máquina de estados que decide se a dock aparece. Recebe o relógio por parâmetro, portanto é
/// determinística nos testes. Devolve quando precisa ser consultada de novo, evitando timers contínuos.
/// </summary>
public sealed class VisibilityController
{
    private bool _pending, _pendingValue;
    private long _since;
    public bool Visible { get; private set; } = true;

    /// <returns>Milissegundos até a próxima avaliação necessária, ou -1 se nada estiver pendente.</returns>
    public int Update(BehaviorSettings b, in VisibilityInput i, long nowMs)
    {
        bool want = Desired(b, i, out int delay);
        if (want == Visible) { _pending = false; return -1; }
        if (!_pending || _pendingValue != want) { _pending = true; _pendingValue = want; _since = nowMs; }
        long left = _since + delay - nowMs;
        if (left > 0) return (int)left;
        Visible = want; _pending = false;
        return -1;
    }

    private bool Desired(BehaviorSettings b, in VisibilityInput i, out int delay)
    {
        if (i.UserHidden) { delay = 0; return false; }
        if (i.Held) { delay = 0; return true; }
        if (i.Fullscreen && b.HideOnFullscreen && b.Mode != VisibilityMode.FullscreenHide) { delay = b.FullscreenDelayMs; return false; }
        bool hover = i.PointerOnDock || (i.PointerOnEdge && b.RevealOnEdge);
        switch (b.Mode)
        {
            case VisibilityMode.AlwaysVisible: delay = 0; return true;
            case VisibilityMode.AutoHide: delay = hover ? b.ShowDelayMs : b.HideDelayMs; return hover;
            default: // SmartHide e FullscreenHide: muda só o que conta como cobrir
                if (hover) { delay = b.ShowDelayMs; return true; }
                delay = i.WindowOverlaps ? (Visible ? Math.Max(b.SmartHideDelayMs, 0) : b.HideDelayMs) : b.SmartHideDelayMs;
                return !i.WindowOverlaps;
        }
    }

    public void Force(bool visible) { Visible = visible; _pending = false; }
}
