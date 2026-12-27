using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.GunDeathmatch;

/// <summary>
/// The weapons a Gun Deathmatch player goes through, in order. The last step is the finale: a kill made in melee
/// with its weapon wins the match, points do not pass it.
/// </summary>
[Prototype]
public sealed partial class GunDeathmatchLadderPrototype : IPrototype
{
    /// <inheritdoc/>
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public List<GunDeathmatchStep> Steps = [];

    /// <summary>
    /// Put on the weapon of every step but the last one, so that any of them can also be used as a knife.
    /// </summary>
    [DataField]
    public ComponentRegistry KnifeComponents = new();

    public int LastLevel => Steps.Count;

    /// <summary>
    /// The step of a level, counted from 1.
    /// </summary>
    public GunDeathmatchStep GetStep(int level)
    {
        return Steps[level - 1];
    }
}

[DataDefinition]
public sealed partial class GunDeathmatchStep
{
    /// <summary>
    /// One of these is drawn for everyone before the match.
    /// </summary>
    [DataField(required: true)]
    public List<EntProtoId> Weapons = [];

    /// <summary>
    /// Weapons of equal strength, one for each team. A match between teams draws one of these sets.
    /// If there are none, both sides get the same weapon.
    /// </summary>
    [DataField]
    public List<Dictionary<ProtoId<GunDeathmatchTeamPrototype>, EntProtoId>> TeamWeapons = [];

    /// <summary>
    /// Points a single player needs to leave the step.
    /// </summary>
    [DataField]
    public int Cost = 4;

    /// <summary>
    /// How long it takes to fill the weapon up again.
    /// </summary>
    [DataField]
    public TimeSpan ReloadTime = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Whether everyone hears that somebody got this far.
    /// </summary>
    [DataField]
    public bool Announced;

    /// <summary>
    /// Weapons to throw, handed out one at a time. If it is the drawn weapon, nothing else is given.
    /// </summary>
    [DataField]
    public GunDeathmatchThrown? Thrown;

    /// <summary>
    /// Put on the player's body for as long as they stay on the step.
    /// </summary>
    [DataField]
    public ComponentRegistry FighterComponents = new();
}

[DataDefinition]
public sealed partial class GunDeathmatchThrown
{
    [DataField(required: true)]
    public EntProtoId Weapon;

    /// <summary>
    /// How many there are for one life. Null if they never run out.
    /// </summary>
    [DataField]
    public int? Count;

    /// <summary>
    /// How long the hand stays empty after a throw.
    /// </summary>
    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(1);
}
