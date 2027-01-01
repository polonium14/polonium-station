using Content.Shared.Damage;
using Content.Shared.DoAfter;
using Content.Shared.Tag;
using Content.Shared.Tools;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Forensics;

/// <summary>
/// The detective's .38 revolver. A screwdriver changes it to take magnum rounds, which it was not made for: it may blow
/// up when fired.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class DetectiveRevolverComponent : Component
{
    /// <summary>
    /// Whether it was changed to take the stronger rounds.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool Modified;

    /// <summary>
    /// Whether the look was already picked, it can be done once.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool SkinPicked;

    /// <summary>
    /// Rounds and speed loaders it takes as it is.
    /// </summary>
    [DataField]
    public List<ProtoId<TagPrototype>> StandardAmmo = ["Cartridge38Special", "SpeedLoader38Special"];

    /// <summary>
    /// Rounds and speed loaders it takes after the change.
    /// </summary>
    [DataField]
    public List<ProtoId<TagPrototype>> ModifiedAmmo = ["CartridgeMagnum", "SpeedLoaderMagnum"];

    [DataField]
    public ProtoId<ToolQualityPrototype> ModifyTool = "Screwing";

    [DataField]
    public TimeSpan ModifyDelay = TimeSpan.FromSeconds(3);

    /// <summary>
    /// Fire rate is multiplied by this after the change.
    /// </summary>
    [DataField]
    public float ModifiedFireRate = 0.5f;

    [DataField]
    public SoundSpecifier ModifiedSound = new SoundPathSpecifier("/Audio/Weapons/Guns/Gunshots/revolver.ogg");

    /// <summary>
    /// Chance to blow up in the hand with an empty cylinder, only after the change.
    /// </summary>
    [DataField]
    public float MisfireChance = 0.7f;

    /// <summary>
    /// How much every loaded round lowers <see cref="MisfireChance"/>.
    /// </summary>
    [DataField]
    public float MisfireChancePerRound = 0.1f;

    [DataField]
    public DamageSpecifier MisfireDamage = new() { DamageDict = new() { { "Heat", 20 } } };

    [DataField]
    public float MisfireExplosionIntensity = 2f;

    /// <summary>
    /// Damage to someone who works on it while it is loaded.
    /// </summary>
    [DataField]
    public DamageSpecifier SelfShotDamage = new() { DamageDict = new() { { "Piercing", 25 } } };
}

[Serializable, NetSerializable]
public enum DetectiveRevolverSkin : byte
{
    Standard,
    Fitz,
    Police,
    Blued,
    Stainless,
    Gold,
    Leopard,
    Peacemaker,
    Panther,
}

[Serializable, NetSerializable]
public enum DetectiveRevolverVisuals : byte
{
    Skin,
}

[Serializable, NetSerializable]
public sealed partial class ModifyRevolverDoAfterEvent : SimpleDoAfterEvent;
