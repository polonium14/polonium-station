using Robust.Shared.Audio;

namespace Content.Shared._Polonium.Replicator.Components;

/// <summary>
/// A machine in which a replicator takes a class and grows module stages.
/// </summary>
[RegisterComponent]
public sealed partial class ReplicatorEvolutionChamberComponent : Component
{
    [DataField]
    public TimeSpan InstallTime = TimeSpan.FromSeconds(6);

    [DataField]
    public SoundSpecifier? InstallSound;
}
