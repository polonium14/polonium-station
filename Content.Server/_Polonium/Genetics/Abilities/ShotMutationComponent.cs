using Content.Shared._Polonium.Genetics.Mutations;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// The action of the mutation shoots a projectile.
/// </summary>
[RegisterComponent, Access(typeof(ShotMutationSystem))]
public sealed partial class ShotMutationComponent : Component
{
    [DataField(required: true)]
    public EntProtoId Projectile;

    [DataField]
    public float Speed = 20f;
}

/// <summary>
/// Raised on the mutation after it shoots a projectile.
/// </summary>
[ByRefEvent]
public readonly record struct MutationShotEvent(EntityUid User, EntityUid Projectile);
