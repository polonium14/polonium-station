using System.Diagnostics.CodeAnalysis;
using Content.Shared._Polonium.GunDeathmatch;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.RichText;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client._Polonium.GunDeathmatch.UI;

[UsedImplicitly]
public sealed partial class KillFeedWeaponTag : IMarkupTagHandler
{
    [Dependency] private IPrototypeManager _proto = default!;

    public string Name => KillFeedMarkup.WeaponTag;

    public bool TryCreateControl(MarkupNode node, [NotNullWhen(true)] out Control? control)
    {
        control = null;
        if (!node.Value.TryGetString(out var id) || !_proto.TryIndex<EntityPrototype>(id, out var weapon))
            return false;

        var tone = node.Attributes.TryGetValue(KillFeedMarkup.ToneAttribute, out var value) && value.TryGetLong(out var number)
            ? (KillFeedTone) number.Value
            : KillFeedTone.Other;
        control = new KillFeedWeapon(weapon, tone);
        return true;
    }
}

[UsedImplicitly]
public sealed class KillFeedMarkTag : IMarkupTagHandler
{
    public string Name => KillFeedMarkup.MarkTag;

    public bool TryCreateControl(MarkupNode node, [NotNullWhen(true)] out Control? control)
    {
        control = null;
        if (!node.Value.TryGetString(out var mark) || mark is not (KillFeedMarkup.Leader or KillFeedMarkup.Skull or KillFeedMarkup.Streak))
            return false;

        control = new KillFeedMark(mark);
        return true;
    }
}
