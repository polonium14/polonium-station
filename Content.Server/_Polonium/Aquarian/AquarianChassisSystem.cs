using Content.Server.Hands.Systems;
using Content.Server.Popups;
using Content.Server.Stack;
using Content.Server.Suicide;
using Content.Shared._Polonium.Aquarian;
using Content.Shared._Shitmed.Body;
using Content.Shared._Shitmed.Medical.Surgery.Wounds.Components;
using Content.Shared._Shitmed.Targeting;
using Content.Shared.Administration.Logs;
using Content.Shared.Body;
using Content.Shared.Body.Systems;
using Content.Shared.Changeling.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.CombatMode;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Emp;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Inventory;
using Content.Shared.Item;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.Rejuvenate;
using Content.Shared.Roles;
using Content.Shared.Stacks;
using Content.Shared.Storage.EntitySystems;
using Content.Shared.Stunnable;
using Content.Shared.Tools.Components;
using Content.Shared.Tools.Systems;
using Content.Shared.Verbs;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Aquarian;

/// <summary>
/// The metal half of an aquarian: welding and rewiring, EMP, pouring water into the dome and losing the dome at death.
/// </summary>
public sealed partial class AquarianChassisSystem : EntitySystem
{
    [Dependency] private AquariumDomeSystem _dome = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private HandsSystem _hands = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private OpenableSystem _openable = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private SharedAquarianSystem _aquarian = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedCombatModeSystem _combat = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private SharedStorageSystem _storage = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private SharedToolSystem _tool = default!;
    [Dependency] private StackSystem _stack = default!;

    private const string HeadSlot = "head";
    private const string BackSlot = "back";

    private static readonly ProtoId<DamageTypePrototype> Asphyxiation = "Asphyxiation";
    private static readonly ProtoId<DamageGroupPrototype> Brute = "Brute";
    private static readonly ProtoId<DamageGroupPrototype> Burn = "Burn";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AquarianChassisComponent, MapInitEvent>(OnMapInit, after: [typeof(InitialBodySystem)]);
        SubscribeLocalEvent<AquarianChassisComponent, MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<AquarianChassisComponent, EmpPulseEvent>(OnEmpPulse);
        SubscribeLocalEvent<AquarianChassisComponent, SuicideEvent>(OnSuicide, before: [typeof(SuicideSystem)]);
        SubscribeLocalEvent<AquarianChassisComponent, RejuvenateEvent>(OnRejuvenate, after: [typeof(BodyRejuvenateSystem)]);
        SubscribeLocalEvent<AquarianChassisComponent, StartingGearEquippedEvent>(OnStartingGear);
        SubscribeLocalEvent<AquarianChassisComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<AquarianChassisComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<AquarianChassisComponent, GetVerbsEvent<AlternativeVerb>>(OnVerbs);
        SubscribeLocalEvent<AquarianChassisComponent, AquarianMountDoAfterEvent>(OnMounted);
        SubscribeLocalEvent<AquarianChassisComponent, AquarianPourDoAfterEvent>(OnPoured);
        SubscribeLocalEvent<AquarianChassisComponent, AquarianDrainDoAfterEvent>(OnDrained);
        SubscribeLocalEvent<AquarianChassisComponent, AquarianRepairDoAfterEvent>(OnRepaired);

        SubscribeLocalEvent<DrainableSolutionComponent, GetVerbsEvent<AlternativeVerb>>(OnSourceVerbs);
        SubscribeLocalEvent<DrainableSolutionComponent, InteractHandEvent>(OnSourceInteractHand);

