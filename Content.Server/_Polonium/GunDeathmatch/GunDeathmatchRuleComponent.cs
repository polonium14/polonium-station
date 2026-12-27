using Content.Shared.Maps;
using Content.Shared._Polonium.GunDeathmatch;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Dataset;
using Content.Shared.FixedPoint;
using Content.Shared.Roles;
using Robust.Shared.Audio;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Generic;

namespace Content.Server._Polonium.GunDeathmatch;

/// <summary>
/// Everyone fights everyone, and every few kills bring the next weapon of the ladder.
/// The first to win a fight with the last one wins the match. What players see of it is in <see cref="GunDeathmatchMatchComponent"/>.
/// </summary>
[RegisterComponent, Access(typeof(GunDeathmatchSystem))]
public sealed partial class GunDeathmatchRuleComponent : Component
{
    /// <summary>
    /// After this long the highest level wins.
    /// </summary>
    [DataField]
    public TimeSpan Duration = TimeSpan.FromMinutes(20);

    /// <summary>
    /// How long the results stay before the lobby.
    /// </summary>
    [DataField]
    public TimeSpan RestartDelay = TimeSpan.FromSeconds(30);

    [DataField]
    public ProtoId<StartingGearPrototype>? Gear;

    #region Body

    /// <summary>
    /// Replaces the resistances of the species.
    /// </summary>
    [DataField(required: true)]
    public ProtoId<DamageModifierSetPrototype> DamageModifiers;

    /// <summary>
    /// Put on every body in place of what the species has, so that all of them fight on equal terms.
    /// </summary>
    [DataField]
    public ComponentRegistry BodyComponents = new();

    /// <summary>
    /// Taken off every body.
    /// </summary>
    [DataField(customTypeSerializer: typeof(CustomHashSetSerializer<string, ComponentNameSerializer>))]
    public HashSet<string> RemovedComponents = [];

    /// <summary>
    /// The most damage a fighter takes from one explosion of their own.
    /// </summary>
    [DataField]
    public float OwnBlastLimit = 40f;

    [DataField]
    public TimeSpan RespawnDelay = TimeSpan.FromSeconds(5);

    [DataField]
    public TimeSpan ProtectionTime = TimeSpan.FromSeconds(2);

    /// <summary>
    /// An enemy closer than this with a clear line of sight makes a spawn point a bad one.
    /// </summary>
    [DataField]
    public float SpawnSightRange = 14f;

    /// <summary>
    /// The spawn is drawn from this many of the best points, so that it cannot be camped.
    /// </summary>
    [DataField]
    public int SpawnChoices = 3;

    #endregion

    #region Bots

    /// <summary>
    /// How many fighters each map needs. Bots stand in for the missing players, maps left out get none.
    /// </summary>
    [DataField]
    public Dictionary<ProtoId<GameMapPrototype>, int> Fighters = [];

    [DataField(required: true)]
    public ProtoId<LocalizedDatasetPrototype> BotNames;

    /// <summary>
    /// Put on the body of a bot, its brain among other things.
    /// </summary>
    [DataField]
    public ComponentRegistry BotComponents = new();

    /// <summary>
    /// How many fighters this arena needs.
    /// </summary>
    [ViewVariables]
    public int Places;

    #endregion

    #region Scoring

    [DataField]
    public int KillPoints = 2;

    [DataField]
    public int LeaderKillPoints = 4;

    /// <summary>
    /// The first level on which being alone in the lead makes one the leader.
    /// </summary>
    [DataField]
    public int LeaderFromLevel = 4;

    [DataField]
    public int SuicidePenalty = 2;

    /// <summary>
    /// Damage done to the victim within <see cref="HitMemory"/>, and the points it brings if somebody else kills them.
    /// </summary>
    [DataField]
    public Dictionary<int, int> AssistPoints = new() { { 30, 1 }, { 50, 2 } };

    /// <summary>
    /// How long a hit counts towards a kill or an assist.
    /// </summary>
    [DataField]
    public TimeSpan HitMemory = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Share of the victim's health that has to be taken with a knife to steal a level from them.
    /// </summary>
    [DataField]
    public float KnifeShare = 0.5f;

    /// <summary>
    /// Health the killer gets back.
    /// </summary>
    [DataField]
    public float KillHeal = 40f;

    #endregion

    #region Litter

    /// <summary>
    /// Blood that a fighter leaves on the floor when they die.
    /// </summary>
    [DataField]
    public FixedPoint2 DeathBlood = 30;

    [DataField]
    public TimeSpan BodyTime = TimeSpan.FromSeconds(20);

    [DataField]
    public TimeSpan TrashTime = TimeSpan.FromSeconds(20);

    [DataField]
    public TimeSpan AmmoTime = TimeSpan.FromSeconds(30);

    [DataField]
    public TimeSpan StainTime = TimeSpan.FromSeconds(45);

    /// <summary>
    /// With more small things than this on the floor the oldest ones go early.
    /// </summary>
    [DataField]
    public int MaxLitter = 300;

    #endregion

    #region Sounds

    [DataField]
    public SoundSpecifier? KillSound;

    [DataField]
    public SoundSpecifier? LevelUpSound;

    [DataField]
    public SoundSpecifier? LevelLostSound;

    [DataField]
    public SoundSpecifier? AnnouncementSound;

    [DataField]
    public SoundSpecifier? VictorySound;

    #endregion

    /// <summary>
    /// Everyone who has taken part, also those who left.
    /// </summary>
    [ViewVariables]
    public readonly Dictionary<NetUserId, GunDeathmatchContestant> Contestants = [];

    [ViewVariables]
    public GunDeathmatchContestant? Leader;

    [ViewVariables]
    public GunDeathmatchContestant? Winner;

    /// <summary>
    /// The map the match takes place on.
    /// </summary>
    [ViewVariables]
    public MapId Arena = MapId.Nullspace;

    [ViewVariables]
    public TimeSpan NextUpkeep;

    /// <summary>
    /// What lay on the arena before the match. It belongs to the map and stays.
    /// </summary>
    [ViewVariables]
    public HashSet<EntityUid>? Scenery;
}
