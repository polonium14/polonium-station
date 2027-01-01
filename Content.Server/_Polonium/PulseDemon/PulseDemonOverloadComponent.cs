using Content.Shared.Damage;
using Content.Shared.Explosion;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.PulseDemon;

/// <summary>
/// A machine that a pulse demon has overloaded. It explodes soon, unless it loses power first.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(PulseDemonSystem))]
public sealed partial class PulseDemonOverloadComponent : Component
{
    [ViewVariables]
    public EntityUid Demon;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan ExplodesAt;

    [ViewVariables]
    public ProtoId<ExplosionPrototype> Explosion;

    [ViewVariables]
    public float Intensity;

    [ViewVariables]
    public float Slope;

    [ViewVariables]
    public float MaxTileIntensity;

    /// <summary>
    /// Whether the explosion breaks the floor.
    /// </summary>
    [ViewVariables]
    public bool Breach;

    /// <summary>
    /// What the machine itself gets, enough to be destroyed the way it usually is.
    /// </summary>
    [DataField]
    public DamageSpecifier Damage = new() { DamageDict = { ["Structural"] = 1000 } };
}
