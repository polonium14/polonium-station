using System.Linq;
using Content.Shared._Polonium.Xenobiology;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client._Polonium.Xenobiology.UI;

/// <summary>
/// Describes a reaction in the same way in the scanner and in the guidebook.
/// </summary>
public static class SlimeReactionText
{
    public static FormattedMessage Format(IPrototypeManager prototypes, SlimeReactionPrototype reaction)
    {
        var reagents = reaction.Reagents.Select(pair => Loc.GetString(
            "slime-reaction-reagent",
            ("amount", pair.Value.Float()),
            ("reagent", prototypes.Index(pair.Key).LocalizedName)));

        return FormattedMessage.FromMarkupPermissive(Loc.GetString(
            "slime-reaction-line",
            ("reagents", string.Join(" + ", reagents)),
            ("effect", Loc.GetString(reaction.Description))));
    }
}
