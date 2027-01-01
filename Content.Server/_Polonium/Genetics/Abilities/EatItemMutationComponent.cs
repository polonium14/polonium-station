using Content.Shared.EntityEffects;
using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Whitelist;
using Robust.Shared.Audio;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// The action of the mutation eats the item in the active hand.
/// </summary>
[RegisterComponent, Access(typeof(EatItemMutationSystem))]
public sealed partial class EatItemMutationComponent : Component
{
    [DataField]
    public EntityWhitelist? Whitelist;

    [DataField]
    public EntityWhitelist? Blacklist;

    /// <summary>
    /// Effects applied to the user after eating something.
    /// </summary>
    [DataField]
    public EntityEffect[] Effects = [];

    /// <summary>
    /// Popup shown when the held item can't be eaten.
    /// </summary>
    [DataField(required: true)]
    public LocId FailedPopup;

    [DataField]
    public SoundSpecifier Sound = new SoundCollectionSpecifier("eating");
}
