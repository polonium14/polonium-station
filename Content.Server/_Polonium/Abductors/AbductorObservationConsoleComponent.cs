using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Abductors;

/// <summary>
/// Lets an abductor look at the station through its own cameras and run the ship's teleporter from there.
/// </summary>
[RegisterComponent, Access(typeof(AbductorObservationSystem))]
public sealed partial class AbductorObservationConsoleComponent : Component
{
    [DataField]
    public EntProtoId EyePrototype = "AbductorObservationEye";

    /// <summary>
    /// The eye of someone who joins while the console already has an operator. A reader looks around freely,
    /// but only the operator can act.
    /// </summary>
    [DataField]
    public EntProtoId ReaderEyePrototype = "AbductorObservationReaderEye";

    [DataField(required: true)]
    public List<EntProtoId> Actions = new();

    /// <summary>
    /// What a reader can do from the console.
    /// </summary>
    [DataField]
    public List<EntProtoId> ReaderActions = new() { "ActionAbductorExitObservation" };

    /// <summary>
    /// How long the warning shows at the landing spot before someone arrives.
    /// </summary>
    [DataField]
    public TimeSpan DropDelay = TimeSpan.FromSeconds(8);

    [DataField]
    public TimeSpan RetrieveDelay = TimeSpan.FromSeconds(3);

    /// <summary>
    /// How far from the viewed spot a specimen can stand for its gland to pick up a pulse.
    /// </summary>
    [DataField]
    public float PulseRange = 1.5f;

    [DataField]
    public EntProtoId PulseEffect = "EffectAbductorPulse";

    [ViewVariables]
    public readonly List<EntityUid> ActionEntities = new();

    /// <summary>
    /// The actions made for each reader. They go away with the reader.
    /// </summary>
    [ViewVariables]
    public readonly Dictionary<EntityUid, List<EntityUid>> ReaderActionEntities = new();

    /// <summary>
    /// The operator: the one who sat down at a free console.
    /// </summary>
    [ViewVariables]
    public EntityUid? User;
}
