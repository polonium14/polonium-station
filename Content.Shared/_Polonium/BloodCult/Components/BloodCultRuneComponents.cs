// SPDX-License-Identifier: AGPL-3.0-or-later
using Content.Shared._Polonium.BloodCult.Prototypes;
using Content.Shared.Chat;
using Content.Shared.Damage;
using Content.Shared.DoAfter;
using Content.Shared.Roles;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.BloodCult.Components;

/// <summary>
/// Dagger used to draw and scrape off runes.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class RuneDrawerComponent : Component
{
    /// <summary>
    /// How long it takes to scrape off a rune.
    /// </summary>
    [DataField]
    public TimeSpan EraseTime = TimeSpan.FromSeconds(4);

    /// <summary>
    /// Sound of cutting your own arm.
    /// </summary>
    [DataField]
    public SoundSpecifier? StartSound;

    /// <summary>
    /// Sound of a finished rune.
    /// </summary>
    [DataField]
    public SoundSpecifier? EndSound;
}

/// <summary>
/// Blood rune that cultists standing around can invoke.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CultRuneComponent : Component
{
    /// <summary>
    /// Words said by everyone who invokes the rune.
    /// </summary>
    [DataField]
    public LocId? Incantation;

    /// <summary>
    /// Whether the words are whispered or spoken out loud.
    /// </summary>
    [DataField]
    public InGameICChatType ChatType = InGameICChatType.Whisper;

    /// <summary>
    /// Cultists needed to invoke the rune.
    /// </summary>
    [DataField]
    public int RequiredInvokers = 1;

    /// <summary>
    /// How close the cultists have to stand.
    /// </summary>
    [DataField]
    public float InvokeRange = 1.5f;

    /// <summary>
    /// Damage taken by each of the cultists.
    /// </summary>
    [DataField]
    public DamageSpecifier? InvokeDamage;
}

/// <summary>
/// Blood on the floor, either a finished rune or a ring left while drawing one. Can be scraped off or blessed away.
/// </summary>
[RegisterComponent]
public sealed partial class CultBloodComponent : Component
{
    /// <summary>
    /// The rune, or the rune that is being drawn here.
    /// </summary>
    [ViewVariables]
    public ProtoId<BloodRunePrototype>? Rune;

    /// <summary>
    /// Game rule of the cult that drew it.
    /// </summary>
    [ViewVariables]
    public EntityUid? Rule;

    /// <summary>
    /// How much longer it takes to scrape this off than other runes.
    /// </summary>
    [DataField]
    public TimeSpan ExtraEraseTime;
}

/// <summary>
/// Converts, imprisons or sacrifices whoever lies on the rune.
/// </summary>
[RegisterComponent]
public sealed partial class CultRuneOfferingComponent : Component
{
    /// <summary>
    /// How far from the middle of the rune a victim can lie.
    /// </summary>
    [DataField]
    public float Range = 0.5f;

    /// <summary>
    /// Cultists needed to convert or imprison somebody.
    /// </summary>
    [DataField]
    public int ConvertInvokers = 2;

    /// <summary>
    /// Cultists needed to sacrifice a living person.
    /// </summary>
    [DataField]
    public int SacrificeInvokers = 3;

    /// <summary>
    /// Part of the injuries that a conversion heals.
    /// </summary>
    [DataField]
    public float ConvertHealing = 0.75f;

    /// <summary>
    /// Item given to a new cultist.
    /// </summary>
    [DataField]
    public EntProtoId ConvertGift = "RitualDagger";

    /// <summary>
    /// Handcuffs put on a prisoner when there is no room for another cultist.
    /// </summary>
    [DataField]
    public EntProtoId PrisonerShackles = "PhantomShackles";

    /// <summary>
    /// Jobs that can't be converted, only sacrificed.
    /// </summary>
    [DataField]
    public List<ProtoId<JobPrototype>> UnconvertibleJobs = new();

    /// <summary>
    /// Shard that catches the mind of a sacrificed person.
    /// </summary>
    [DataField]
    public EntProtoId Shard = "SoulShard";

