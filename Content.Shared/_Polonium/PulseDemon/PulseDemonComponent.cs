using System.Numerics;
using Content.Shared.Alert;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Explosion;
using Content.Shared.Store;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.PulseDemon;

/// <summary>
/// A living surge of electricity. It lives in the power cables, feeds on batteries and hijacks APCs,
/// which it can then use to control the machines they power.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
[Access(typeof(SharedPulseDemonSystem))]
public sealed partial class PulseDemonComponent : Component
{
    public override bool SendOnlyToOwner => true;

    #region Energy

    /// <summary>
    /// Stored energy in joules. Every ability is paid with it.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float Charge = 100_000f;

    /// <summary>
    /// How much energy fits without any APC, in joules.
    /// </summary>
    [DataField]
    public float BaseMaxCharge = 100_000f;

    /// <summary>
    /// How much more energy fits for each hijacked APC, in joules.
    /// </summary>
    [DataField]
    public float MaxChargePerApc = 50_000f;

    /// <summary>
    /// Whether batteries of the machines it is in are being drained.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool Draining = true;

    /// <summary>
    /// Joules taken from an APC every <see cref="CycleTime"/>.
    /// </summary>
    [DataField]
    public float DrainPerCycle = 10_000f;

    /// <summary>
    /// SMES units and substations are drained this many times faster than APCs.
    /// </summary>
    [DataField]
    public float StorageDrainMultiplier = 10f;

    /// <summary>
    /// Joules a powered cable gives every <see cref="CycleTime"/>. Zero until upgraded.
    /// </summary>
    [DataField]
    public float CableChargePerCycle;

    #endregion

    #region Health

    /// <summary>
    /// How often the demon heals, starves and drains.
    /// </summary>
    [DataField]
    public TimeSpan CycleTime = TimeSpan.FromSeconds(2);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextCycle;

    /// <summary>
    /// Health regained every cycle with power.
    /// </summary>
    [DataField]
    public float HealthRegen = 2f;

    /// <summary>
    /// Health lost every cycle without power. The same amount is lost once more outside of cables.
    /// </summary>
    [DataField]
    public float HealthLoss = 5f;

    /// <summary>
    /// Outside of machines the demon can only heal up to this part of its health.
    /// </summary>
    [DataField]
    public float CableHealLimit = 0.5f;

    [DataField]
    public ProtoId<DamageTypePrototype> StarvationDamage = "Shock";

    /// <summary>
    /// Smallest damage of an EMP. A demon with a lot of health loses <see cref="EmpHealthPart"/> of it instead.
    /// </summary>
    [DataField]
    public float EmpDamage = 17f;

    [DataField]
    public float EmpHealthPart = 1f / 6f;

    /// <summary>
    /// How long an EMP stops the demon from healing.
    /// </summary>
    [DataField]
    public TimeSpan EmpRegenBlock = TimeSpan.FromSeconds(16);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan RegenBlockedUntil;

    #endregion

    #region Movement

    /// <summary>
    /// Whether it can leave the cables.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool SelfSustaining;

    /// <summary>
    /// Top speed outside of cables.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float OffCableSpeed = 1.2f;

    /// <summary>
    /// How close to the edge of a tile it can get when there is no cable behind it.
    /// </summary>
    [DataField]
    public float EdgeMargin = 0.2f;

    /// <summary>
    /// How often the place it is in is checked even when it doesn't move, because someone can cut the cable or lift the floor.
    /// </summary>
    [DataField]
    public TimeSpan ScanInterval = TimeSpan.FromSeconds(0.25);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextScan;

    [ViewVariables]
    public EntityUid? LastGrid;

    [ViewVariables]
    public Vector2i LastTile;

    /// <summary>
    /// The cable it is in.
    /// </summary>
    [ViewVariables]
    public EntityUid? Cable;

    /// <summary>
    /// The APC, SMES or substation it is in.
    /// </summary>
    [ViewVariables]
    public EntityUid? Machine;

    /// <summary>
    /// Whether <see cref="Machine"/> is one of <see cref="HijackedApcs"/>. The client only needs this,
    /// and unlike the machine it can't be deleted before the state is sent.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public bool InHijackedApc;

    /// <summary>
    /// Hidden under the floor, in a wall or in a machine. Nothing but an EMP hurts it then.
    /// </summary>
    [ViewVariables]
    public bool Hidden;

