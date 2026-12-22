using Robust.Shared.Configuration;

namespace Content.Shared.CCVar;

public sealed partial class CCVars
{
    /// <summary>
    /// How many technologies per discipline can be researched without any prerequisites. Read when the round's research tree is generated.
    /// </summary>
    public static readonly CVarDef<int> ResearchTreeStarters =
        CVarDef.Create("research.tree_starters", 3, CVar.SERVERONLY);

    /// <summary>
    /// The most technologies that the links of the research tree may require before any single technology.
    /// Read when the round's research tree is generated.
    /// </summary>
    public static readonly CVarDef<int> ResearchTreeMaxRequired =
        CVarDef.Create("research.tree_max_required", 6, CVar.SERVERONLY);

    /// <summary>
    /// Which version of the research tree the R&amp;D consoles show: "visible", "hidden",
    /// or "console" to let every console use its own version.
    /// </summary>
    public static readonly CVarDef<string> ResearchTreeVisibility =
        CVarDef.Create("research.tree_visibility", "console", CVar.SERVERONLY);
}
