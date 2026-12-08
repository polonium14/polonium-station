using Robust.Shared.Configuration;

namespace Content.Shared.CCVar;

public sealed partial class CCVars
{
    /// <summary>
    /// Max length, in tiles, a single warning tape line can be stretched.
    /// </summary>
    public static readonly CVarDef<int> WarningTapeMaxTiles =
        CVarDef.Create("warning_tape.max_tiles", 6, CVar.SERVERONLY);
}
