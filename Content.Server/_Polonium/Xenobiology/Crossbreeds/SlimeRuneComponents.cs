using Content.Shared.EntityEffects;
using Content.Shared.EntityTable.EntitySelectors;
using Content.Shared.Stacks;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.Xenobiology.Crossbreeds;

/// <summary>
/// A rune that works on whoever steps on it or touches it.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(SlimeRuneSystem))]
public sealed partial class SlimeRuneComponent : Component
{
    /// <summary>
    /// Applied to whoever activates the rune.
    /// </summary>
    [DataField]
    public EntityEffect[] Effects = [];

    /// <summary>
    /// Applied to the rune itself.
    /// </summary>
    [DataField]
    public EntityEffect[] RuneEffects = [];

    [DataField]
    public TimeSpan Cooldown = TimeSpan.FromSeconds(10);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan ReadyAt;

    /// <summary>
    /// The rune has to be touched on purpose. Stepping on it does nothing.
    /// </summary>
    [DataField]
    public bool Touch;

    [DataField]
    public bool SingleUse;

    [DataField]
    public SoundSpecifier? Sound = new SoundPathSpecifier("/Audio/Effects/Fluids/splat.ogg");
}

/// <summary>
/// A rune that makes something when it is touched.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(SlimeRuneSystem))]
public sealed partial class SlimeRitualComponent : Component
{
    /// <summary>
    /// The material that has to lie on the rune.
    /// </summary>
    [DataField]
    public ProtoId<StackPrototype>? Material;

    [DataField]
    public int Amount = 1;

    [DataField(required: true)]
    public EntityTableSelector Table = default!;

    [DataField]
    public TimeSpan Cooldown = TimeSpan.FromSeconds(10);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan ReadyAt;
}

/// <summary>
/// A rune that turns extracts of one breed back into an adult slime.
/// </summary>
[RegisterComponent, Access(typeof(SlimeRuneSystem))]
public sealed partial class SlimeRebirthRuneComponent : Component
{
    [DataField]
    public int Extracts = 8;
}
