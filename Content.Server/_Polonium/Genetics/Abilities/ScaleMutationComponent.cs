using Content.Shared._Polonium.Genetics.Mutations;
using System.Numerics;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// Makes the mutated mob look bigger or smaller.
/// </summary>
[RegisterComponent, Access(typeof(ScaleMutationSystem))]
public sealed partial class ScaleMutationComponent : Component
{
    [DataField(required: true)]
    public Vector2 Scale = Vector2.One;
}
