using Robust.Shared.Configuration;

namespace Content.Shared.CCVar;

public sealed partial class CCVars
{
    /// <summary>
    /// Whether the memetic anomaly can be drawn as a roundstart antagonist. Admins can start it either way.
    /// </summary>
    public static readonly CVarDef<bool> MemeEnabled =
        CVarDef.Create("meme.enabled", false, CVar.SERVERONLY);
}
