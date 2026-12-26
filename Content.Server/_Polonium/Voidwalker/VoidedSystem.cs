using Content.Shared._Polonium.Voidwalker;
using Content.Shared._Polonium.Voidwalker.Components;
using Content.Shared._Shitmed.Medical.Surgery;
using Content.Shared.CombatMode.Pacification;
using Content.Shared.Construction;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction.Events;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stunnable;
using Content.Shared.Weapons.Melee.Events;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Voidwalker;

/// <summary>
/// What the void does to people: the curse of those who were kidnapped, the gifts of those who looked
/// into a cosmic skull, and the skull and the void eater themselves.
/// </summary>
public sealed partial class VoidedSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedPointLightSystem _light = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private StatusEffectsSystem _status = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private VoidGlassSystem _glass = default!;
    [Dependency] private VoidRealmSystem _realm = default!;
    [Dependency] private VoidwalkerSystem _voidwalker = default!;

    private static readonly EntProtoId PressureImmunity = "StatusEffectPressureImmunity";
    private static readonly ProtoId<DamageTypePrototype> ColdDamage = "Cold";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<VoidedComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<VoidedComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<VoidedComponent, DamageModifyEvent>(OnDamageModify);
        SubscribeLocalEvent<VoidedComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<VoidedComponent, StartCollideEvent>(OnStartCollide);
        SubscribeLocalEvent<VoidedComponent, SqueezeThroughGlassDoAfterEvent>(OnSqueezed);
        SubscribeLocalEvent<VoidRemovalStepComponent, SurgeryStepEvent>(OnRemovalStep);
        SubscribeLocalEvent<CosmicSkullComponent, UseInHandEvent>(OnSkullUsed);
        SubscribeLocalEvent<CosmicSkullComponent, CosmicSkullDoAfterEvent>(OnSkullDone);
        SubscribeLocalEvent<VoidEaterComponent, MeleeHitEvent>(OnVoidEaterHit);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<VoidedComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var comp, out var xform))
        {
            if (comp.Stable || _timing.CurTime < comp.NextSpaceCheck)
                continue;

            comp.NextSpaceCheck = _timing.CurTime + comp.SpaceCheckInterval;
            if (_container.IsEntityInContainer(uid) || HasComp<VoidCaptiveComponent>(uid))
                continue;

            if (_voidwalker.IsInSpace(xform.Coordinates))
                RejectFromSpace((uid, comp));
            else
                comp.SafeSpot = _transform.ToCoordinates(xform.GridUid!.Value, _transform.GetMapCoordinates(uid, xform)); // Not relative to a chair

            TryCoughNebula((uid, comp));
        }
    }

    private void OnMapInit(Entity<VoidedComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.SkinColor = _random.Prob(0.5f) ? Color.White : _random.Pick(ent.Comp.SkinColors);
        ent.Comp.NextNebula = _timing.CurTime + ent.Comp.NebulaInterval;
        Dirty(ent);

        ent.Comp.WasPacified = HasComp<PacifiedComponent>(ent);
        EnsureComp<PacifiedComponent>(ent);
    }

    private void OnShutdown(Entity<VoidedComponent> ent, ref ComponentShutdown args)
    {
        if (TerminatingOrDeleted(ent))
            return;

        if (ent.Comp.Stable)
            _status.TryRemoveStatusEffect(ent, PressureImmunity);
        else if (!ent.Comp.WasPacified)
            RemComp<PacifiedComponent>(ent);
    }

    private void OnDamageModify(Entity<VoidedComponent> ent, ref DamageModifyEvent args)
    {
        if (!ent.Comp.Stable)
        {
            args.Damage = DamageSpecifier.ApplyModifierSet(args.Damage, ent.Comp.DamageModifiers);
            return;
        }

        if (args.Damage.DamageDict.TryGetValue(ColdDamage, out var cold) && cold > 0)
        {
            args.Damage = new DamageSpecifier(args.Damage);
            args.Damage.DamageDict.Remove(ColdDamage);
        }
    }

    private void OnExamined(Entity<VoidedComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString(ent.Comp.Stable ? "voided-examine-stable" : "voided-examine", ("target", Identity.Entity(ent, EntityManager))));
    }

    private void OnRemovalStep(Entity<VoidRemovalStepComponent> ent, ref SurgeryStepEvent args)
    {
        if (!RemComp<VoidedComponent>(args.Body))
            return;

        _popup.PopupEntity(Loc.GetString("voided-cured", ("target", Identity.Entity(args.Body, EntityManager))), args.Body, PopupType.Medium);
    }

    #region Curse

    /// <summary>
    /// The person is put back on the last floor they stood on. That floor can be gone or be in space by now.
    /// </summary>
    private void RejectFromSpace(Entity<VoidedComponent> ent)
    {
        var destination = ent.Comp.SafeSpot is { } spot && spot.IsValid(EntityManager) && !_voidwalker.IsInSpace(spot)
            ? spot
            : _realm.FindReturnPoint(null, default);

        if (destination is not { } safe || _voidwalker.IsInSpace(safe))
            return;

        _transform.SetCoordinates(ent, safe);
        _physics.SetLinearVelocity(ent, System.Numerics.Vector2.Zero);
        _popup.PopupEntity(Loc.GetString("voided-space-rejects"), ent, ent, PopupType.MediumCaution);
    }

    private void TryCoughNebula(Entity<VoidedComponent> ent)
    {
        if (_timing.CurTime < ent.Comp.NextNebula)
            return;

        ent.Comp.NextNebula = _timing.CurTime + ent.Comp.NebulaInterval;
        if (_random.Prob(ent.Comp.NebulaChance) && _mobState.IsAlive(ent))
            CoughNebula(ent);
    }

    private void CoughNebula(Entity<VoidedComponent> ent)
    {
        _stun.TryUpdateParalyzeDuration(ent, ent.Comp.NebulaParalyzeTime);
        _stun.TryKnockdown(ent.Owner, ent.Comp.NebulaKnockdownTime);
        SpawnNextToOrDrop(ent.Comp.Nebula, ent);
        _audio.PlayPvs(ent.Comp.NebulaSound, ent);
        _popup.PopupEntity(Loc.GetString("voided-nebula", ("target", Identity.Entity(ent, EntityManager))), ent, PopupType.MediumCaution);
    }

    #endregion

    #region Gifts

    private void MakeStable(Entity<VoidedComponent> ent)
    {
        if (!ent.Comp.WasPacified)
            RemComp<PacifiedComponent>(ent);

        ent.Comp.Stable = true;
        Dirty(ent);
        _status.TrySetStatusEffectDuration(ent, PressureImmunity);
    }

    private void OnStartCollide(Entity<VoidedComponent> ent, ref StartCollideEvent args)
    {
        if (!ent.Comp.Stable || !args.OtherFixture.Hard || !args.OurFixture.Hard || !_glass.IsGlass(args.OtherEntity) || HasComp<SoftGlassComponent>(args.OtherEntity))
            return;

        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, ent, ent.Comp.SqueezeTime, new SqueezeThroughGlassDoAfterEvent(), ent, args.OtherEntity)
        {
            BreakOnMove = true,
        });
    }

    private void OnSqueezed(Entity<VoidedComponent> ent, ref SqueezeThroughGlassDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Target is not { } glass || TerminatingOrDeleted(glass))
            return;

        args.Handled = true;
        if (_glass.IsOverLiveGrille(glass))
        {
            _popup.PopupEntity(Loc.GetString("voidwalker-grille-live"), ent, ent, PopupType.SmallCaution);
            return;
        }

        var xform = Transform(glass);
        if (TryComp<MapGridComponent>(xform.GridUid, out var grid))
        {
            var tile = _map.TileIndicesFor(xform.GridUid.Value, grid, xform.Coordinates);
            _glass.SoftenTile((xform.GridUid.Value, grid), tile, ent.Comp.SoftGlassTime);
        }

        _glass.Soften(glass, ent.Comp.SoftGlassTime);
    }

    private void OnSkullUsed(Entity<CosmicSkullComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        if (ent.Comp.Drained)
        {
            _popup.PopupEntity(Loc.GetString("cosmic-skull-drained"), args.User, args.User);
            return;
        }

        if (!HasComp<HumanoidProfileComponent>(args.User))
        {
            _popup.PopupEntity(Loc.GetString("cosmic-skull-wrong-user"), args.User, args.User);
            return;
        }

        _popup.PopupEntity(Loc.GetString("cosmic-skull-stare"), args.User, args.User, PopupType.Medium);
        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, args.User, ent.Comp.StareTime, new CosmicSkullDoAfterEvent(), ent, used: ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
        });
    }

    private void OnSkullDone(Entity<CosmicSkullComponent> ent, ref CosmicSkullDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || ent.Comp.Drained)
            return;

        args.Handled = true;
        var user = args.User;
        if (TryComp<VoidedComponent>(user, out var known) && known.Stable)
        {
            var eater = SpawnNextToOrDrop(ent.Comp.VoidEater, user);
            if (!_hands.TryPickupAnyHand(user, eater, checkActionBlocker: false))
            {
                Del(eater);
                _popup.PopupEntity(Loc.GetString("cosmic-skull-no-hand"), user, user);
                return;
            }

            _popup.PopupEntity(Loc.GetString("cosmic-skull-arm"), user, user, PopupType.Medium);
        }
        else
        {
            MakeStable((user, EnsureComp<VoidedComponent>(user)));
            _popup.PopupEntity(Loc.GetString("cosmic-skull-accepted"), user, user, PopupType.Medium);
        }

        ent.Comp.Drained = true;
        Dirty(ent);
        _appearance.SetData(ent, CosmicSkullVisuals.Drained, true);
        _light.SetEnabled(ent, false);
        _audio.PlayPvs(ent.Comp.UseSound, ent);
    }

    private void OnVoidEaterHit(Entity<VoidEaterComponent> ent, ref MeleeHitEvent args)
    {
        if (!args.IsHit)
            return;

        foreach (var hit in args.HitEntities)
        {
            if (!_glass.IsGlass(hit))
                continue;

            args.Handled = true;
            if (!_glass.TryShatter(hit, ent.Comp.ShatterTime))
            {
                _popup.PopupEntity(Loc.GetString("voidwalker-grille-live"), args.User, args.User, PopupType.SmallCaution);
                continue;
            }

            _audio.PlayPvs(ent.Comp.ShatterSound, hit);
        }
    }

    #endregion
}
