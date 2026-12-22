using System.Text;
using Content.Shared._Polonium.Forensics;
using Content.Shared._Shitmed.Medical.Surgery.Tools;
using Content.Shared.Administration.Logs;
using Content.Shared.Armor;
using Content.Shared.Body;
using Content.Shared.Chemistry;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Explosion.Components;
using Content.Shared.FixedPoint;
using Content.Shared.Gibbing;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Projectiles;
using Content.Shared.Verbs;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Server.Containers;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Spawners;

namespace Content.Server._Polonium.Forensics;

/// <summary>
/// Marks a gun leaves on its casings and bullets, gunshot residue on the shooter, and what is left of a bullet
/// after it hit something.
/// </summary>
public sealed partial class BallisticsSystem : EntitySystem
{
    [Dependency] private ContainerSystem _container = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private ForensicTracesSystem _traces = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private TransformSystem _transform = default!;

    private static readonly EntProtoId Fragment = "BulletFragment";
    private static readonly EntProtoId FloorResidue = "GunshotResidue";
    private static readonly ProtoId<DamageGroupPrototype> Brute = "Brute";
    private static readonly ProtoId<DamageTypePrototype> Piercing = "Piercing";

    /// <summary>
    /// What washes gunshot residue off.
    /// </summary>
    private static readonly HashSet<ProtoId<ReagentPrototype>> Washing = ["Water", "SoapReagent", "SpaceCleaner", "Bleach"];

    // No 0/O or 1/I, they look alike on a printout.
    private const string SignatureAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    /// <summary>
    /// Weaker bullets (toys, practice rounds) leave no evidence.
    /// </summary>
    private static readonly FixedPoint2 MinBulletDamage = 5;

    private const float WallFragmentChance = 0.25f;
    private const float RangeEndFragmentChance = 0.15f;
    private const float FloorResidueChance = 0.3f;
    private const float LodgeChance = 0.2f;
    private const float LodgeChancePerTile = 0.03f;

