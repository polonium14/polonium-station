using Content.Shared.EntityEffects;
using Content.Shared.Cloning;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Xenobiology.Effects;

/// <summary>
/// Makes a copy of a person without their belongings.
/// </summary>
public sealed partial class SpawnDouble : EntityEffectBase<SpawnDouble>
{
    [DataField]
    public ProtoId<CloningSettingsPrototype> Settings = "XenoSlimeDouble";

    /// <summary>
    /// Moves the mind of the original into the copy.
    /// </summary>
    [DataField]
    public bool TransferMind;

    /// <summary>
    /// How long the copy lasts. It stays for good without it.
    /// </summary>
    [DataField]
    public TimeSpan? Lifetime;

    /// <summary>
    /// Applied to the copy.
    /// </summary>
    [DataField]
    public EntityEffect[] Effects = [];
}
