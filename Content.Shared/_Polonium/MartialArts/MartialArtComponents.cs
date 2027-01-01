// Ported from Goob Station (https://github.com/Goob-Station/Goob-Station), reworked for Polonium.
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Actions;
using Content.Shared.NPC.Prototypes;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.MartialArts;

/// <summary>
/// Knows a martial art and can perform its combos.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
[Access(typeof(SharedMartialArtsSystem))]
public sealed partial class MartialArtsKnowledgeComponent : Component
{
    /// <summary>
    /// The known style.
    /// </summary>
    [DataField(required: true), AutoNetworkedField]
    public ProtoId<MartialArtPrototype> Style;

    /// <summary>
    /// The style works only near the place where chefs start the shift, and it cannot snap necks.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool KitchenBound;

    /// <summary>
    /// How far from that place the style still works.
    /// </summary>
    [DataField]
    public float KitchenRange = 8f;

    /// <summary>
    /// How long the attacks count towards a combo.
    /// </summary>
    [DataField]
    public TimeSpan ComboTime = TimeSpan.FromSeconds(5);

    /// <summary>
    /// The attacks made on <see cref="CurrentTarget"/>, the newest last.
    /// </summary>
    [ViewVariables]
    public List<ComboAttackType> LastAttacks = new();

    /// <summary>
    /// The target of the current combo.
    /// </summary>
    [ViewVariables]
    public EntityUid? CurrentTarget;

    /// <summary>
    /// When the current combo is lost.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan ComboEnd;

    /// <summary>
    /// How many times in a row the biting combo was performed. Each one makes the next stronger.
    /// </summary>
    [ViewVariables]
    public int ConsecutiveBites;
}

/// <summary>
/// An item that teaches a martial art when read.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
[Access(typeof(SharedMartialArtsSystem))]
public sealed partial class MartialArtManualComponent : Component
{
    /// <summary>
    /// The style it teaches.
    /// </summary>
    [DataField(required: true)]
    public ProtoId<MartialArtPrototype> Style;

    /// <summary>
    /// How many times it has to be read.
    /// </summary>
    [DataField]
    public int Lessons = 1;

    /// <summary>
    /// The shortest time between two lessons.
    /// </summary>
    [DataField]
    public TimeSpan MinLessonDelay = TimeSpan.FromSeconds(30);

    /// <summary>
    /// The longest time between two lessons.
    /// </summary>
    [DataField]
    public TimeSpan MaxLessonDelay = TimeSpan.FromSeconds(90);

    /// <summary>
    /// The message after the last lesson.
    /// </summary>
    [DataField(required: true)]
    public LocId LearnedMessage;

    /// <summary>
    /// The faction that starts to like the reader.
    /// </summary>
    [DataField]
    public ProtoId<NpcFactionPrototype>? Faction;

    /// <summary>
    /// Whether the reader starts to dodge shots.
    /// </summary>
    [DataField]
    public bool TeachesDodging;

    /// <summary>
    /// What is left of the manual after the last lesson.
    /// </summary>
    [DataField]
    public EntProtoId Remains = "Ash";

    /// <summary>
    /// The sound of the burning manual.
    /// </summary>
    [DataField]
    public SoundSpecifier BurnSound = new SoundPathSpecifier("/Audio/Effects/fire.ogg");

    /// <summary>
    /// Who reads the manual. Somebody else has to start over.
    /// </summary>
    [ViewVariables]
    public EntityUid? Student;

    /// <summary>
    /// How many lessons the student has taken.
    /// </summary>
    [ViewVariables]
    public int LessonsTaken;

    /// <summary>
    /// When the student can take the next lesson.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextLesson;
}

/// <summary>
/// Clothing that lets the wearer use a martial art.
/// </summary>
[RegisterComponent]
[Access(typeof(SharedMartialArtsSystem))]
public sealed partial class ClothingMartialArtComponent : Component
{
    /// <summary>
    /// The style the wearer can use.
    /// </summary>
    [DataField(required: true)]
    public ProtoId<MartialArtPrototype> Style;

