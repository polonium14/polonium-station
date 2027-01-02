using Content.Shared._Polonium.Aquarian;
using Content.Shared.Body;
using Content.Shared.Chemistry.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Item;
using Content.Shared.Mobs;
using Content.Shared.Popups;
using Content.Shared.Rejuvenate;
using Content.Shared.Throwing;
using Content.Shared.Verbs;
using Robust.Shared.Containers;

namespace Content.Server._Polonium.Aquarian;

// Where the fish lives: mounted on a chassis, in a dome on its own, bare on the floor or in a vessel with water.
public sealed partial class AquariumDomeSystem
{
    private void InitializeHousing()
    {
        SubscribeLocalEvent<AquariumDomeComponent, OrganGotInsertedEvent>(OnMounted);
        SubscribeLocalEvent<AquariumDomeComponent, OrganGotRemovedEvent>(OnUnmounted);
        SubscribeLocalEvent<AquariumDomeComponent, DamageChangedEvent>(OnDamageChanged);
        SubscribeLocalEvent<AquariumDomeComponent, LandEvent>(OnLand);
        SubscribeLocalEvent<AquariumDomeComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<AquariumDomeComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<AquariumDomeComponent, AquarianSliceDoAfterEvent>(OnSliced);
        SubscribeLocalEvent<AquariumDomeComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<AquariumDomeComponent, RejuvenateEvent>(OnRejuvenate);

        SubscribeLocalEvent<AquariumVesselComponent, ExaminedEvent>(OnVesselExamined);
        SubscribeLocalEvent<AquariumVesselComponent, GetVerbsEvent<AlternativeVerb>>(OnVesselVerbs);
        SubscribeLocalEvent<AquariumVesselComponent, EntRemovedFromContainerMessage>(OnVesselRemoved);
        SubscribeLocalEvent<AquariumVesselComponent, EntityTerminatingEvent>(OnVesselTerminating);
    }

    #region Chassis

    /// <summary>
    /// Puts the dome on the collar of a chassis. A chassis that is not wrecked comes back to life with a living fish.
    /// </summary>
    public bool TryMount(Entity<AquariumDomeComponent> ent, EntityUid body)
    {
        if (!ent.Comp.HasDome
            || !TryComp<AquarianChassisComponent>(body, out var chassis)
            || _aquarian.GetDome(body) != null
            || IsHeadSmashed((body, chassis))
            || GetHead(body) is not { } head
            || Comp<BodyComponent>(body).Organs is not { } organs
            || !_container.Insert(ent.Owner, organs))
            return false;

        _relation.Orphan(ent.Owner);
        _relation.Relate(head, ent.Owner);
        return true;
    }

    /// <summary>
    /// Takes the dome off a body and leaves it next to it.
    /// </summary>
    public void Unmount(EntityUid dome, EntityUid body)
    {
        if (Comp<BodyComponent>(body).Organs is not { } organs)
            return;

        _relation.Orphan(dome);
        _container.Remove(dome, organs, force: true);
        _transform.DropNextTo(dome, body);
    }

    /// <summary>
    /// The collar the dome sits on.
    /// </summary>
    public EntityUid? GetHead(EntityUid body)
    {
        foreach (var organ in Comp<BodyComponent>(body).Organs?.ContainedEntities ?? [])
        {
            if (CompOrNull<OrganComponent>(organ)?.Category == Head)
                return organ;
        }

        return null;
    }

    private void OnMounted(Entity<AquariumDomeComponent> ent, ref OrganGotInsertedEvent args)
    {
        var body = args.Target;
        if (!TryComp<AquarianChassisComponent>(body, out var chassis))
        {
            // A severed head cannot hold the dome. Character dummies can, and they have a profile.
            if (!HasComp<HumanoidProfileComponent>(body))
                _comeLoose.Add(ent);

            return;
        }

        _damageable.ClearAllDamage(ent.Owner);
        ent.Comp.WaterState = AquariumWaterState.Good;

        if (!ent.Comp.FishDamage.Empty)
        {
            _damageable.TryChangeDamage(body, ent.Comp.FishDamage, ignoreResistances: true, interruptsDoAfters: false);
            ent.Comp.FishDamage = new DamageSpecifier();
        }

        if (chassis.Unclaimed && ent.Comp.StoredName is { } name)
        {
            chassis.Unclaimed = false;
            _metaData.SetEntityName(body, name);
        }

        TryRevive(ent, body);
    }

