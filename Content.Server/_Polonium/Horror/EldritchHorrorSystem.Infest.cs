using System.Numerics;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Resist;
using Content.Shared._Polonium.Horror;
using Content.Shared._Polonium.Horror.Components;
using Content.Shared._Shitmed.Body;
using Content.Shared._Shitmed.Medical.Surgery;
using Content.Shared.Atmos;
using Content.Shared.Atmos.EntitySystems;
using Content.Shared.Bed.Cryostorage;
using Content.Shared.Body;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.MedicalScanner;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Nutrition.Components;
using Content.Shared.Polymorph;
using Content.Shared.Popups;
using Content.Shared.Temperature;
using Content.Shared.Throwing;
using Robust.Shared.Containers;
using Robust.Shared.Player;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Horror;

public sealed partial class EldritchHorrorSystem
{
    [Dependency] private BarotraumaSystem _barotrauma = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private FlammableSystem _flammable = default!;

    private void InitializeInfest()
    {
        SubscribeLocalEvent<EldritchHorrorComponent, HorrorInfestActionEvent>(OnInfest);
        SubscribeLocalEvent<EldritchHorrorComponent, HorrorInfestDoAfterEvent>(OnInfestDoAfter);
        SubscribeLocalEvent<EldritchHorrorComponent, HorrorLeapDoAfterEvent>(OnLeapDoAfter);
        SubscribeLocalEvent<EldritchHorrorComponent, StopThrowEvent>(OnLeapEnded);
        SubscribeLocalEvent<EldritchHorrorComponent, HorrorLeaveHostActionEvent>(OnLeave);
        SubscribeLocalEvent<EldritchHorrorComponent, DoAfterAttemptEvent<HorrorLeaveHostDoAfterEvent>>(OnLeaveAttempt);
        SubscribeLocalEvent<EldritchHorrorComponent, HorrorLeaveHostDoAfterEvent>(OnLeaveDoAfter);
        SubscribeLocalEvent<EldritchHorrorComponent, EntGotRemovedFromContainerMessage>(OnRemovedFromContainer);
        SubscribeLocalEvent<EldritchHorrorComponent, RefreshPressureImmunityEvent>(OnRefreshPressureImmunity);
        SubscribeLocalEvent<EldritchHorrorComponent, BeforeHeatExchangeEvent>(OnBeforeHeatExchange);

        SubscribeLocalEvent<EldritchHorrorInfestedComponent, ComponentInit>(OnInfestedInit);
        SubscribeLocalEvent<EldritchHorrorInfestedComponent, MobStateChangedEvent>(OnHostStateChanged);
        SubscribeLocalEvent<EldritchHorrorInfestedComponent, OrganRemovedFromEvent>(OnHostOrganRemoved);
        SubscribeLocalEvent<EldritchHorrorInfestedComponent, PolymorphedEvent>(OnHostPolymorphed);
        SubscribeLocalEvent<EldritchHorrorInfestedComponent, EntityTerminatingEvent>(OnHostTerminating);
        SubscribeLocalEvent<EldritchHorrorInfestedComponent, EntGotInsertedIntoContainerMessage>(OnHostInserted);
        SubscribeLocalEvent<HorrorRemovalStepComponent, SurgeryStepEvent>(OnRemovalStep);
    }

    private void OnInfestedInit(Entity<EldritchHorrorInfestedComponent> ent, ref ComponentInit args)
    {
        ent.Comp.HorrorContainer = _container.EnsureContainer<ContainerSlot>(ent, EldritchHorrorInfestedComponent.HorrorContainerId);
    }

    #region In