    private static readonly TimeSpan RemoveByHandDelay = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan RemoveByHemostatDelay = TimeSpan.FromSeconds(3);
    private static readonly FixedPoint2 RemoveByHandDamage = 8;
    private static readonly FixedPoint2 RemoveByHemostatDamage = 2;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CartridgeAmmoComponent, AmmoShotEvent>(OnCartridgeShot);
        SubscribeLocalEvent<RevolverAmmoProviderComponent, AmmoShotEvent>(OnRevolverShot);
        SubscribeLocalEvent<GunComponent, GunShotEvent>(OnGunShot);
        SubscribeLocalEvent<BallisticTraceComponent, ProjectileHitEvent>(OnBulletHit);
        SubscribeLocalEvent<BallisticTraceComponent, TimedDespawnEvent>(OnBulletSpent);
        SubscribeLocalEvent<LodgedBulletsComponent, GetVerbsEvent<InteractionVerb>>(OnGetVerbs);
        SubscribeLocalEvent<LodgedBulletsComponent, RemoveLodgedBulletDoAfterEvent>(OnBulletRemoved);
        SubscribeLocalEvent<LodgedBulletsComponent, BeingGibbedEvent>(OnGibbed);
        SubscribeLocalEvent<ForensicTracesComponent, ReactionEntityEvent>(OnWashed);
        SubscribeLocalEvent<ForensicScanEvent>(OnScan);
    }

    /// <summary>
    /// The marks of a gun, made up the first time they are needed.
    /// </summary>
    public string GetSignature(EntityUid gun)
    {
        var comp = EnsureComp<BallisticGunComponent>(gun);
        if (comp.Signature != string.Empty)
            return comp.Signature;

        var signature = new StringBuilder(9);
        for (var i = 0; i < 8; i++)
        {
            if (i == 4)
                signature.Append('-');

            signature.Append(SignatureAlphabet[_random.Next(SignatureAlphabet.Length)]);
        }

        return comp.Signature = signature.ToString();
    }

    /// <summary>
    /// Whether the cartridge fires a real bullet, as opposed to toys, practice rounds, grenades and rockets.
    /// </summary>
    private bool IsLiveRound(CartridgeAmmoComponent cartridge)
    {
        return ProtoMan.TryIndex(cartridge.Prototype, out var bullet)
               && bullet.TryComp<ProjectileComponent>(out var projectile, Factory)
               && !bullet.HasComp<ExplosiveComponent>(Factory)
               && GetBruteDamage(projectile.Damage) >= MinBulletDamage;
    }

    private FixedPoint2 GetBruteDamage(DamageSpecifier damage)
    {
        return damage.TryGetDamageInGroup(ProtoMan.Index(Brute), out var brute) ? brute : FixedPoint2.Zero;
    }

    /// <summary>
    /// The name the round was made with, a label stuck on the casing must not get into the report.
    /// </summary>
    private string GetRoundName(EntityUid cartridge)
    {
        return Prototype(cartridge)?.Name ?? Name(cartridge);
    }

    private void OnCartridgeShot(Entity<CartridgeAmmoComponent> ent, ref AmmoShotEvent args)
    {
        if (IsLiveRound(ent.Comp))
            MarkShot(ent, args.FiredProjectiles, out _);
    }

    /// <summary>
    /// Revolvers hand out bare bullets and keep the casings, so the cartridge gets no event of its own.
    /// </summary>
    private void OnRevolverShot(Entity<RevolverAmmoProviderComponent> ent, ref AmmoShotEvent args)
    {
        foreach (var slot in ent.Comp.AmmoSlots)
        {
            // Casings from the earlier shots are marked already.
            if (slot is not { } cartridge
                || HasComp<BallisticTraceComponent>(cartridge)
                || !TryComp<CartridgeAmmoComponent>(cartridge, out var ammo)
                || !ammo.Spent
                || !IsLiveRound(ammo)
                || !MarkShot(cartridge, args.FiredProjectiles, out var shooter))
                continue;

            LeaveResidue(ent, shooter, GetRoundName(cartridge));
        }
    }

    /// <summary>
    /// Leaves the marks of the gun on a casing and the bullets fired from it.
    /// </summary>
    /// <returns>False if none of the bullets came from this casing.</returns>
    private bool MarkShot(EntityUid cartridge, List<EntityUid> bullets, out EntityUid? shooter)
    {
        shooter = null;
        var round = GetRoundName(cartridge);
        string? signature = null;
        foreach (var bullet in bullets)
        {
            // The list holds every bullet of the shot, also those from the previous cartridges.
            if (HasComp<BallisticTraceComponent>(bullet)
                || !TryComp<ProjectileComponent>(bullet, out var projectile)
                || projectile.Weapon is not { } gun)
                continue;

            shooter ??= projectile.Shooter;
            signature ??= GetSignature(gun);
            var trace = AddComp<BallisticTraceComponent>(bullet);
            trace.Signature = signature;
            trace.Round = round;
            trace.FiredFrom = _transform.GetMapCoordinates(gun);
        }

        if (signature == null)
            return false;

        var casing = EnsureComp<BallisticTraceComponent>(cartridge);
        casing.Signature = signature;
        casing.Round = round;
        casing.Casing = true;
        return true;
    }

    private void OnGunShot(Entity<GunComponent> ent, ref GunShotEvent args)
    {
        foreach (var (uid, shootable) in args.Ammo)
        {
            if (uid is not { } cartridge
                || TerminatingOrDeleted(cartridge)
                || shootable is not CartridgeAmmoComponent ammo
                || !IsLiveRound(ammo))
                continue;

            LeaveResidue(ent, args.User, GetRoundName(cartridge));
        }
    }

    private void LeaveResidue(EntityUid gun, EntityUid? shooter, string round)
    {
        _traces.AddGunshotResidue(gun, round);

        if (shooter is not { } user || user == gun || !Exists(user))
            return;

        var hands = _inventory.TryGetSlotEntity(user, "gloves", out var gloves) ? gloves.Value : user;
        _traces.AddGunshotResidue(hands, round);

        if (_random.Prob(FloorResidueChance))
            LeaveFloorResidue(user, round);
    }

    private void LeaveFloorResidue(EntityUid user, string round)
    {
        var coords = Transform(user).Coordinates;
        if (_transform.GetGrid(coords) == null)
            return;

        // One stain per spot is enough, a magazine emptied in one place would leave dozens.
        foreach (var uid in _lookup.GetEntitiesInRange(coords, 0.5f, LookupFlags.Uncontained))
        {
            if (Prototype(uid)?.ID != FloorResidue.Id)
                continue;

            _traces.AddGunshotResidue(uid, round);
            return;
        }

        _traces.AddGunshotResidue(Spawn(FloorResidue, coords), round);
    }

    private void OnWashed(Entity<ForensicTracesComponent> ent, ref ReactionEntityEvent args)
    {
        if (args.Method == ReactionMethod.Touch && Washing.Contains(args.Reagent.ID))
            _traces.ClearGunshotResidue(ent.AsNullable());
    }

    private void OnBulletHit(Entity<BallisticTraceComponent> ent, ref ProjectileHitEvent args)
    {
        if (args.Handled || TerminatingOrDeleted(args.Target))
            return;

        if (HasComp<BodyComponent>(args.Target))
        {
            TryLodge(ent, args.Target, args.Damage);
            return;
        }

        if (!HasComp<MobStateComponent>(args.Target) && _random.Prob(WallFragmentChance))
            SpawnFragment(ent);
    }

    private void OnBulletSpent(Entity<BallisticTraceComponent> ent, ref TimedDespawnEvent args)
    {
        if (!ent.Comp.Casing && HasComp<ProjectileComponent>(ent) && _random.Prob(RangeEndFragmentChance))
            SpawnFragment(ent);
    }

    private EntityUid SpawnFragment(Entity<BallisticTraceComponent> bullet)
    {
        // Spawned where the bullet is, so in front of the wall rather than inside it.
        var fragment = Spawn(Fragment, _transform.GetMoverCoordinates(bullet));
        var trace = EnsureComp<BallisticTraceComponent>(fragment);
        trace.Signature = bullet.Comp.Signature;
        trace.Round = bullet.Comp.Round;
        return fragment;
    }

    private void TryLodge(Entity<BallisticTraceComponent> bullet, EntityUid target, DamageSpecifier damage)
    {
        // Rubber bullets bounce off, armor piercing ones go right through.
        if (!damage.DamageDict.TryGetValue(Piercing, out var piercing)
            || piercing < MinBulletDamage
            || TryComp<ProjectileComponent>(bullet, out var projectile) && projectile.IgnoreResistances)
            return;

        var chance = LodgeChance;
        var position = _transform.GetMapCoordinates(target);
        if (position.MapId == bullet.Comp.FiredFrom.MapId)
            chance -= LodgeChancePerTile * (position.Position - bullet.Comp.FiredFrom.Position).Length();

        var armor = new CoefficientQueryEvent(~SlotFlags.POCKET);
        RaiseLocalEvent(target, armor);
        if (armor.DamageModifiers.Coefficients.TryGetValue(Piercing, out var coefficient))
            chance -= (1f - coefficient) / 2f;

        if (chance <= 0f || !_random.Prob(chance))
            return;

        Lodge(SpawnFragment(bullet), target);
    }

    private void Lodge(EntityUid fragment, EntityUid target)
    {
        var lodged = EnsureComp<LodgedBulletsComponent>(target);
        lodged.Bullets = _container.EnsureContainer<Container>(target, LodgedBulletsComponent.ContainerId);
        _container.Insert(fragment, lodged.Bullets);
        _popup.PopupEntity(Loc.GetString("ballistics-bullet-lodged"), target, target, PopupType.MediumCaution);
    }

    /// <summary>
    /// The bullets stuck in a body, as lines for a report.
    /// </summary>
    public List<string> DescribeLodgedBullets(EntityUid body)
    {
        var lines = new List<string>();
        if (!TryComp<LodgedBulletsComponent>(body, out var lodged))
            return lines;

        foreach (var bullet in lodged.Bullets.ContainedEntities)
        {
            if (TryComp<BallisticTraceComponent>(bullet, out var trace))
                lines.Add(Loc.GetString("ballistics-report-bullet", ("round", trace.Round), ("signature", trace.Signature)));
        }

        return lines;
    }

    private void OnGetVerbs(Entity<LodgedBulletsComponent> ent, ref GetVerbsEvent<InteractionVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands == null || ent.Comp.Bullets.Count == 0)
            return;

        // By hand or with a hemostat, anything else in the hand gets in the way.
        var tool = args.Using;
        if (tool != null && !HasComp<HemostatComponent>(tool))
            return;

        var user = args.User;
        args.Verbs.Add(new InteractionVerb
        {
            Text = Loc.GetString("ballistics-remove-bullet-verb"),
            Act = () => StartRemoving(ent, user, tool),
        });
    }

    private void StartRemoving(Entity<LodgedBulletsComponent> ent, EntityUid user, EntityUid? tool)
    {
        var delay = tool == null ? RemoveByHandDelay : RemoveByHemostatDelay;
        var started = _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, user, delay, new RemoveLodgedBulletDoAfterEvent(), ent, target: ent, used: tool)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
        });

        if (started)
            _popup.PopupEntity(Loc.GetString("ballistics-remove-bullet-start", ("user", user), ("target", ent.Owner)), ent, PopupType.MediumCaution);
    }

    private void OnBulletRemoved(Entity<LodgedBulletsComponent> ent, ref RemoveLodgedBulletDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || ent.Comp.Bullets.Count == 0)
            return;

        args.Handled = true;
        var bullet = ent.Comp.Bullets.ContainedEntities[0];
        if (!_container.Remove(bullet, ent.Comp.Bullets))
            return;

        var damage = new DamageSpecifier(ProtoMan.Index(Piercing), args.Used == null ? RemoveByHandDamage : RemoveByHemostatDamage);
        _damageable.TryChangeDamage(ent.Owner, damage, ignoreResistances: true, origin: args.User);
        _hands.PickupOrDrop(args.User, bullet);
        _popup.PopupEntity(Loc.GetString("ballistics-remove-bullet-done", ("target", ent.Owner)), ent, args.User);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(args.User):user} pulled a bullet out of {ToPrettyString(ent.Owner):target}");
    }

    private void OnGibbed(Entity<LodgedBulletsComponent> ent, ref BeingGibbedEvent args)
    {
        _container.EmptyContainer(ent.Comp.Bullets, true);
    }

    private void OnScan(ref ForensicScanEvent args)
    {
        var lines = new List<string>();

        if (TryComp<BallisticGunComponent>(args.Target, out var gun))
            lines.Add(Loc.GetString("ballistics-report-gun", ("signature", gun.Signature)));

        if (TryComp<BallisticTraceComponent>(args.Target, out var trace))
        {
            lines.Add(Loc.GetString(trace.Casing ? "ballistics-report-casing" : "ballistics-report-bullet",
                ("round", trace.Round),
                ("signature", trace.Signature)));
        }

        ForensicReport.AddSection(args.Sections, "ballistics-report", lines);
    }
}
