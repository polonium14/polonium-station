using Content.Shared._Polonium.Genetics.Mutations;
using Robust.Shared.Audio;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// The action of the mutation blinds everyone around the user.
/// </summary>
[RegisterComponent, Access(typeof(RadiantBurstMutationSystem))]
public sealed partial class RadiantBurstMutationComponent : Component
{
    [DataField]
    public float Range = 4f;

    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(4);

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/Weapons/flash.ogg");
}
