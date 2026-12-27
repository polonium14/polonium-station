using Content.Shared._Polonium.Xenobiology;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.Xenobiology;

/// <summary>
/// Lets an adult slime grow old instead of splitting. In the end it can become a slime person.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(XenoSlimeAgeingSystem))]
public sealed partial class XenoSlimeAgeingComponent : Component
{
    /// <summary>
    /// The chance for a slime that is ready to split to grow older instead.
    /// </summary>
    [DataField]
    public float Chance = 0.25f;

    /// <summary>
    /// What growing older takes away.
    /// </summary>
    [DataField]
    public float HungerCost = 50f;

    [DataField(required: true)]
    public Dictionary<XenoSlimeStage, SlimeAgeBonus> Stages = new();

    /// <summary>
    /// What an elder controlled by a player turns into.
    /// </summary>
    [DataField]
    public EntProtoId PersonPrototype = "MobSlimePerson";

    /// <summary>
    /// The ghost role offered for an elder without a mind.
    /// </summary>
    [DataField]
    public ComponentRegistry PersonRole = new();

    /// <summary>
    /// How long ghosts have to take the role before the slime splits as usual.
    /// </summary>
    [DataField]
    public TimeSpan PersonOfferDuration = TimeSpan.FromSeconds(45);

    /// <summary>
    /// Set while the ghost role is open.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? PersonOfferEnds;

    /// <summary>
    /// Nobody wanted the role, so the slime does not ask again.
    /// </summary>
    [ViewVariables]
    public bool PersonDeclined;
}

/// <summary>
/// What a slime gains when it reaches a later stage of its life.
/// </summary>
[DataDefinition]
public sealed partial class SlimeAgeBonus
{
    /// <summary>
    /// The damage that kills the slime.
    /// </summary>
    [DataField(required: true)]
    public float Health;

    /// <summary>
    /// Extracts on top of what it already had.
    /// </summary>
    [DataField]
    public int Extracts;

    /// <summary>
    /// Offspring on top of what it already had.
    /// </summary>
    [DataField]
    public int Offspring;
}
