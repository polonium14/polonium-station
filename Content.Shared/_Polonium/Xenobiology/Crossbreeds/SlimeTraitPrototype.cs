using Content.Shared.Damage;
using Content.Shared.EntityEffects;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Xenobiology.Crossbreeds;

/// <summary>
/// A lasting change to a slime. Its offspring inherit it.
/// </summary>
[Prototype]
public sealed partial class SlimeTraitPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// What somebody looking at the slime can tell.
    /// </summary>
    [DataField(required: true)]
    public LocId Description;

    /// <summary>
    /// Offspring on top of the usual number.
    /// </summary>
    [DataField]
    public int ExtraOffspring;

    /// <summary>
    /// Extracts on top of the usual number.
    /// </summary>
    [DataField]
    public int ExtraExtracts;

    /// <summary>
    /// How many of the offspring are born as adults.
    /// </summary>
    [DataField]
    public int AdultOffspring;

    /// <summary>
    /// How many of the offspring are sure to be of the same breed as their parent.
    /// </summary>
    [DataField]
    public int FaithfulOffspring;

    /// <summary>
    /// If there are any, the offspring are all of random breeds from this list.
    /// </summary>
    [DataField]
    public List<ProtoId<SlimeBreedPrototype>> OffspringBreeds = new();

    [DataField]
    public float SpeedMultiplier = 1f;

    /// <summary>
    /// Multiplies the damage of the slime's hits and of its feeding.
    /// </summary>
    [DataField]
    public float DamageMultiplier = 1f;

    /// <summary>
    /// Multiplies how filling the slime's food is.
    /// </summary>
    [DataField]
    public float NutritionMultiplier = 1f;

    /// <summary>
    /// The slime never hunts people, however hungry it gets.
    /// </summary>
    [DataField]
    public bool SparesPeople;

    /// <summary>
    /// Applied to the damage the slime takes.
    /// </summary>
    [DataField]
    public DamageModifierSet? Armor;

    /// <summary>
    /// Applied to the living slime every <see cref="Interval"/>.
    /// </summary>
    [DataField]
    public EntityEffect[] Effects = [];

    [DataField]
    public TimeSpan Interval = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Applied to everyone the slime hits or wraps itself around.
    /// </summary>
    [DataField]
    public EntityEffect[] AttackEffects = [];

    /// <summary>
    /// Added to the slime for good.
    /// </summary>
    [DataField]
    public ComponentRegistry Components = new();
}
