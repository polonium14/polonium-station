using Robust.Shared.Configuration;

namespace Content.Shared.CCVar;

public sealed partial class CCVars
{
    /// <summary>
    /// How many technologies per discipline can be researched without any prerequisites, key technologies first. Read when the round's research tree is generated.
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
    /// Whether R&amp;D consoles use the research tree, and what they show of it: 0 disables the tree and brings back random
    /// technology cards, 1 shows everything, 2 hides technologies until something leading to them was researched,
    /// 3 does too but always shows the top tier. Can be changed during a round.
    /// </summary>
    /// <seealso cref="_Polonium.Research.ResearchTreeMode"/>
    public static readonly CVarDef<int> ResearchTreeMode =
        CVarDef.Create("research.tree_mode", (int) _Polonium.Research.ResearchTreeMode.Disabled, CVar.SERVERONLY);
}
