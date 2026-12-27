// SPDX-License-Identifier: AGPL-3.0-or-later
using Content.Shared.Damage;
using Content.Shared.FixedPoint;
using Content.Shared.Stacks;
using Content.Shared.Whitelist;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.BloodCult.Components;

/// <summary>
/// Lets a cultist carve single-use spells into their own flesh.
/// </summary>
[RegisterComponent]
public sealed partial class BloodCultSpellsComponent : Component
{
    /// <summary>
    /// Spells that can be prepared.
    /// </summary>
    [DataField]
    public List<EntProtoId> Available = new()
    {
        "ActionBloodCultStun",
        "ActionBloodCultTeleport",
        "ActionBloodCultEmp",
        "ActionBloodCultShadowShackles",
        "ActionBloodCultHallucinations",
        "ActionBloodCultTwistedConstruction",
        "ActionBloodCultConceal",
        "ActionBloodCultSummonRitualDagger",
        "ActionBloodCultBloodRites",
    };

    /// <summary>
    /// Action that opens the list of spells.
    /// </summary>
    [DataField]
    public EntProtoId MenuAction = "ActionBloodCultSpells";

    /// <summary>
    /// The spawned <see cref="MenuAction"/>.
    /// </summary>
    [ViewVariables]
    public EntityUid? MenuActionEntity;

    /// <summary>
    /// Actions of the prepared spells.
    /// </summary>
    [ViewVariables]
    public List<EntityUid> Prepared = new();

    /// <summary>
    /// How many spells can be held at once.
    /// </summary>
    [DataField]
    public int Limit = 1;

    /// <summary>
    /// How many spells can be held at once while empowered.
    /// </summary>
    [DataField]
    public int EmpoweredLimit = 4;

    /// <summary>
    /// How long it takes to prepare a spell.
    /// </summary>
    [DataField]
    public TimeSpan PrepareTime = TimeSpan.FromSeconds(10);

    /// <summary>
    /// How long it takes to prepare a spell while empowered.
    /// </summary>
    [DataField]
    public TimeSpan EmpoweredPrepareTime = TimeSpan.FromSeconds(4);

    /// <summary>
    /// Blood lost when preparing a spell.
    /// </summary>
    [DataField]
    public FixedPoint2 BloodCost = 20;

    /// <summary>
    /// Blood lost when preparing a spell while empowered.
    /// </summary>
    [DataField]
    public FixedPoint2 EmpoweredBloodCost = 4;

    /// <summary>
    /// Who the teleport spell was cast on, while its destination is being picked.
    /// </summary>
    [ViewVariables]
    public EntityUid? TeleportTarget;

    /// <summary>
    /// Teleport spell waiting for a destination.
    /// </summary>
    [ViewVariables]
    public EntityUid? TeleportAction;

    /// <summary>
    /// How far from the caster the target of the teleport spell can be.
    /// </summary>
    [DataField]
    public float TeleportRange = 2f;

    /// <summary>
    /// Blood kept from the last <see cref="BloodRitesAuraComponent"/>.
    /// </summary>
    [ViewVariables]
    public FixedPoint2 StoredBlood;
}

/// <summary>
/// Put on the action of a prepared spell.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class BloodCultSpellComponent : Component
{
    /// <summary>
    /// Words the caster whispers.
    /// </summary>
    [DataField]
    public LocId? Incantation;

    /// <summary>
    /// Damage the caster takes each time the spell works.
    /// </summary>
    [DataField]
    public DamageSpecifier? Cost;

    /// <summary>
    /// Sound played on the caster.
    /// </summary>
    [DataField]
    public SoundSpecifier? Sound;
}

/// <summary>
/// Put on the action of the transmutation spell. Tells what it can change and into what.
/// </summary>
[RegisterComponent]
public sealed partial class BloodCultTransmuteComponent : Component
{
    /// <summary>
    /// Things that can be changed. The first entry that fits is used.
    /// </summary>
    [DataField(required: true)]
    public List<BloodCultTransmuteEntry> Entries = new();
}

/// <summary>
/// One change the transmutation spell can make.
/// </summary>
[DataDefinition]
public sealed partial class BloodCultTransmuteEntry
{
    /// <summary>
    /// Stack that can be changed, the amount stays the same.
    /// </summary>
    [DataField]
    public ProtoId<StackPrototype>? Stack;

    /// <summary>
    /// How much of the stack is used up for one result. Without it the whole stack changes one to one.
    /// </summary>
    [DataField]
    public int? Count;

    /// <summary>
    /// Entity prototype that can be changed.
    /// </summary>
    [DataField]
    public EntProtoId? Prototype;

    /// <summary>
    /// Entities that can be changed.
    /// </summary>
    [DataField]
    public EntityWhitelist? Whitelist;

    /// <summary>
    /// What the target turns into.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId Result;

    /// <summary>
    /// How long the change takes.
    /// </summary>
    [DataField]
    public TimeSpan Time = TimeSpan.FromSeconds(2);
}

/// <summary>
/// Left on a victim of the stunning spell. A hit with a cult weapon sets it off.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentPause]
public sealed partial class BloodCultCombatMarkComponent : Component
{
    /// <summary>
    /// When the mark fades.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan EndTime;
}

/// <summary>
/// Hidden by the spell of concealment and brought back by the same spell.
/// </summary>
[RegisterComponent]
public sealed partial class BloodCultConcealableComponent : Component
{
    /// <summary>
    /// Whether it is hidden now.
    /// </summary>
    [DataField]
    public bool Concealed;

    /// <summary>
    /// Entity it pretends to be. Without one it disappears completely.
    /// </summary>
    [DataField]
    public EntProtoId? Disguise;

    /// <summary>
    /// Whether it could be bumped into before it disappeared.
    /// </summary>
    [ViewVariables]
    public bool Collidable;
}
