using Robust.Shared.Configuration;

namespace Content.Shared.CCVar;

public sealed partial class CCVars
{
    /// <summary>
    /// Whether the replay viewer shows the sprites of other players' ghosts.
    /// </summary>
    public static readonly CVarDef<bool> ReplayShowOtherGhosts =
        CVarDef.Create("replay.show_other_ghosts", true, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Whether the replay viewer shows the sprite of its own observer ghost. It is hidden while following anyway.
    /// </summary>
    public static readonly CVarDef<bool> ReplayShowOwnGhost =
        CVarDef.Create("replay.show_own_ghost", false, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Whether speech bubbles in replays are shown everywhere instead of only in the observer's line of sight.
    /// </summary>
    public static readonly CVarDef<bool> ReplayBubblesEverywhere =
        CVarDef.Create("replay.bubbles_everywhere", false, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Whether the chat box in replays only lists local speech, whispers and emotes heard near the camera.
    /// </summary>
    public static readonly CVarDef<bool> ReplayNearbyChatOnly =
        CVarDef.Create("replay.nearby_chat_only", false, CVar.CLIENTONLY | CVar.ARCHIVE);

    /// <summary>
    /// Whether replays draw character names above the players.
    /// </summary>
    public static readonly CVarDef<bool> ReplayNameOverlay =
        CVarDef.Create("replay.name_overlay", false, CVar.CLIENTONLY | CVar.ARCHIVE);
}