        SubscribeLocalEvent<AquarianChassisKitComponent, UseInHandEvent>(OnKitUsed);
        SubscribeLocalEvent<AquarianChassisKitComponent, AquarianUnfoldDoAfterEvent>(OnKitUnfolded);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<AquarianChassisComponent>();
        while (query.MoveNext(out var uid, out var chassis))
        {
            if (chassis.EjectAt is not { } ejectAt || _timing.CurTime < ejectAt)
                continue;

            chassis.EjectAt = null;
            if (!_mobState.IsDead(uid) || _aquarian.GetDome(uid) is not { } dome)
                continue;

            _popup.PopupEntity(Loc.GetString("aquarian-dome-ejected", ("chassis", uid)), uid, PopupType.MediumCaution);
            _dome.Unmount(dome, uid);
        }
    }

    private void OnMapInit(Entity<AquarianChassisComponent> ent, ref MapInitEvent args)
    {
        if (ent.Comp.Unclaimed)
            _mobState.ChangeMobState(ent, MobState.Dead);
    }

    private void OnMobStateChanged(Entity<AquarianChassisComponent> ent, ref MobStateChangedEvent args)
    {
        ent.Comp.EjectAt = null;
        if (_aquarian.GetDome(ent) is not { } dome)
            return;

        _dome.OnChassisStateChanged(dome, ent, args.NewMobState == MobState.Dead);

        // A changeling only pretends to be dead, and it needs its head for that.
        if (args.NewMobState == MobState.Dead && !dome.Comp.FishDead && !HasComp<ChangelingIdentityComponent>(ent))
            ent.Comp.EjectAt = _timing.CurTime + ent.Comp.EjectDelay;
    }

    private void OnEmpPulse(Entity<AquarianChassisComponent> ent, ref EmpPulseEvent args)
    {
        if (_mobState.IsDead(ent))
            return;

        args.Affected = true;
        _stun.TryUpdateParalyzeDuration(ent, ent.Comp.EmpParalyzeTime);
        _popup.PopupEntity(Loc.GetString("aquarian-emp"), ent, ent, PopupType.LargeCaution);
    }

    // Everyone else bleeds out by default, but there is no blood here.
    private void OnSuicide(Entity<AquarianChassisComponent> ent, ref SuicideEvent args)
    {
        args.DamageType ??= Asphyxiation;
    }

    private void OnRejuvenate(Entity<AquarianChassisComponent> ent, ref RejuvenateEvent args)
    {
        if (_aquarian.GetDome(ent) is { } dome)
            _dome.Restore(dome);
    }

    // Starting gear is put on by force, helmets included.
    private void OnStartingGear(Entity<AquarianChassisComponent> ent, ref StartingGearEquippedEvent args)
    {
        if (!_inventory.TryGetSlotEntity(ent, HeadSlot, out var hat)
            || _inventory.CanEquip(ent, hat.Value, HeadSlot, out _, assumeEmpty: true)
            || !_inventory.TryUnequip(ent, HeadSlot, silent: true, force: true))
            return;

        if (!_inventory.TryGetSlotEntity(ent, BackSlot, out var bag) || !_storage.Insert(bag.Value, hat.Value, out _, playSound: false))
            _hands.TryPickupAnyHand(ent, hat.Value);
    }

    private void OnExamined(Entity<AquarianChassisComponent> ent, ref ExaminedEvent args)
    {
        if (_aquarian.GetDome(ent) is not { } dome)
            args.PushMarkup(Loc.GetString("aquarian-examine-no-dome"));
        else if (dome.Comp.FishDead)
            args.PushMarkup(Loc.GetString("aquarian-examine-fish-dead"));
        else
            args.PushMarkup(Loc.GetString(_dome.GetWaterExamine(dome)));

        if (ent.Comp.Leaking && args.IsInDetailsRange)
            args.PushMarkup(Loc.GetString("aquarian-examine-leaking"));
    }

    private void OnInteractUsing(Entity<AquarianChassisComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || _combat.IsInCombatMode(args.User))
            return;

        if (TryComp<AquariumDomeComponent>(args.Used, out var loose))
        {
            args.Handled = true;
            StartMount(ent, (args.Used, loose), args.User);
        }
        else if (TryStartRepair(ent, args.User, args.Used))
        {
            args.Handled = true;
        }
        // Soap and the like can be drained too, but only a real vessel can also be filled.
        else if (HasComp<DrainableSolutionComponent>(args.Used) && HasComp<RefillableSolutionComponent>(args.Used) && !HasComp<ToolComponent>(args.Used))
        {
            args.Handled = StartPour(ent, args.User, ent, args.Used, args.User == ent.Owner ? ent.Comp.SelfPourDelay : ent.Comp.PourDelay);
        }
    }

    #region Dome

    private void StartMount(Entity<AquarianChassisComponent> ent, Entity<AquariumDomeComponent> dome, EntityUid user)
    {
        LocId? problem = !dome.Comp.HasDome ? "aquarian-mount-no-dome"
            : _aquarian.GetDome(ent) != null ? "aquarian-mount-occupied"
            : _dome.GetHead(ent) == null ? "aquarian-mount-no-head"
            : _dome.IsHeadSmashed(ent) ? "aquarian-mount-smashed"
            : null;
        if (problem is { } reason)
        {
            _popup.PopupEntity(Loc.GetString(reason), ent, user);
            return;
        }

        StartDoAfter(user, dome.Comp.MountDelay, new AquarianMountDoAfterEvent(), ent, ent, dome);
    }

    private void OnMounted(Entity<AquarianChassisComponent> ent, ref AquarianMountDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Used is not { } used || !TryComp<AquariumDomeComponent>(used, out var dome))
            return;

        args.Handled = true;
        if (!_dome.TryMount((used, dome), ent))
            return;

        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(args.User):user} mounted {ToPrettyString(used):tool} on {ToPrettyString(ent.Owner):target}");
        _popup.PopupEntity(Loc.GetString(_mobState.IsDead(ent) ? "aquarian-mounted-dead" : "aquarian-mounted", ("chassis", ent.Owner)), ent);
    }

    private void OnVerbs(Entity<AquarianChassisComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands == null || _aquarian.GetDome(ent) is not { } dome
            || !_solution.TryGetSolution(dome.Owner, AquariumDomeSystem.DomeSolution, out _, out var solution)
            || solution.Volume <= FixedPoint2.Zero)
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("aquarian-verb-drain"),
            Priority = -1,
            Act = () => StartDoAfter(user, ent.Comp.SinkDelay, new AquarianDrainDoAfterEvent(), ent, ent),
        });
    }

    private void OnDrained(Entity<AquarianChassisComponent> ent, ref AquarianDrainDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || _aquarian.GetDome(ent) is not { } dome)
            return;

        args.Handled = true;
        _dome.Drain(dome, ent);
        _adminLog.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(args.User):user} emptied the dome of {ToPrettyString(ent.Owner):target}");
    }

    private void OnSourceVerbs(Entity<DrainableSolutionComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands == null
            || !TryComp<AquarianChassisComponent>(args.User, out var chassis) || HasComp<ItemComponent>(ent))
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("aquarian-verb-fill"),
            Act = () => StartPour((user, chassis), user, ent, null, chassis.SinkDelay),
        });
    }

    private void OnSourceInteractHand(Entity<DrainableSolutionComponent> ent, ref InteractHandEvent args)
    {
        // Anything with a window of its own, such as a grinder, is opened as usual, and so is a source of something else.
        if (args.Handled
            || !TryComp<AquarianChassisComponent>(args.User, out var chassis)
            || HasComp<ItemComponent>(ent)
            || HasComp<UserInterfaceComponent>(ent)
            || _aquarian.GetDome(args.User) is not { } dome
            || !_dome.CanTakeWater(dome)
            || !_solution.TryGetDrainableSolution(ent.Owner, out _, out var liquid)
            || !_dome.IsMostlyWater(dome, liquid))
            return;

        args.Handled = StartPour((args.User, chassis), args.User, ent, null, chassis.SinkDelay);
    }

    /// <summary>
    /// Starts pouring from a container in the hand, or from a sink or another <paramref name="target"/> when there is none.
    /// </summary>
    private bool StartPour(Entity<AquarianChassisComponent> body, EntityUid user, EntityUid target, EntityUid? used, TimeSpan delay)
    {
        var source = used ?? target;
        if (_aquarian.GetDome(body) is not { } dome
            || !_solution.TryGetDrainableSolution(source, out _, out var liquid)
            || !_solution.TryGetSolution(dome.Owner, AquariumDomeSystem.DomeSolution, out _, out var water)
            || _openable.IsClosed(source, user))
            return false;

        if (liquid.Volume <= FixedPoint2.Zero || water.AvailableVolume <= FixedPoint2.Zero)
        {
            _popup.PopupEntity(Loc.GetString(liquid.Volume <= FixedPoint2.Zero ? "aquarian-pour-empty" : "aquarian-pour-full", ("source", source)), body, user);
            return true;
        }

        if (user != body.Owner)
            _popup.PopupEntity(Loc.GetString("aquarian-pour-start", ("user", user), ("source", source)), body, body, PopupType.Medium);

        return StartDoAfter(user, delay, new AquarianPourDoAfterEvent(), body, target, used);
    }

    private void OnPoured(Entity<AquarianChassisComponent> ent, ref AquarianPourDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || (args.Used ?? args.Target) is not { } source
            || _aquarian.GetDome(ent) is not { } dome
            || !_solution.TryGetDrainableSolution(source, out var liquid, out _)
            || !_solution.TryGetSolution(dome.Owner, AquariumDomeSystem.DomeSolution, out var water, out _))
            return;

        args.Handled = true;
        var poured = _solution.SplitSolution(liquid.Value, water.Value.Comp.Solution.AvailableVolume);
        if (poured.Volume <= FixedPoint2.Zero)
            return;

        _adminLog.Add(LogType.ForceFeed,
            LogImpact.Medium,
            $"{ToPrettyString(args.User):user} poured {SharedSolutionContainerSystem.ToPrettyString(poured)} into the dome of {ToPrettyString(ent.Owner):target}");
        _solution.TryAddSolution(water.Value, poured);
        _audio.PlayPvs(ent.Comp.PourSound, ent);
        _popup.PopupEntity(Loc.GetString("aquarian-poured"), ent, args.User);
    }

    #endregion

    #region Repairs

    private bool TryStartRepair(Entity<AquarianChassisComponent> ent, EntityUid user, EntityUid used)
    {
        var delay = ent.Comp.RepairDelay * (user == ent.Owner ? ent.Comp.SelfRepairPenalty : 1f);
        if (_tool.HasQuality(used, ent.Comp.RepairQuality))
        {
            return GetDamagedLimb(ent, user, Brute) != null
                   && _tool.UseTool(used, user, ent, (float) delay.TotalSeconds, ent.Comp.RepairQuality, new AquarianRepairDoAfterEvent(), ent.Comp.WeldFuel);
        }

        return IsWire(ent, used)
               && GetDamagedLimb(ent, user, Burn) != null
               && StartDoAfter(user, delay, new AquarianRepairDoAfterEvent(), ent, ent, used);
    }

    private void OnRepaired(Entity<AquarianChassisComponent> ent, ref AquarianRepairDoAfterEvent args)
    {
        // Handled is not checked: when a tool repeats, its inner event still has it set from the last time.
        if (args.Cancelled || args.Used is not { } used)
            return;

        var wire = IsWire(ent, used);
        var group = wire ? Burn : Brute;
        if (GetDamagedLimb(ent, args.User, group) is not { } limb || wire && !_stack.TryUse(used, 1))
            return;

        args.Handled = true;
        // The bridge between limbs and the body passes this on to the body.
        var healed = _damageable.HealEvenly(limb, wire ? -ent.Comp.CableRepair : -ent.Comp.WeldRepair, group);
        if (_aquarian.GetDome(ent) is { } dome && !HasComp<ChangelingIdentityComponent>(ent)) // It may only pretend to be dead
            _dome.TryRevive(dome, ent);

        _adminLog.Add(LogType.Healed, $"{ToPrettyString(args.User):user} repaired {ToPrettyString(ent.Owner):target} by {healed.GetTotal()}");

        if (GetDamagedLimb(ent, args.User, group) != null && !TerminatingOrDeleted(used))
        {
            args.Repeat = true;
            args.Args.Event.Repeat = true; // A tool wraps the event it is given, and only the outer one is repeated
        }
        else
        {
            _popup.PopupEntity(Loc.GetString("aquarian-repaired", ("chassis", ent.Owner)), ent, args.User);
        }
    }

    private bool IsWire(Entity<AquarianChassisComponent> ent, EntityUid used)
    {
        return TryComp<StackComponent>(used, out var stack) && ent.Comp.RepairStacks.Contains(stack.StackTypeId);
    }

    /// <summary>
    /// The limb the user aims at if it is damaged, otherwise the most damaged one.
    /// </summary>
    private EntityUid? GetDamagedLimb(EntityUid body, EntityUid user, ProtoId<DamageGroupPrototype> group)
    {
        ProtoId<OrganCategoryPrototype>? aimed = null;
        if (TryComp<TargetingComponent>(user, out var targeting) && LimbTargetMap.TryGetCategory(targeting.Target, out var category))
            aimed = category;

        EntityUid? worst = null;
        var most = FixedPoint2.Zero;
        foreach (var limb in Comp<BodyComponent>(body).Organs?.ContainedEntities ?? [])
        {
            if (!HasComp<WoundableComponent>(limb))
                continue;

            var damage = _damageable.GetDamagePerGroup(limb).GetValueOrDefault(group);
            if (damage <= FixedPoint2.Zero)
                continue;

            if (aimed != null && CompOrNull<OrganComponent>(limb)?.Category == aimed)
                return limb;

            if (damage <= most)
                continue;

            most = damage;
            worst = limb;
        }

        return worst;
    }

    #endregion

    #region Kit

    private void OnKitUsed(Entity<AquarianChassisKitComponent> ent, ref UseInHandEvent args)
    {
        if (!args.Handled)
            args.Handled = StartDoAfter(args.User, ent.Comp.Delay, new AquarianUnfoldDoAfterEvent(), ent, ent, ent);
    }

    private void OnKitUnfolded(Entity<AquarianChassisKitComponent> ent, ref AquarianUnfoldDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;
        Spawn(ent.Comp.Chassis, Transform(args.User).Coordinates);
        QueueDel(ent);
    }

    #endregion

    private bool StartDoAfter(EntityUid user, TimeSpan delay, DoAfterEvent ev, EntityUid eventTarget, EntityUid target, EntityUid? used = null)
    {
        return _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, user, delay, ev, eventTarget, target, used)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
        });
    }
}
