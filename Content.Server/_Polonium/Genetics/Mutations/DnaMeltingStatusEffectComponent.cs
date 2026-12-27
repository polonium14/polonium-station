using Content.Shared.Damage;
using Content.Shared.Polymorph;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.Genetics.Mutations;

/// <summary>
/// Status effect of a mob with too much genetic instability.
/// If the instability isn't lowered before it ends, something bad happens and all mutations are lost.
/// </summary>
[RegisterComponent, Access(typeof(DnaMeltingSystem))]
[AutoGenerateComponentPause]
public sealed partial class DnaMeltingStatusEffectComponent : Component
{
    /// <summary>
    /// Chance to turn into a random animal from <see cref="Polymorphs"/>.
    /// </summary>
    [DataField]
    public float PolymorphChance = 0.5f;

    /// <summary>
    /// Chance to burst if the mob wasn't polymorphed. Its brain and organs are left behind.
    /// Otherwise it only takes <see cref="Damage"/>.
    /// </summary>
    [DataField]
    public float GibChance = 0.3f;

    [DataField(required: true)]
    public List<ProtoId<PolymorphPrototype>> Polymorphs = new();

    [DataField(required: true)]
    public DamageSpecifier Damage = new();

    [DataField]
    public TimeSpan Paralysis = TimeSpan.FromSeconds(15);

    /// <summary>
    /// How often to remind the mob that it is melting.
    /// </summary>
    [DataField]
    public TimeSpan WarningInterval = TimeSpan.FromSeconds(30);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextWarning;
}