    /// <summary>
    /// Who knows the style only because of this clothing.
    /// </summary>
    [ViewVariables]
    public EntityUid? Student;
}

/// <summary>
/// A weapon that followers of a style cannot use. Carrying it also blocks their combos.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(SharedMartialArtsSystem))]
public sealed partial class MartialArtBlockedComponent : Component
{
    /// <summary>
    /// The style that rejects this weapon.
    /// </summary>
    [DataField(required: true)]
    public ProtoId<MartialArtPrototype> Style;
}

/// <summary>
/// Dodges projectiles and hitscan shots while standing.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentPause]
[Access(typeof(SharedMartialArtsSystem))]
public sealed partial class ShotDodgeComponent : Component
{
    /// <summary>
    /// The sound of a dodged shot.
    /// </summary>
    [DataField]
    public SoundSpecifier Sound = new SoundCollectionSpecifier("BulletMiss", AudioParams.Default.WithVariation(0.125f));

    /// <summary>
    /// The shortest time between two sounds.
    /// </summary>
    [DataField]
    public TimeSpan SoundCooldown = TimeSpan.FromSeconds(0.05);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextSound;
}

/// <summary>
/// Clothing or an implant that lets its user perform Krav Maga.
/// </summary>
[RegisterComponent]
[Access(typeof(SharedMartialArtsSystem))]
public sealed partial class KravMagaSourceComponent : Component
{
    /// <summary>
    /// The moves the user can ready.
    /// </summary>
    [DataField(required: true)]
    public List<EntProtoId> Actions = new();
}

/// <summary>
/// Can ready a Krav Maga move for the next unarmed hit.
/// </summary>
[RegisterComponent]
[Access(typeof(SharedMartialArtsSystem))]
public sealed partial class KravMagaComponent : Component
{
    /// <summary>
    /// The clothing and implants that give the moves. The moves are lost with the last one.
    /// </summary>
    [ViewVariables]
    public HashSet<EntityUid> Sources = new();

    /// <summary>
    /// The action with the readied move.
    /// </summary>
    [ViewVariables]
    public EntityUid? ReadiedMove;

    /// <summary>
    /// The actions given to the user.
    /// </summary>
    [ViewVariables]
    public List<EntityUid> Actions = new();
}

/// <summary>
/// An action that readies a Krav Maga move.
/// </summary>
[RegisterComponent]
[Access(typeof(SharedMartialArtsSystem))]
public sealed partial class KravMagaActionComponent : Component
{
    /// <summary>
    /// How long the target is knocked down.
    /// </summary>
    [DataField]
    public TimeSpan KnockdownTime;

    /// <summary>
    /// How long the target cannot speak.
    /// </summary>
    [DataField]
    public TimeSpan MuteTime;

    /// <summary>
    /// How long the target cannot breathe.
    /// </summary>
    [DataField]
    public TimeSpan BreathlessTime;

    /// <summary>
    /// Stamina damage of the move.
    /// </summary>
    [DataField]
    public float StaminaDamage;
}

/// <summary>
/// Cannot breathe for a while after a punch in the lungs.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
[Access(typeof(SharedMartialArtsSystem))]
public sealed partial class BreathlessComponent : Component
{
    /// <summary>
    /// When the breath comes back.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan EndTime;
}

/// <summary>
/// Held in an armbar, which ends with the pull or when the held mob gets up.
/// </summary>
[RegisterComponent]
[Access(typeof(SharedMartialArtsSystem))]
public sealed partial class ArmbarredComponent : Component
{
    /// <summary>
    /// Who holds the armbar.
    /// </summary>
    [ViewVariables]
    public EntityUid Puller;
}

/// <summary>
/// Readies a Krav Maga move.
/// </summary>
public sealed partial class KravMagaActionEvent : InstantActionEvent;
