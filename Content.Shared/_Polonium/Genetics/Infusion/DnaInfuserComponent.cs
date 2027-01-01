using Content.Shared.Damage;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Genetics.Infusion;

/// <summary>
/// A machine that replaces an organ of the person inside using the DNA of a dead creature.
/// </summary>
[RegisterComponent, NetworkedComponent, Access(typeof(SharedDnaInfuserSystem))]
[AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class DnaInfuserComponent : Component
{
    [DataField]
    public string OccupantContainer = "infuser_occupant";

    [DataField]
    public string SourceContainer = "infuser_source";

    /// <summary>
    /// How strange the DNA can be. Goes up when somebody inside gets the bonus of a set of the same tier.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int Tier = 1;

    [DataField]
    public int MaxTier = 2;

    /// <summary>
    /// Used when the DNA is unknown or too strange for the infuser.
    /// </summary>
    [DataField]
    public ProtoId<InfusionPrototype> Fallback = "Fly";

    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(4);

    /// <summary>
    /// When the current infusion ends, null if there is none.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField, AutoNetworkedField]
    public TimeSpan? EndTime;

    /// <summary>
    /// Who started the current infusion.
    /// </summary>
    [DataField]
    public EntityUid? User;

    /// <summary>
    /// Damage done to the occupant by an infusion.
    /// </summary>
    [DataField]
    public DamageSpecifier Damage = new();

    [DataField]
    public SoundSpecifier StartSound = new SoundPathSpecifier("/Audio/Machines/scan_loop.ogg");

    [DataField]
    public SoundSpecifier EndSound = new SoundPathSpecifier("/Audio/Effects/Fluids/splat.ogg");
}

[Serializable, NetSerializable]
public enum DnaInfuserVisuals : byte
{
    State,
}

[Serializable, NetSerializable]
public enum DnaInfuserState : byte
{
    Open,
    Closed,
    Running,
}