    /// <summary>
    /// How long a new cultist lies on the rune.
    /// </summary>
    [DataField]
    public TimeSpan ConvertParalysis = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Sound of a finished offering.
    /// </summary>
    [DataField]
    public SoundSpecifier? Sound;
}

/// <summary>
/// Empowers the cultist who invokes the rune.
/// </summary>
[RegisterComponent]
public sealed partial class CultRuneEmpowerComponent : Component;

/// <summary>
/// Moves everyone on the rune to another named rune.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CultRuneTeleportComponent : Component
{
    /// <summary>
    /// Longest name a rune can have.
    /// </summary>
    public const int MaxNameLength = 32;

    /// <summary>
    /// Name shown on the list of destinations.
    /// </summary>
    [DataField(serverOnly: true)]
    public string Label = string.Empty;

    /// <summary>
    /// How far from the middle of the rune people are moved.
    /// </summary>
    [DataField]
    public float Range = 0.65f;
}

/// <summary>
/// Pulls a distant cultist to the rune.
/// </summary>
[RegisterComponent]
public sealed partial class CultRuneSummonComponent : Component;

/// <summary>
/// Brings a dead cultist back in exchange for sacrificed souls.
/// </summary>
[RegisterComponent]
public sealed partial class CultRuneReviveComponent : Component
{
    /// <summary>
    /// How far from the middle of the rune a body can lie.
    /// </summary>
    [DataField]
    public float Range = 0.5f;

    /// <summary>
    /// Sacrificed souls needed for one resurrection.
    /// </summary>
    [DataField]
    public int Cost = 3;
}

/// <summary>
/// Turns the rune into a barrier.
/// </summary>
[RegisterComponent]
public sealed partial class CultRuneBarrierComponent : Component
{
    /// <summary>
    /// The barrier to put in place of the rune.
    /// </summary>
    [DataField]
    public EntProtoId Barrier = "BloodCultBarrier";
}

/// <summary>
/// Boils the blood of everyone outside of the cult who can see the rune.
/// </summary>
[RegisterComponent]
public sealed partial class CultRuneBloodBoilComponent : Component
{
    /// <summary>
    /// How far the rune reaches.
    /// </summary>
    [DataField]
    public float Range = 7f;

    /// <summary>
    /// Damage dealt to each victim.
    /// </summary>
    [DataField(required: true)]
    public DamageSpecifier Damage = default!;

    /// <summary>
    /// Fire stacks given to each victim.
    /// </summary>
    [DataField]
    public float FireStacks = 1f;

    /// <summary>
    /// Sound of the boiling blood.
    /// </summary>
    [DataField]
    public SoundSpecifier? Sound;
}

/// <summary>
/// Tears the veil and calls Nar'Sie.
/// </summary>
[RegisterComponent]
public sealed partial class CultRuneRendingComponent : Component
{
    /// <summary>
    /// How long the ritual takes.
    /// </summary>
    [DataField]
    public TimeSpan Time = TimeSpan.FromSeconds(40);

    /// <summary>
    /// What comes through.
    /// </summary>
    [DataField]
    public EntProtoId Summon = "MobNarsieSpawn";

    /// <summary>
    /// Sound played to the whole station when the ritual starts.
    /// </summary>
    [DataField]
    public SoundSpecifier? StartSound;

    /// <summary>
    /// The ritual going on now.
    /// </summary>
    [ViewVariables]
    public DoAfterId? Ritual;

    /// <summary>
    /// How often to check that enough cultists still take part in the ritual.
    /// </summary>
    [DataField]
    public TimeSpan CheckInterval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// When to check that again.
    /// </summary>
    [ViewVariables]
    public TimeSpan NextCheck;
}

/// <summary>
/// Left on a body that was already given to Nar'Sie, so it can't be offered again until somebody revives it.
/// </summary>
[RegisterComponent]
public sealed partial class BloodCultSacrificedComponent : Component;
