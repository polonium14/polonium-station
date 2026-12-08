using Content.Shared._Polonium.Replay;
using Robust.Shared.Input;
using Robust.Shared.Input.Binding;

namespace Content.Client._Polonium.Replay;

public sealed partial class ReplayViewerSystem
{
    private const string CommonContext = "common";

    private void RegisterInput()
    {
        // The replay keys share Space with other functions, so they exist only while a replay plays.
        var common = _input.Contexts.GetContext(CommonContext);
        foreach (var function in ReplayKeyFunctions.All)
        {
            common.AddFunction(function);
        }

        CommandBinds.Builder
            .Bind(ReplayKeyFunctions.ReplayTogglePause, InputCmdHandler.FromDelegate(_ => TogglePlaying()))
            .Bind(ReplayKeyFunctions.ReplaySkipBackward, InputCmdHandler.FromDelegate(_ => Skip(-ShortSkip)))
            .Bind(ReplayKeyFunctions.ReplaySkipForward, InputCmdHandler.FromDelegate(_ => Skip(ShortSkip)))
            .Bind(ReplayKeyFunctions.ReplaySkipBackwardLong, InputCmdHandler.FromDelegate(_ => Skip(-LongSkip)))
            .Bind(ReplayKeyFunctions.ReplaySkipForwardLong, InputCmdHandler.FromDelegate(_ => Skip(LongSkip)))
            .Bind(ReplayKeyFunctions.ReplaySlower, InputCmdHandler.FromDelegate(_ => ChangeSpeed(-1)))
            .Bind(ReplayKeyFunctions.ReplayFaster, InputCmdHandler.FromDelegate(_ => ChangeSpeed(1)))
            .Bind(ReplayKeyFunctions.ReplayAddBookmark, InputCmdHandler.FromDelegate(_ => AddBookmark()))
            .Register<ReplayViewerSystem>();
    }

    private void UnregisterInput()
    {
        CommandBinds.Unregister<ReplayViewerSystem>();

        var common = _input.Contexts.GetContext(CommonContext);
        foreach (var function in ReplayKeyFunctions.All)
        {
            common.RemoveFunction(function);
        }
    }

    /// <summary>
    /// The key currently bound to a replay function, for tooltips.
    /// </summary>
    public string GetKeyName(BoundKeyFunction function)
    {
        return _input.GetKeyFunctionButtonString(function);
    }
}
