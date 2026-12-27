// SPDX-License-Identifier: AGPL-3.0-or-later
using Content.Shared._Polonium.BloodCult.Prototypes;
using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Content.Shared.Maps;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.BloodCult;

/// <summary>Opens the list of spells to prepare.</summary>
public sealed partial class BloodCultSpellMenuEvent : InstantActionEvent;

/// <summary>Knocks down and mutes the target, leaving a mark for cult weapons.</summary>
public sealed partial class BloodCultStunEvent : EntityTargetActionEvent
{
    /// <summary>How long the target stays on the floor.</summary>
    [DataField]
    public TimeSpan KnockdownTime = TimeSpan.FromSeconds(5);

    /// <summary>How long the target can't speak.</summary>
    [DataField]
    public TimeSpan MuteTime = TimeSpan.FromSeconds(16);

    /// <summary>How long machines are disabled, since they can't be knocked down.</summary>
    [DataField]
    public TimeSpan SiliconStunTime = TimeSpan.FromSeconds(16);

    /// <summary>Stamina damage dealt at once.</summary>
    [DataField]
    public float StaminaDamage = 40f;

    /// <summary>How long the mark for cult weapons stays.</summary>
    [DataField]
    public TimeSpan MarkTime = TimeSpan.FromSeconds(15);
}

/// <summary>Sends the target to a teleport rune.</summary>
public sealed partial class BloodCultTeleportEvent : EntityTargetActionEvent;

/// <summary>Disables electronics around the caster.</summary>
public sealed partial class BloodCultEmpEvent : InstantActionEvent
{
    /// <summary>Range of the pulse.</summary>
    [DataField]
    public float Range = 5f;

    /// <summary>Energy taken from batteries.</summary>
    [DataField]
    public float Energy = 1000f;

    /// <summary>How long machines stay disabled.</summary>
    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(20);
}

/// <summary>Handcuffs a stunned target.</summary>
public sealed partial class BloodCultShacklesEvent : EntityTargetActionEvent
{
    /// <summary>Handcuffs to use.</summary>
    [DataField]
    public EntProtoId Shackles = "ShadowShackles";

    /// <summary>How long the target can't speak.</summary>
    [DataField]
    public TimeSpan MuteTime = TimeSpan.FromSeconds(5);
}

/// <summary>Makes the target see things.</summary>
public sealed partial class BloodCultHallucinationsEvent : EntityTargetActionEvent
{
    /// <summary>Status effects given to the target.</summary>
    [DataField]
    public List<EntProtoId> Effects = new();

    /// <summary>How long they last.</summary>
    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(60);
}

/// <summary>Turns metal into its cursed counterpart.</summary>
public sealed partial class BloodCultTransmuteEvent : EntityTargetActionEvent;

/// <summary>Hides or reveals runes and structures around the caster.</summary>
public sealed partial class BloodCultConcealEvent : InstantActionEvent
{
    /// <summary>Range of the spell.</summary>
    [DataField]
    public float Range = 5f;
}

/// <summary>Puts an item in the caster's hand.</summary>
public sealed partial class BloodCultSummonItemEvent : InstantActionEvent
{
    /// <summary>The item to create.</summary>
    [DataField(required: true)]
    public EntProtoId Item;

    /// <summary>Whether the spell fails when no hand is free.</summary>
    [DataField]
    public bool RequireHand;
}

/// <summary>Spawns something under a construct.</summary>
public sealed partial class BloodCultConjureEvent : InstantActionEvent
{
    /// <summary>Rune to draw.</summary>
    [DataField]
    public ProtoId<BloodRunePrototype>? Rune;

    /// <summary>Entity to create.</summary>
    [DataField]
    public EntProtoId? Entity;

    /// <summary>Floor to lay.</summary>
    [DataField]
    public ProtoId<ContentTileDefinition>? Tile;
}

/// <summary>Finishes preparing a spell.</summary>
[Serializable, NetSerializable]
public sealed partial class BloodCultPrepareDoAfterEvent : DoAfterEvent
{
    /// <summary>The spell being prepared.</summary>
    [DataField(required: true)]
    public EntProtoId Spell;

    private BloodCultPrepareDoAfterEvent()
    {
    }

    public BloodCultPrepareDoAfterEvent(EntProtoId spell)
    {
        Spell = spell;
    }

    /// <inheritdoc/>
    public override DoAfterEvent Clone() => this;
}

/// <summary>Finishes drawing a rune.</summary>
[Serializable, NetSerializable]
public sealed partial class BloodCultDrawDoAfterEvent : DoAfterEvent
{
    /// <summary>The rune being drawn.</summary>
    [DataField(required: true)]
    public ProtoId<BloodRunePrototype> Rune;

    /// <summary>Ring of blood shown while drawing.</summary>
    [DataField(required: true)]
    public NetEntity Ring;

    private BloodCultDrawDoAfterEvent()
    {
    }

    public BloodCultDrawDoAfterEvent(ProtoId<BloodRunePrototype> rune, NetEntity ring)
    {
        Rune = rune;
        Ring = ring;
    }

    /// <inheritdoc/>
    public override DoAfterEvent Clone() => this;
}

/// <summary>Finishes scraping off a rune.</summary>
[Serializable, NetSerializable]
public sealed partial class BloodCultEraseDoAfterEvent : SimpleDoAfterEvent;

/// <summary>Finishes the ritual of summoning Nar'Sie.</summary>
[Serializable, NetSerializable]
public sealed partial class BloodCultRendingDoAfterEvent : SimpleDoAfterEvent;

/// <summary>Finishes a transmutation.</summary>
[Serializable, NetSerializable]
public sealed partial class BloodCultTransmuteDoAfterEvent : DoAfterEvent
{
    /// <summary>What the target turns into.</summary>
    [DataField(required: true)]
    public EntProtoId Result;

    private BloodCultTransmuteDoAfterEvent()
    {
    }

    public BloodCultTransmuteDoAfterEvent(EntProtoId result)
    {
        Result = result;
    }

    /// <inheritdoc/>
    public override DoAfterEvent Clone() => this;
}

/// <summary>Brings a blood spear back to its owner.</summary>
public sealed partial class BloodSpearRecallEvent : InstantActionEvent;

/// <summary>Finishes draining blood from a body.</summary>
[Serializable, NetSerializable]
public sealed partial class BloodRitesDrainDoAfterEvent : SimpleDoAfterEvent;

/// <summary>Raised on a runed door that didn't open for somebody outside of the cult.</summary>
/// <param name="User">Who tried to open it.</param>
[ByRefEvent]
public readonly record struct RunedDoorRejectedEvent(EntityUid User);
