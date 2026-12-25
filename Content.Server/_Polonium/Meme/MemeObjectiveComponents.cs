namespace Content.Server._Polonium.Meme;

/// <summary>
/// Belongs to a memetic anomaly. For a steal objective the belongings of everyone it got into count.
/// </summary>
[RegisterComponent, Access(typeof(MemeObjectiveSystem))]
public sealed partial class MemeObjectiveComponent : Component;

/// <summary>
/// Requires a number of living people with a trace on the evacuation shuttle at the end.
/// </summary>
[RegisterComponent, Access(typeof(MemeObjectiveSystem))]
public sealed partial class MemeEvacuateConditionComponent : Component
{
    /// <summary>
    /// People required from a number of players up.
    /// </summary>
    [DataField(required: true)]
    public SortedDictionary<int, int> PeopleByPlayers = new();

    [DataField]
    public int Target;

    [DataField(required: true)]
    public LocId Title;
}

/// <summary>
/// Requires the target of the objective to be alive and have a trace. If they leave the round, someone else is picked.
/// </summary>
[RegisterComponent, Access(typeof(MemeObjectiveSystem))]
public sealed partial class MemeInfectConditionComponent : Component;