    /// <summary>
    /// An ability gave it away and it can't hide until then.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan RevealedUntil;

    /// <summary>
    /// The fixture that can be shot at, but only when the demon is not hidden.
    /// </summary>
    [DataField]
    public string BodyFixture = "fix1";

    /// <summary>
    /// The fixture that shocks whoever walks into the demon.
    /// </summary>
    [DataField]
    public string ShockFixture = "shock";

    /// <summary>
    /// Light radius for an empty and for a full charge.
    /// </summary>
    [DataField]
    public Vector2 LightRadius = new(1.5f, 5f);

    /// <summary>
    /// The charge that gives the biggest light.
    /// </summary>
    [DataField]
    public float LightFullCharge = 1_000_000f;

    #endregion

    #region Hijacking

    [DataField, AutoNetworkedField]
    public HashSet<EntityUid> HijackedApcs = new();

    [DataField]
    public TimeSpan HijackTime = TimeSpan.FromSeconds(20);

    /// <summary>
    /// The shortest hijack time upgrades can give.
    /// </summary>
    [DataField]
    public TimeSpan MinHijackTime = TimeSpan.FromSeconds(6);

    /// <summary>
    /// Store currency for one hijacked APC.
    /// </summary>
    [DataField]
    public ProtoId<CurrencyPrototype> Currency = "PulseDemonApc";

    /// <summary>
    /// The camera it is looking through.
    /// </summary>
    [ViewVariables]
    public EntityUid? Camera;

    #endregion

    #region Shocks

    [DataField]
    public int ShockDamage = 15;

    [DataField]
    public TimeSpan ShockTime = TimeSpan.FromSeconds(3);

    [DataField]
    public TimeSpan ShockCooldown = TimeSpan.FromSeconds(1);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextShock;

    /// <summary>
    /// Whether shocks go through insulated gloves for <see cref="StrongShockCost"/>.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool StrongShocks;

    /// <summary>
    /// Energy for one shock through insulation, in joules.
    /// </summary>
    [DataField]
    public float StrongShockCost = 200_000f;

    #endregion

    #region Abilities

    /// <summary>
    /// Remote draining takes this many cycles at once.
    /// </summary>
    [DataField]
    public float RemoteDrainMultiplier = 5f;

    /// <summary>
    /// How far from the demon, or from the camera it looks through, an EMP can be made.
    /// </summary>
    [DataField]
    public float EmpViewRange = 12f;

    [DataField]
    public float EmpRange = 1.5f;

    [DataField]
    public float EmpEnergy = 50_000f;

    [DataField]
    public TimeSpan EmpDuration = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Time between overloading a machine and the explosion.
    /// </summary>
    [DataField]
    public TimeSpan OverloadDelay = TimeSpan.FromSeconds(5);

    /// <summary>
    /// The overload needs this many upgrades to break through the hull.
    /// </summary>
    [DataField]
    public int OverloadBreachLevel = 4;

    [DataField]
    public ProtoId<ExplosionPrototype> OverloadExplosion = "Default";

    [DataField]
    public float OverloadIntensity = 40f;

    [DataField]
    public float OverloadSlope = 4f;

    [DataField]
    public float OverloadMaxTileIntensity = 8f;

    [DataField]
    public EntProtoId HopLightning = "Lightning";

    #endregion

    #region Death

    /// <summary>
    /// Range of the EMP it dies with: joules of charge for one tile, and the limits.
    /// </summary>
    [DataField]
    public float DeathEmpChargePerTile = 100_000f;

    [DataField]
    public Vector2 DeathEmpRange = new(2f, 8f);

    [DataField]
    public EntProtoId DeathDrop = "OrganPulsePacemaker";

    [DataField]
    public EntProtoId DeathEffect = "EffectSparks";

    #endregion

    #region Sounds

    [DataField]
    public SoundSpecifier? VoiceSound;

    [DataField]
    public SoundSpecifier? WailSound;

    [DataField]
    public SoundSpecifier? ZapSound;

    #endregion

    #region Alerts

    [DataField]
    public ProtoId<AlertPrototype> ChargeAlert = "PulseDemonCharge";

    [DataField]
    public ProtoId<AlertPrototype> NoPowerAlert = "PulseDemonNoPower";

    [DataField]
    public ProtoId<AlertPrototype> NoRegenAlert = "PulseDemonNoRegen";

    #endregion
}
