using Robust.Shared.Configuration;

namespace Content.Shared.CCVar;

public sealed partial class CCVars
{
    /// <summary>
    /// Bots take the empty places in Gun Deathmatch. Turning this off during a match removes those already on the arena.
    /// </summary>
    public static readonly CVarDef<bool> GundmBots =
        CVarDef.Create("gundm.bots", true, CVar.SERVERONLY);
}
