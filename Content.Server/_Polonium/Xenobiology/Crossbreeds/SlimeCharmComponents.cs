using Content.Shared.Clothing.Components;
using Content.Shared.EntityEffects;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.Xenobiology.Crossbreeds;

/// <summary>
/// An item that works on whoever carries it. Several of the same kind work like one.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(SlimeCharmSystem))]
public sealed partial class SlimeCharmComponent : Component
{
    /// <summary>
    /// Kept up for as long as the item is carried.
    /// </summary>
    [DataField]
    public List<EntProtoId> StatusEffects = new();

    /// <summary>
    /// Applied to the carrier every <see cref="Interval"/>.
    /// </summary>
    [DataField]
    public EntityEffect[] Effects = [];

    [DataField]
    public TimeSpan Interval = TimeSpan.FromSeconds(1);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextEffects;

    /// <summary>
    /// The item has to be worn the way its <see cref="ClothingComponent"/> says, not just carried.
    /// </summary>
    [DataField]
    public bool WornOnly;
}

/// <summary>
/// A charm that reacts when its carrier gets hurt.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(SlimeCharmSystem))]
public sealed partial class SlimeReflexCharmComponent : Component
{
    /// <summary>
    /// The least damage within a second that the charm reacts to.
    /// </summary>
    [DataField]
    public FixedPoint2 MinDamage = 5;

    [DataField]
    public TimeSpan Cooldown = TimeSpan.FromMinutes(2);

    [DataField(required: true)]
    public EntityEffect[] Effects = [];

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan ReadyAt;

    /// <summary>
    /// Whose damage was checked last and how much of it there was.
    /// </summary>
    [ViewVariables]
    public (EntityUid Carrier, FixedPoint2 Damage)? Last;
}

/// <summary>
/// A charm that saves its carrier once.
/// </summary>
[RegisterComponent, Access(typeof(SlimeCharmSystem))]
public sealed partial class SlimeRescueCharmComponent : Component
{
    /// <summary>
    /// The state of the carrier that sets the charm off.
    /// </summary>
    [DataField(required: true)]
    public MobState State;

    [DataField(required: true)]
    public EntityEffect[] Effects = [];

    /// <summary>
    /// Who carried the charm when it was last checked.
    /// </summary>
    [ViewVariables]
    public EntityUid? LastCarrier;
}
