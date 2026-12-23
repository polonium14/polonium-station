using Robust.Shared.Input;

namespace Content.Shared._Polonium.Replay;

[KeyFunctions]
public static class ReplayKeyFunctions
{
    public static readonly BoundKeyFunction ReplayTogglePause = "ReplayTogglePause";
    public static readonly BoundKeyFunction ReplaySkipBackward = "ReplaySkipBackward";
    public static readonly BoundKeyFunction ReplaySkipForward = "ReplaySkipForward";
    public static readonly BoundKeyFunction ReplaySkipBackwardLong = "ReplaySkipBackwardLong";
    public static readonly BoundKeyFunction ReplaySkipForwardLong = "ReplaySkipForwardLong";
    public static readonly BoundKeyFunction ReplaySlower = "ReplaySlower";
    public static readonly BoundKeyFunction ReplayFaster = "ReplayFaster";
    public static readonly BoundKeyFunction ReplayAddBookmark = "ReplayAddBookmark";

    public static readonly BoundKeyFunction[] All =
    [
        ReplayTogglePause,
        ReplaySkipBackward,
        ReplaySkipForward,
        ReplaySkipBackwardLong,
        ReplaySkipForwardLong,
        ReplaySlower,
        ReplayFaster,
        ReplayAddBookmark,
    ];
}