    private void OnInfest(Entity<EldritchHorrorComponent> ent, ref HorrorInfestActionEvent args)
    {
        if (args.Handled || !CanInfest(ent, args.Target))
            return;

        if (!_interaction.InRangeUnobstructed(ent.Owner, args.Target))
        {
            args.Handled = PrepareLeap(ent, args.Target);
            return;
        }

        var doAfter = new DoAfterArgs(EntityManager, ent, ent.Comp.InfestTime, new HorrorInfestDoAfterEvent(), ent, args.Target)
        {
            BreakOnDamage = true,
            BreakOnMove = true,
            Hidden = true,
        };

        if (!_doAfter.TryStartDoAfter(doAfter))
            return;

        Tell(ent, "horror-infest-start", ("target", Identified(args.Target)));
        args.Handled = true;
    }

    private bool CanInfest(Entity<EldritchHorrorComponent> ent, EntityUid target)
    {
        if (ent.Comp.Host != null || ent.Comp.Face != null)
            return false;

        if (GetInfestObstacle(target) is not { } obstacle)
            return true;

        Warn(ent, obstacle, ("target", Identified(target)));
        return false;
    }

    private LocId? GetInfestObstacle(EntityUid target)
    {
        if (!HasComp<MobStateComponent>(target) || HasComp<EldritchHorrorComponent>(target) || !HasBrainInHead(target))
            return "horror-infest-invalid";

        if (_mobState.IsDead(target))
            return "horror-infest-dead";

        if (HasComp<EldritchHorrorInfestedComponent>(target))
            return "horror-infest-taken";

        if (!HasPlayer(target))
            return "horror-infest-no-mind";

        if (HasSealedHelmet(target))
            return "horror-infest-helmet";

        return IsSugared(target) ? "horror-infest-sugar" : null;
    }

    private bool HasSealedHelmet(EntityUid target)
    {
        return _inventory.TryGetSlotEntity(target, "head", out var worn)
            && TryComp<IngestionBlockerComponent>(worn, out var blocker)
            && blocker.Enabled;
    }

    private bool HasPlayer(EntityUid target)
    {
        return _mind.TryGetMind(target, out _, out var mind) && mind.UserId is { } user && _player.TryGetSessionById(user, out _);
    }

    private void OnInfestDoAfter(Entity<EldritchHorrorComponent> ent, ref HorrorInfestDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Target is not { } target || !CanInfest(ent, target))
            return;

