using Robust.Shared.Configuration;

namespace Content.Shared.CCVar;

public sealed partial class CCVars
{
    /// <summary>
    /// How many living slimes there can be at once. Every one of them thinks and looks for food,
    /// so at the limit adults stop splitting until some slimes die.
    /// </summary>
    public static readonly CVarDef<int> XenobiologyMaxSlimes =
        CVarDef.Create("xenobiology.max_slimes", 40, CVar.SERVERONLY);
}
