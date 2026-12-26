using System.Threading;
using Content.Shared.GameTicking;
using Timer = Robust.Shared.Timing.Timer;

namespace Content.Server.RoundEnd;

public sealed partial class RoundEndSystem
{
    /// <summary>
    /// Makes an emergency shuttle that is already on its way arrive later.
    /// </summary>
    /// <returns>False when there is no shuttle to delay.</returns>
    public bool TryDelayShuttle(TimeSpan delay)
    {
        if (_gameTicker.RunLevel != GameRunLevel.InRound || _countdownTokenSource == null || ExpectedCountdownEnd is not { } end || _shuttle.EmergencyShuttleArrived)
            return false;

        _countdownTokenSource.Cancel();
        _countdownTokenSource = new CancellationTokenSource();
        ExpectedCountdownEnd = end + delay;
        Timer.Spawn(ExpectedCountdownEnd.Value - _gameTiming.CurTime, _shuttle.DockEmergencyShuttle, _countdownTokenSource.Token);
        RaiseLocalEvent(RoundEndSystemChangedEvent.Default);
        return true;
    }
}