    /// <summary>
    /// Brings a chassis with a living fish back to life, unless it is too damaged for that.
    /// </summary>
    public void TryRevive(Entity<AquariumDomeComponent> ent, EntityUid body)
    {
        if (ent.Comp.FishDead
            || !_mobState.IsDead(body)
            || !_thresholds.TryGetDeadThreshold(body, out var dead)
            || _damageable.GetTotalDamage(body) >= dead)
            return;

        _mobState.ChangeMobState(body, MobState.Alive);
        _thresholds.VerifyThresholds(body);
    }

    private void OnUnmounted(Entity<AquariumDomeComponent> ent, ref OrganGotRemovedEvent args)
    {
        var body = args.Target;
        if (TerminatingOrDeleted(ent) || TerminatingOrDeleted(body) || !TryComp<AquarianChassisComponent>(body, out var chassis))
            return;

        // The fish takes its own harm with it, so the empty chassis can be repaired completely.
        var damage = GetFishDamage(body);
        ent.Comp.FishDamage = damage;
        if (ent.Comp.FishDead)
            damage.DamageDict[Asphyxiation] = ent.Comp.LethalSuffocation;
        else if (damage.DamageDict.TryGetValue(Asphyxiation, out var suffocation))
            damage.DamageDict[Asphyxiation] = FixedPoint2.Min(suffocation, ent.Comp.LethalSuffocation - 1f);

        var fromBody = GetFishDamage(body);
        if (!fromBody.Empty)
            _damageable.TryChangeDamage(body, -fromBody, ignoreResistances: true, interruptsDoAfters: false);

        ent.Comp.StoredName = Name(body);
        UpdateName(ent);

        chassis.EjectAt = null;
        chassis.Leaking = false;
        SetSpeed((body, chassis), 1f);
        _alerts.ClearAlert(body, WaterAlert);
        _alerts.ClearAlert(body, LeakAlert);
    }

    #endregion

    #region Dome

    private void OnRejuvenate(Entity<AquariumDomeComponent> ent, ref RejuvenateEvent args)
    {
        Restore(ent);
        UpdateName(ent);
    }

