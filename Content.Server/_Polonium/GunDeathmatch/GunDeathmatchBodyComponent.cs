using Content.Shared._Polonium.GunDeathmatch;
using Content.Shared.DoAfter;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.GunDeathmatch;

/// <summary>
/// The server's side of <see cref="GunDeathmatchFighterComponent"/>: who the body belongs to, who has hurt it and what it holds.
/// </summary>
[RegisterComponent, UnsavedComponent, Access(typeof(GunDeathmatchSystem))]
public sealed partial class GunDeathmatchBodyComponent : Component
{
    [ViewVariables]
    public NetUserId Player;

    /// <summary>
    /// Recent damage, oldest first.
    /// </summary>
    [ViewVariables]
    public readonly List<GunDeathmatchHit> Hits = [];

    /// <summary>
    /// The melee attack whose damage is about to arrive.
    /// </summary>
    [ViewVariables]
    public (GameTick Tick, EntityUid User, GunDeathmatchHitKind Kind)? IncomingMelee;

    /// <summary>
    /// The shooter behind the explosion whose damage is about to arrive.
    /// </summary>
    [ViewVariables]
    public (GameTick Tick, EntityUid Shooter)? IncomingBlast;

    [ViewVariables]
    public GunDeathmatchStep? Step;

    /// <summary>
    /// What was drawn for the step.
    /// </summary>
    [ViewVariables]
    public EntProtoId? StepWeapon;

    /// <summary>
    /// The level has changed and the weapon has to follow. It waits for the next tick, because the old one may still be in use.
    /// </summary>
    [ViewVariables]
    public bool NeedsWeapon;

    /// <summary>
    /// In a match between teams the new weapon waits for a break in the fight, but no longer than until this moment.
    /// </summary>
    [ViewVariables]
    public TimeSpan WeaponDeadline;

    /// <summary>
    /// When the fighter last attacked or was hurt.
    /// </summary>
    [ViewVariables]
    public TimeSpan FoughtAt;

    [ViewVariables]
    public EntityUid? Weapon;

    [ViewVariables]
    public DoAfterId? Reload;

    [ViewVariables]
    public EntityUid? ReloadAction;

    /// <summary>
    /// Weapons left to throw in this life. Null if they never run out.
    /// </summary>
    [ViewVariables]
    public int? ThrownLeft;

    /// <summary>
    /// When the hand gets the next weapon to throw.
    /// </summary>
    [ViewVariables]
    public TimeSpan? NextThrown;
}

public enum GunDeathmatchHitKind : byte
{
    Weapon,
    Knife,

    /// <summary>
    /// A melee hit with the weapon of the last step.
    /// </summary>
    Finale,
}

/// <param name="Attacker">Null if nobody can be blamed for the damage.</param>
/// <param name="Weapon">What the attacker held then. Their level may change before the victim dies.</param>
public readonly record struct GunDeathmatchHit(NetUserId? Attacker, float Damage, GunDeathmatchHitKind Kind, EntProtoId? Weapon, TimeSpan Time);