        args.Handled = true;
        CrawlIn(ent, target);
    }

    private void CrawlIn(Entity<EldritchHorrorComponent> ent, EntityUid target)
    {
        if (!Infest(ent, target))
            return;

        _audio.PlayPvs(ent.Comp.BurrowSound, target);
        _mindShield.GetMindshieldStatus(target, out var shielded, out _);
        if (shielded)
            Warn(ent, "horror-infest-shielded");
    }

    private bool PrepareLeap(Entity<EldritchHorrorComponent> ent, EntityUid target)
    {
        if (_container.IsEntityInContainer(ent))
        {
            Warn(ent, "horror-leap-blocked");
            return false;
        }

        var doAfter = new DoAfterArgs(EntityManager, ent, ent.Comp.InfestTime, new HorrorLeapDoAfterEvent(), ent)
        {
            BreakOnDamage = true,
            BreakOnMove = true,
            Hidden = true,
        };

        if (!_doAfter.TryStartDoAfter(doAfter))
            return false;

        ent.Comp.LeapTarget = target;
        _face.SetLeap(ent, true, false);
        Tell(ent, "horror-leap-start", ("target", Identified(target)));
        _popup.PopupEntity(Loc.GetString("horror-leap-start-others", ("horror", ent.Owner)), ent, Filter.PvsExcept(ent), true, PopupType.MediumCaution);
        return true;
    }

    private void OnLeapDoAfter(Entity<EldritchHorrorComponent> ent, ref HorrorLeapDoAfterEvent args)
    {
        _face.SetLeap(ent, false, ent.Comp.Leaping);
        if (args.Handled || ent.Comp.LeapTarget is not { } target)
            return;

        args.Handled = true;
        if (args.Cancelled)
        {
            ent.Comp.LeapTarget = null;
            return;
        }

        if (TerminatingOrDeleted(target)
            || _container.IsEntityInContainer(ent)
            || !_interaction.InRangeUnobstructed(ent.Owner, target, ent.Comp.LeapRange))
        {
            ent.Comp.LeapTarget = null;
            Warn(ent, "horror-leap-blocked");
            return;
        }

        if (!LeapAt(ent, target))
            ent.Comp.LeapTarget = null;
    }

    private bool LeapAt(Entity<EldritchHorrorComponent> ent, EntityUid target)
    {
        SetHiding(ent, false);
        // The leap adds to the speed it already has, and a running start would carry it past the target.
        _physics.SetLinearVelocity(ent, Vector2.Zero);
        var direction = _transform.GetWorldPosition(target) - _transform.GetWorldPosition(ent);
        var speed = MathF.Min(ent.Comp.LeapSpeed, direction.Length() / (float) ent.Comp.MinLeapTime.TotalSeconds);
        if (!_throwing.TryThrow(ent, direction, speed, recoil: false, animated: false, playSound: false, doSpin: false))
            return false;

        _face.SetLeap(ent, false, true);
        return true;
    }

    private void OnLeapEnded(Entity<EldritchHorrorComponent> ent, ref StopThrowEvent args)
    {
        var (head, face) = (ent.Comp.LeapTarget, ent.Comp.FaceTarget);
        ent.Comp.LeapTarget = null;
        ent.Comp.FaceTarget = null;
        _face.SetLeap(ent, false, false);

        if ((face ?? head) is not { } target || TerminatingOrDeleted(target) || _container.IsEntityInContainer(ent) || !_transform.InRange(ent.Owner, target, ent.Comp.LeapTolerance))
            return;

        if (face != null)
        {
            if (GetFaceObstacle(ent, target) == null)
                Latch(ent, target);
        }
        else if (CanInfest(ent, target))
        {
            CrawlIn(ent, target);
        }
    }

    /// <summary>
    /// Puts the horror into the target's head, without any checks.
    /// </summary>
    public bool Infest(Entity<EldritchHorrorComponent> ent, EntityUid target)
    {
        var infested = EnsureComp<EldritchHorrorInfestedComponent>(target);
        SetHiding(ent, false);
        _flammable.TryExtinguish(ent.Owner);
        if (!_container.Insert(ent.Owner, infested.HorrorContainer))
        {
            RemComp(target, infested);
            return false;
        }

        infested.Horror = ent;
        ent.Comp.Host = target;

        _barotrauma.RefreshPressureImmunity(ent);
        RemComp<CanEscapeInventoryComponent>(ent);
        EntityManager.AddComponents(ent, ent.Comp.HostComponents);
        RefreshActions(ent);

        Tell(ent, "horror-infest-done", ("target", Identified(target)));
        _popup.PopupEntity(Loc.GetString("horror-infest-done-host"), target, target, PopupType.MediumCaution);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(ent):horror} infested {ToPrettyString(target):host}");
        return true;
    }

    private void OnRefreshPressureImmunity(Entity<EldritchHorrorComponent> ent, ref RefreshPressureImmunityEvent args)
    {
        args.IsImmune |= ent.Comp.Host != null;
    }

    private void OnBeforeHeatExchange(Entity<EldritchHorrorComponent> ent, ref BeforeHeatExchangeEvent args)
    {
        if (ent.Comp.Host != null)
            args.HeatTransferModifier = 0f;
    }

    #endregion

    #region Out

    private void OnLeave(Entity<EldritchHorrorComponent> ent, ref HorrorLeaveHostActionEvent args)
    {
        if (args.Handled || ent.Comp.Host is not { } host)
            return;

        args.Handled = true;
        var sugared = IsSugared(host);
        var time = sugared ? ent.Comp.SugarLeaveTime
            : _mobState.IsCritical(host) ? ent.Comp.EscapeTime
            : ent.Comp.LeaveTime;
        var doAfter = new DoAfterArgs(EntityManager, ent, time, new HorrorLeaveHostDoAfterEvent(), ent, host)
        {
            CancelDuplicate = true,
            RequireCanInteract = false,
            Hidden = true,
            AttemptFrequency = AttemptFrequency.EveryTick,
        };

        if (!_doAfter.TryStartDoAfter(doAfter))
        {
            Tell(ent, "horror-leave-cancel");
            return;
        }

        Tell(ent, sugared ? "horror-leave-start-sugar" : "horror-leave-start");
        _popup.PopupEntity(Loc.GetString("horror-leave-start-host"), host, host, PopupType.MediumCaution);
        if (sugared)
            _popup.PopupEntity(Loc.GetString("horror-leave-start-others", ("target", Identified(host))), host, Filter.PvsExcept(host), true, PopupType.MediumCaution);
    }

    private void OnLeaveAttempt(Entity<EldritchHorrorComponent> ent, ref DoAfterAttemptEvent<HorrorLeaveHostDoAfterEvent> args)
    {
        if (ent.Comp.Controlling || ent.Comp.Host != args.Event.Target)
            args.Cancel();
    }

    private void OnLeaveDoAfter(Entity<EldritchHorrorComponent> ent, ref HorrorLeaveHostDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || ent.Comp.Host is not { } host)
            return;

        args.Handled = true;
        LeaveHost(ent);
        _audio.PlayPvs(ent.Comp.BurrowSound, ent);
        _popup.PopupEntity(Loc.GetString("horror-leave-done", ("horror", ent.Owner), ("target", Identified(host))), ent, PopupType.MediumCaution);
    }

    public void LeaveHost(Entity<EldritchHorrorComponent> ent)
    {
        if (ent.Comp.Host is not { } host)
            return;

        ReleaseControl(ent);
        if (TryComp<EldritchHorrorInfestedComponent>(host, out var infested) && infested.HorrorContainer.ContainedEntity == ent.Owner)
            _container.Remove(ent.Owner, infested.HorrorContainer, force: true);
        else
            Forget(ent, host);
    }

    private void OnRemovedFromContainer(Entity<EldritchHorrorComponent> ent, ref EntGotRemovedFromContainerMessage args)
    {
        if (args.Container.ID != EldritchHorrorInfestedComponent.HorrorContainerId || ent.Comp.Host is not { } host)
            return;

        ReleaseControl(ent);
        Forget(ent, host);
    }

    private void Forget(Entity<EldritchHorrorComponent> ent, EntityUid host)
    {
        ent.Comp.Host = null;
        if (!TerminatingOrDeleted(host))
            RemCompDeferred<EldritchHorrorInfestedComponent>(host);

        if (TerminatingOrDeleted(ent))
            return;

        _ui.CloseUi(ent.Owner, HorrorChemicalsUiKey.Key);
        _ui.CloseUi(ent.Owner, HealthAnalyzerUiKey.Key);
        _barotrauma.RefreshPressureImmunity(ent);
        EnsureComp<CanEscapeInventoryComponent>(ent);
        EntityManager.RemoveComponents(ent, ent.Comp.HostComponents);
        RefreshActions(ent);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(ent):horror} left {ToPrettyString(host):host}");
    }

    private void Extract(Entity<EldritchHorrorComponent> ent, Angle direction)
    {
        LeaveHost(ent);
        _audio.PlayPvs(ent.Comp.BurrowSound, ent);
        _stun.TryUpdateParalyzeDuration(ent, ent.Comp.ExtractionStun);
        Toss(ent, direction);
    }

    private void OnHostStateChanged(Entity<EldritchHorrorInfestedComponent> ent, ref MobStateChangedEvent args)
    {
        if (!TryGetHorror(ent, out var horror))
            return;

        switch (args.NewMobState)
        {
            case MobState.Critical:
                ReleaseControl(horror);
                _popup.PopupEntity(Loc.GetString("horror-host-dying"), horror, horror, PopupType.LargeCaution);
                break;
            case MobState.Dead:
                DieWithHost(horror, ent);
                break;
        }
    }

    private void DieWithHost(Entity<EldritchHorrorComponent> ent, EntityUid host)
    {
        LeaveHost(ent);
        _damageable.TryChangeDamage(ent.Owner, ent.Comp.HostDeathDamage, true);
        _popup.PopupEntity(Loc.GetString("horror-host-dead", ("horror", ent.Owner), ("target", Identified(host))), ent, PopupType.MediumCaution);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(ent):horror} died with its host {ToPrettyString(host):host}");
    }

    private void OnHostOrganRemoved(Entity<EldritchHorrorInfestedComponent> ent, ref OrganRemovedFromEvent args)
    {
        if (!TerminatingOrDeleted(ent)
            && CompOrNull<OrganComponent>(args.Organ)?.Category is { } category
            && (category == Head || category == Brain)
            && TryGetHorror(ent, out var horror))
            Extract(horror, _random.NextAngle());
    }

    private void OnHostPolymorphed(Entity<EldritchHorrorInfestedComponent> ent, ref PolymorphedEvent args)
    {
        if (!TryGetHorror(ent, out var horror))
            return;

        // The body's own mind is locked inside, so the polymorph moved the horror's.
        var owner = _takeover.GetOwner(ent);
        LeaveHost(horror);
        if (owner is { } mind)
            _mind.TransferTo(mind, args.NewEntity);

        if (HasBrainInHead(args.NewEntity))
            Infest(horror, args.NewEntity);
        else
            _transform.SetCoordinates(horror, Transform(args.NewEntity).Coordinates);
    }

    private void OnHostInserted(Entity<EldritchHorrorInfestedComponent> ent, ref EntGotInsertedIntoContainerMessage args)
    {
        var pod = args.Container.Owner;
        if (!HasComp<CryostorageComponent>(pod) || !TryGetHorror(ent, out var horror))
            return;

        LeaveHost(horror);
        _transform.SetCoordinates(horror, Transform(pod).Coordinates);
        _popup.PopupEntity(Loc.GetString("horror-leave-done", ("horror", horror.Owner), ("target", Identified(ent))), horror, PopupType.MediumCaution);
    }

    private void OnHostTerminating(Entity<EldritchHorrorInfestedComponent> ent, ref EntityTerminatingEvent args)
    {
        if (TryGetHorror(ent, out var horror))
            ReleaseControl(horror);
    }

    private void OnRemovalStep(Entity<HorrorRemovalStepComponent> ent, ref SurgeryStepEvent args)
    {
        if (!TryGetHorror(args.Body, out var horror))
            return;

        var across = _transform.GetWorldPosition(args.Body) - _transform.GetWorldPosition(args.User);
        Extract(horror, across.ToWorldAngle() + Angle.FromDegrees(_random.Prob(0.5f) ? 90 : -90));
        _popup.PopupEntity(Loc.GetString("horror-surgery-removed", ("horror", horror.Owner), ("target", Identified(args.Body))), horror, PopupType.Medium);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(args.User):user} pulled {ToPrettyString(horror):horror} out of {ToPrettyString(args.Body):host}");
    }

    #endregion

    private bool HasBrainInHead(EntityUid body)
    {
        return TryComp<BodyComponent>(body, out var comp)
            && LimbTargetMap.TryGetOrganByCategory(EntityManager, comp, Head, out _)
            && LimbTargetMap.TryGetOrganByCategory(EntityManager, comp, Brain, out _);
    }

    private bool TryGetHorror(EntityUid host, out Entity<EldritchHorrorComponent> horror)
    {
        horror = default;
        if (CompOrNull<EldritchHorrorInfestedComponent>(host)?.Horror is not { } uid
            || !TryComp<EldritchHorrorComponent>(uid, out var comp)
            || comp.Host != host)
            return false;

        horror = (uid, comp);
        return true;
    }
}