    // Blows only reach the dome itself once it is off the chassis.
    private void OnDamageChanged(Entity<AquariumDomeComponent> ent, ref DamageChangedEvent args)
    {
        if (!args.DamageIncreased || CompOrNull<OrganComponent>(ent)?.Body != null)
            return;

        var total = _damageable.GetTotalDamage(ent.Owner).Float();
        if (ent.Comp.HasDome)
        {
            if (total >= ent.Comp.DomeIntegrity)
                Shatter(ent);
        }
        else if (!ent.Comp.FishDead && total >= ent.Comp.FishIntegrity)
        {
            KillFish(ent);
            _adminLog.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(args.Origin):user} killed the fish {ToPrettyString(ent.Owner):target}");
            _popup.PopupEntity(Loc.GetString("aquarian-fish-squashed", ("fish", ent.Owner)), ent, PopupType.MediumCaution);
        }
    }

    private void OnLand(Entity<AquariumDomeComponent> ent, ref LandEvent args)
    {
        if (ent.Comp.HasDome)
            _damageable.TryChangeDamage(ent.Owner, ent.Comp.LandDamage, origin: args.User);
    }

    /// <summary>
    /// Breaks the dome. The water splashes out, a shard of glass is left and the fish flops on the floor.
    /// </summary>
    public void Shatter(Entity<AquariumDomeComponent> ent)
    {
        if (!ent.Comp.HasDome)
            return;

        if (CompOrNull<OrganComponent>(ent)?.Body is { } body)
            Unmount(ent, body);
        else if (_container.TryGetContainingContainer(ent.Owner, out var container))
            _transform.DropNextTo(ent.Owner, container.Owner);

        ent.Comp.HasDome = false;
        Dirty(ent);
        SetWaterLevel(ent, 0f);
        _damageable.ClearAllDamage(ent.Owner);

        if (_solution.TryGetSolution(ent.Owner, DomeSolution, out var solution, out _))
        {
            Spill(ent, solution.Value, solution.Value.Comp.Solution.Volume, sound: true);
            _solution.SetCapacity(solution.Value, FixedPoint2.Zero);
        }

        Spawn(ent.Comp.Shard, Transform(ent).Coordinates);
        _audio.PlayPvs(ent.Comp.ShatterSound, ent);
        UpdateName(ent);
        _popup.PopupEntity(Loc.GetString("aquarian-dome-shattered", ("fish", ent.Owner)), ent, PopupType.LargeCaution);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"The dome of {ToPrettyString(ent.Owner):target} shattered");
    }

    /// <summary>
    /// Moves a bare fish into an empty dome, along with whatever is in the dome.
    /// </summary>
    public bool TryRehouse(Entity<AquariumDomeComponent> ent, Entity<AquariumDomeShellComponent> shell)
    {
        if (ent.Comp.HasDome || !_solution.TryGetSolution(ent.Owner, DomeSolution, out var solution, out _))
            return false;

        ent.Comp.HasDome = true;
        _damageable.ClearAllDamage(ent.Owner);
        _solution.SetCapacity(solution.Value, ent.Comp.DomeVolume);
        if (_solution.TryGetSolution(shell.Owner, shell.Comp.Solution, out var water, out _))
            _solution.TryAddSolution(solution.Value, _solution.SplitSolution(water.Value, water.Value.Comp.Solution.Volume));

        Dirty(ent);
        SetWaterLevel(ent, GetWater(ent));
        UpdateName(ent);
        QueueDel(shell);
        return true;
    }

    private void UpdateName(Entity<AquariumDomeComponent> ent)
    {
        var item = Loc.GetString(ent.Comp switch
        {
            { FishDead: true, HasDome: true } => "aquarian-dome-name-dead",
            { FishDead: true } => "aquarian-fish-name-dead",
            { HasDome: true } => "aquarian-dome-name",
            _ => "aquarian-fish-name",
        });

        _metaData.SetEntityName(ent,
            ent.Comp.StoredName is { } name
                ? Loc.GetString("aquarian-dome-name-owned", ("item", item), ("name", name))
                : item);
    }

    private void OnExamined(Entity<AquariumDomeComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString(ent.Comp switch
        {
            { FishDead: true } => "aquarian-examine-fish-dead",
            { HasDome: false, WaterLevel: AquariumWaterLevel.Full } => "aquarian-examine-fish-water",
            { HasDome: false } => "aquarian-examine-fish-air",
            _ => GetWaterExamine(ent),
        }));
    }

    /// <summary>
    /// Describes the water in the dome to an onlooker.
    /// </summary>
    public LocId GetWaterExamine(Entity<AquariumDomeComponent> ent)
    {
        var water = GetWater(ent);
        return water < ent.Comp.EmptyWater ? "aquarian-examine-water-empty"
            : water < ent.Comp.LowWater ? "aquarian-examine-water-low"
            : water < ent.Comp.FullWater * 0.75f ? "aquarian-examine-water-half"
            : "aquarian-examine-water-full";
    }

    #endregion

    #region Bare fish

    private void OnAfterInteract(Entity<AquariumDomeComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target || ent.Comp.HasDome)
            return;

        if (TryComp<AquariumDomeShellComponent>(target, out var shell))
        {
            args.Handled = true;
            if (TryRehouse(ent, (target, shell)))
                _popup.PopupEntity(Loc.GetString("aquarian-fish-rehoused", ("fish", ent.Owner)), ent, args.User);

            return;
        }

        // Another dome is taken: its own fish lives there.
        if (!HasComp<ItemComponent>(target) || !HasComp<DrainableSolutionComponent>(target) || HasComp<AquariumDomeComponent>(target))
            return;

        args.Handled = true;
        TryEnterVessel(ent, target, args.User);
    }

    /// <summary>
    /// Lets a bare fish into a beaker, a bucket or another vessel with water.
    /// </summary>
    public bool TryEnterVessel(Entity<AquariumDomeComponent> ent, EntityUid vessel, EntityUid? user = null)
    {
        if (ent.Comp.HasDome || HasComp<AquariumDomeComponent>(vessel) || !_solution.TryGetDrainableSolution(vessel, out _, out var solution))
            return false;

        LocId? problem = solution.MaxVolume < ent.Comp.VesselMinVolume ? "aquarian-vessel-too-small"
            : GetWater(ent, solution) < ent.Comp.VesselMinWater ? "aquarian-vessel-too-dry"
            : HasComp<AquariumVesselComponent>(vessel) ? "aquarian-vessel-taken"
            : null;
        if (problem is { } reason)
        {
            if (user != null)
                _popup.PopupEntity(Loc.GetString(reason, ("vessel", vessel)), vessel, user.Value);

            return false;
        }

        var slot = _container.EnsureContainer<ContainerSlot>(vessel, AquariumVesselComponent.ContainerId);
        slot.ShowContents = true;
        if (!_container.Insert(ent.Owner, slot))
            return false;

        EnsureComp<AquariumVesselComponent>(vessel);
        SetWaterLevel(ent, GetWater(ent));
        if (user != null)
            _popup.PopupEntity(Loc.GetString("aquarian-vessel-entered", ("fish", ent.Owner), ("vessel", vessel)), vessel, user.Value);

        return true;
    }

    private void OnVesselExamined(Entity<AquariumVesselComponent> ent, ref ExaminedEvent args)
    {
        if (GetVesselFish(ent) is { } fish)
            args.PushMarkup(Loc.GetString("aquarian-vessel-examine", ("fish", fish)));
    }

    private void OnVesselVerbs(Entity<AquariumVesselComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands == null || GetVesselFish(ent) is not { } fish)
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("aquarian-verb-take-out"),
            Act = () =>
            {
                _transform.DropNextTo(fish, ent.Owner);
                _hands.TryPickupAnyHand(user, fish);
            },
        });
    }

    private EntityUid? GetVesselFish(EntityUid vessel)
    {
        return _container.TryGetContainer(vessel, AquariumVesselComponent.ContainerId, out var container)
               && container.ContainedEntities.Count > 0
            ? container.ContainedEntities[0]
            : null;
    }

    private void OnVesselRemoved(Entity<AquariumVesselComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID != AquariumVesselComponent.ContainerId || TerminatingOrDeleted(ent))
            return;

        RemComp<AquariumVesselComponent>(ent);
        if (TryComp<AquariumDomeComponent>(args.Entity, out var dome))
            SetWaterLevel((args.Entity, dome), 0f);
    }

    // A broken beaker must not take the character inside with it.
    private void OnVesselTerminating(Entity<AquariumVesselComponent> ent, ref EntityTerminatingEvent args)
    {
        if (GetVesselFish(ent) is { } fish && !TerminatingOrDeleted(Transform(ent).ParentUid))
            _transform.DropNextTo(fish, ent.Owner);
    }

    private void OnInteractUsing(Entity<AquariumDomeComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || ent.Comp.HasDome)
            return;

        if (TryComp<AquariumDomeShellComponent>(args.Used, out var shell))
        {
            args.Handled = TryRehouse(ent, (args.Used, shell));
            return;
        }

        if (ent.Comp.Sliced)
        {
            if (_tool.HasQuality(args.Used, ent.Comp.SliceQuality))
                _popup.PopupEntity(Loc.GetString("aquarian-fish-sliced-already", ("fish", ent.Owner)), ent, args.User);

            return;
        }

        args.Handled = _tool.UseTool(args.Used,
            args.User,
            ent,
            (float) ent.Comp.SliceDelay.TotalSeconds,
            ent.Comp.SliceQuality,
            new AquarianSliceDoAfterEvent());
    }

    private void OnSliced(Entity<AquariumDomeComponent> ent, ref AquarianSliceDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || ent.Comp.HasDome || ent.Comp.Sliced)
            return;

        args.Handled = true;
        ent.Comp.Sliced = true;
        _adminLog.Add(LogType.Gib, LogImpact.High, $"{ToPrettyString(args.User):user} cut the fish {ToPrettyString(ent.Owner):target} up into sushi");
        _popup.PopupEntity(Loc.GetString("aquarian-fish-sliced", ("fish", ent.Owner)), args.User, PopupType.MediumCaution);

        for (var i = 0; i < ent.Comp.SliceCount; i++)
        {
            SpawnNextToOrDrop(ent.Comp.SliceResult, ent);
        }

        // What is left is still somebody who may be brought back, so it is never deleted.
        KillFish(ent);
    }

    #endregion
}
