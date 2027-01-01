using Content.Shared.Lathe.Prototypes;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Replicator.Colossus;

/// <summary>
/// Left behind by a destroyed colossus. Studying it unlocks countermeasures against the hive.
/// </summary>
[RegisterComponent]
public sealed partial class ReplicatorColossusCoreComponent : Component
{
    [DataField]
    public TimeSpan StudyTime = TimeSpan.FromSeconds(8);

    [DataField(required: true)]
    public ProtoId<LatheRecipePackPrototype> Unlocks;

    [DataField]
    public LocId Announcement = "replicator-colossus-core-announcement";

    [DataField]
    public SoundSpecifier? StudySound;

    [DataField]
    public bool Studied;
}
