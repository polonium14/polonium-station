// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.BloodCult.Prototypes;
using Content.Shared.NPC.Prototypes;
using Content.Shared.Radio;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.BloodCult.Components;

/// <summary>
/// Game rule of the blood cult. Keeps everything the whole cult shares: its limit, prisoners, power and rituals.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class BloodCultRuleComponent : Component
{
    #region Limit

    /// <summary>
    /// One living cultist is allowed for this many players.
    /// </summary>
    [DataField]
    public int PlayersPerCultist = 5;

    /// <summary>
    /// The limit is never lower than this.
    /// </summary>
    [DataField]
    public int MinLimit = 5;

    /// <summary>
    /// The limit is never higher than this.
    /// </summary>
    [DataField]
    public int MaxLimit = 9;

    /// <summary>
    /// Highest number of living cultists allowed so far. Never goes down.
    /// </summary>
    [DataField]
    public int Limit;

    /// <summary>
    /// People who wait in shackles until there is room for them.
    /// </summary>
    [ViewVariables]
    public HashSet<EntityUid> Prisoners = new();

    /// <summary>
    /// Minds that already counted as a new soul.
    /// </summary>
    [ViewVariables]
    public HashSet<EntityUid> CountedSouls = new();

    /// <summary>
    /// Souls that can still be traded for a resurrection. A cult starts with enough for one.
    /// </summary>
    [DataField]
    public int Souls = 3;

    /// <summary>
    /// How many people were sacrificed.
    /// </summary>
    [DataField]
    public int Sacrificed;

    #endregion

    #region Power

    /// <summary>
    /// Power gathered with rituals, up to <see cref="FullPower"/>.
    /// </summary>
    [DataField]
    public int Power;

    /// <summary>
    /// Power at which the eyes of all cultists start to glow.
    /// </summary>
    [DataField]
    public int EyesPower = 40;

    /// <summary>
    /// Power at which halos appear over the heads of all cultists.
    /// </summary>
    [DataField]
    public int HaloPower = 75;

    /// <summary>
    /// Power needed to call Nar'Sie.
    /// </summary>
    [DataField]
    public int FullPower = 100;

    /// <summary>
    /// Time between the warning and the change of looks.
    /// </summary>
    [DataField]
    public TimeSpan MarksDelay = TimeSpan.FromSeconds(20);

    /// <summary>
    /// When the eyes start to glow.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? EyesTime;

    /// <summary>
    /// When the halos appear.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? HaloTime;

    /// <summary>
    /// Whether the eyes glow already.
    /// </summary>
    [DataField]
    public bool Eyes;

    /// <summary>
    /// Whether the halos appeared already.
    /// </summary>
    [DataField]
    public bool Halo;

    #endregion

    #region Rituals

    /// <summary>
    /// Rituals each cultist has at once.
    /// </summary>
    [DataField]
    public int PersonalRituals = 2;

    /// <summary>
    /// Rituals the whole cult has at once.
    /// </summary>
    [DataField]
    public int SharedRituals = 3;

    /// <summary>
    /// Rituals of each cultist, by their mind.
    /// </summary>
    [ViewVariables]
    public Dictionary<EntityUid, List<CultRitualState>> Personal = new();

    /// <summary>
    /// Rituals of the whole cult.
    /// </summary>
    [ViewVariables]
    public List<CultRitualState> Shared = new();

    #endregion

    #region Ending

    /// <summary>
    /// Whether Nar'Sie was called.
    /// </summary>
    [DataField]
    public bool NarsieSummoned;

    /// <summary>
    /// Time between the arrival of Nar'Sie and the end of the round.
    /// </summary>
    [DataField]
    public TimeSpan EndDelay = TimeSpan.FromSeconds(60);

    /// <summary>
    /// When the round ends.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? EndTime;

    /// <summary>
    /// What living cultists turn into once Nar'Sie comes.
    /// </summary>
    [DataField]
    public EntProtoId Harvester = "ConstructHarvester";

    #endregion

    /// <summary>
    /// How many times the emergency shuttle was cursed.
    /// </summary>
    [DataField]
    public int ShuttleCurses;

    /// <summary>
    /// Mind role of a cultist.
    /// </summary>
    [DataField]
    public EntProtoId CultistRole = "MindRoleBloodCultist";

    /// <summary>
    /// Mind role of a construct or a soul in a shard.
    /// </summary>
    [DataField]
    public EntProtoId ConstructRole = "MindRoleBloodCultConstruct";

    /// <summary>
    /// Objectives of every cultist.
    /// </summary>
    [DataField]
    public List<EntProtoId> Objectives = new()
    {
        "BloodCultPowerObjective",
        "BloodCultNarsieObjective",
    };

    /// <summary>
    /// Faction of the cult.
    /// </summary>
    [DataField]
    public ProtoId<NpcFactionPrototype> Faction = "BloodCult";

    /// <summary>
    /// Channel the cult talks on.
    /// </summary>
    [DataField]
    public ProtoId<RadioChannelPrototype> Channel = "BloodCult";

    /// <summary>
    /// Sound played to somebody who joins the cult.
    /// </summary>
    [DataField]
    public SoundSpecifier? GreetingSound = new SoundPathSpecifier("/Audio/Ambience/Antag/cultist_start.ogg");
}

/// <summary>
/// Progress of one ritual.
/// </summary>
public sealed class CultRitualState(ProtoId<CultRitualPrototype> ritual)
{
    /// <summary>
    /// The ritual.
    /// </summary>
    public readonly ProtoId<CultRitualPrototype> Ritual = ritual;

    /// <summary>
    /// How much of it is done.
    /// </summary>
    public int Progress;

    /// <summary>
    /// Targets that were already counted.
    /// </summary>
    public readonly HashSet<string> Targets = new();
}
