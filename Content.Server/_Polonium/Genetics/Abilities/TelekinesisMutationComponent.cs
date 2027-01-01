using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Whitelist;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// The action of the mutation pulls things to the user or uses them from afar.
/// </summary>
[RegisterComponent, Access(typeof(TelekinesisMutationSystem))]
public sealed partial class TelekinesisMutationComponent : Component
{
    /// <summary>
    /// How fast things fly to the user.
    /// </summary>
    [DataField]
    public float ThrowSpeed = 8f;

    /// <summary>
    /// Stamina damage for moving something that isn't an item.
    /// </summary>
    [DataField]
    public float HeavyStaminaCost = 25f;

    /// <summary>
    /// Things that can't be moved.
    /// </summary>
    [DataField]
    public EntityWhitelist? Blacklist;
}
