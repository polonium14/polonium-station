using Content.Shared.EntityEffects;
using Content.Shared.Radio;
using Content.Shared.Stacks;
using Content.Shared.Whitelist;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Xenobiology;

/// <summary>
/// A potion made out of a slime extract. The other components in this file decide what it does.
/// </summary>
[RegisterComponent, Access(typeof(SlimePotionSystem))]
public sealed partial class SlimePotionComponent : Component
{
    /// <summary>
    /// What the potion works on.
    /// </summary>
    [DataField]
    public EntityWhitelist? Whitelist;

    [DataField]
    public EntityWhitelist? Blacklist;

    [DataField]
    public int Uses = 1;

    /// <summary>
    /// The message for whoever used the potion. Gets the target and the potion's own numbers.
    /// </summary>
    [DataField(required: true)]
    public LocId Applied;
}

/// <summary>
/// Changes how a slime breeds.
/// </summary>
[RegisterComponent, Access(typeof(SlimePotionSystem))]
public sealed partial class SlimeStatPotionComponent : Component
{
    [DataField]
    public float MutationChance;

    [DataField]
    public int Extracts;

    /// <summary>
    /// Makes the slime a harmless pet that neither feeds nor splits.
    /// </summary>
    [DataField]
    public bool Docile;
}

/// <summary>
/// Lets an extract react more times.
/// </summary>
[RegisterComponent, Access(typeof(SlimePotionSystem))]
public sealed partial class SlimeExtractPotionComponent : Component
{
    [DataField]
    public int Uses = 1;
}

/// <summary>
/// Covers something with a coating that stays for good. The same coating cannot be put on twice.
/// </summary>
[RegisterComponent, Access(typeof(SlimePotionSystem))]
public sealed partial class SlimeCoatingPotionComponent : Component
{
    /// <summary>
    /// The components the coating adds. They replace the ones the target already has.
    /// </summary>
    [DataField(required: true)]
    public ComponentRegistry Components = new();
}

/// <summary>
/// Remembers which potions have been poured over this.
/// </summary>
[RegisterComponent, Access(typeof(SlimePotionSystem))]
public sealed partial class SlimeCoatedComponent : Component
{
    [DataField]
    public HashSet<EntProtoId> Potions = new();
}

/// <summary>
/// Gives a creature a radio of its own.
/// </summary>
[RegisterComponent, Access(typeof(SlimePotionSystem))]
public sealed partial class SlimeRadioPotionComponent : Component
{
    [DataField(required: true)]
    public HashSet<ProtoId<RadioChannelPrototype>> Channels = new();
}

/// <summary>
/// Applies entity effects to a creature.
/// </summary>
[RegisterComponent, Access(typeof(SlimePotionSystem))]
public sealed partial class SlimeEffectPotionComponent : Component
{
    [DataField(required: true)]
    public EntityEffect[] Effects = [];

    /// <summary>
    /// The potion works on the dead instead of the living.
    /// </summary>
    [DataField]
    public bool ForDead;
}

/// <summary>
/// Adds to a stack of material.
/// </summary>
[RegisterComponent, Access(typeof(SlimePotionSystem))]
public sealed partial class SlimeStackPotionComponent : Component
{
    [DataField(required: true)]
    public HashSet<ProtoId<StackPrototype>> Materials = new();

    [DataField]
    public int Amount = 1;
}

/// <summary>
/// Makes another extract of the same kind.
/// </summary>
[RegisterComponent, Access(typeof(SlimePotionSystem))]
public sealed partial class SlimeClonePotionComponent : Component;

/// <summary>
/// Gives a creature a new name. Other players have to agree to it.
/// </summary>
[RegisterComponent, Access(typeof(SlimePotionSystem))]
public sealed partial class SlimeNamePotionComponent : Component;

/// <summary>
/// Swaps the sex of a humanoid. Other players have to agree to it.
/// </summary>
[RegisterComponent, Access(typeof(SlimePotionSystem))]
public sealed partial class SlimeSexPotionComponent : Component;

/// <summary>
/// Moves the user's mind into a creature that has none.
/// </summary>
[RegisterComponent, Access(typeof(SlimePotionSystem))]
public sealed partial class SlimeMindPotionComponent : Component;
