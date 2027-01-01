using Content.Server._Polonium.Xenobiology.Crossbreeds;
using Content.Server.NPC.HTN;
using Content.Shared._Polonium.Xenobiology;
using Content.Shared.ActionBlocker;
using Content.Shared.Administration.Logs;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Pulling.Events;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Polymorph;
using Content.Shared.Popups;
using Content.Shared.Pulling.Events;
using Content.Shared.Stunnable;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Xenobiology;

/// <summary>
/// Slimes wrapping themselves around living creatures and eating them.
/// </summary>
public sealed partial class XenoSlimeLatchSystem : EntitySystem
{
    [Dependency] private ActionBlockerSystem _blocker = default!;
    [Dependency] private BloodstreamSystem _bloodstream = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private HTNSystem _htn = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SatiationSystem _satiation = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private XenoSlimeTraitSystem _trait = default!;

    private readonly List<(EntityUid Victim, XenoSlimeVictimComponent Comp)> _feeding = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<XenoSlimeComponent, XenoSlimeLatchActionEvent>(OnLatchAction);
        SubscribeLocalEvent<XenoSlimeComponent, XenoSlimeLatchDoAfterEvent>(OnLatchDoAfter);
        SubscribeLocalEvent<XenoSlimeComponent, MobStateChangedEvent>(OnSlimeStateChanged);
        SubscribeLocalEvent<XenoSlimeComponent, BeingPulledAttemptEvent>(OnBeforePulled);
        SubscribeLocalEvent<XenoSlimeComponent, PullAttemptEvent>(OnPulled);
        SubscribeLocalEvent<XenoSlimeComponent, EntGotInsertedIntoContainerMessage>(OnSlimeInserted);
        SubscribeLocalEvent<XenoSlimeComponent, XenoSlimeSplitEvent>(OnSlimeSplit);
        SubscribeLocalEvent<XenoSlimeComponent, ComponentShutdown>(OnSlimeShutdown);

        SubscribeLocalEvent<XenoSlimeVictimComponent, MobStateChangedEvent>(OnVictimStateChanged);
        SubscribeLocalEvent<XenoSlimeVictimComponent, EntGotInsertedIntoContainerMessage>(OnVictimInserted);
        SubscribeLocalEvent<XenoSlimeVictimComponent, EntityTerminatingEvent>(OnVictimTerminating);
        SubscribeLocalEvent<XenoSlimeVictimComponent, PolymorphedEvent>(OnVictimPolymorphed);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // Feeding can kill the victim, which ends the feeding and removes the component.
        _feeding.Clear();
        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<XenoSlimeVictimComponent>();
        while (query.MoveNext(out var uid, out var victim))
        {
            if (now >= victim.NextFeed)
                _feeding.Add((uid, victim));
        }

        foreach (var (uid, victim) in _feeding)
        {
            Feed((uid, victim));
        }
    }

    private void Feed(Entity<XenoSlimeVictimComponent> victim)
    {
        if (!TryComp<XenoSlimeComponent>(victim.Comp.Slime, out var comp) || comp.Victim != victim.Owner)
        {
            RemComp<XenoSlimeVictimComponent>(victim);
            return;
        }

        var slime = new Entity<XenoSlimeComponent>(victim.Comp.Slime, comp);
        if (Transform(slime).ParentUid != victim.Owner)
        {
            Unlatch(slime);
            return;
        }

        victim.Comp.NextFeed = _timing.CurTime + comp.FeedInterval;
        var trait = _trait.GetTrait(slime);
        var damage = comp.FeedDamage * (trait?.DamageMultiplier ?? 1f);

        if (TryComp<SatiationComponent>(slime, out var satiation))
        {
            _satiation.ModifyValue(
                (slime, satiation),
                SatiationSystem.Hunger,
                damage.GetTotal().Float() * (trait?.NutritionMultiplier ?? 1f));
        }

        if (TryComp<BloodstreamComponent>(victim, out var bloodstream))
        {
            _bloodstream.TryModifyBloodLevel((victim, bloodstream), -FixedPoint2.New(comp.FeedBlood));
            _bloodstream.TryAddToBloodstream(
                (victim, bloodstream),
                new Solution(comp.ToxinReagent, FixedPoint2.New(comp.ToxinAmount)));
        }

        // Last, because this is what can end the feeding.
        _damageable.TryChangeDamage(victim.Owner, damage, true, origin: slime);
    }

    private void OnLatchAction(Entity<XenoSlimeComponent> ent, ref XenoSlimeLatchActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        if (ent.Comp.Victim != null)
        {
            Unlatch(ent);
            return;
        }

        if (!TryStartLatch(ent, args.Target))
            _popup.PopupEntity(Loc.GetString("xeno-slime-latch-invalid"), ent, ent);
    }

    private void OnLatchDoAfter(Entity<XenoSlimeComponent> ent, ref XenoSlimeLatchDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Target is not { } target || !CanLatch(ent, target))
            return;

        args.Handled = true;
        Latch(ent, target);
    }

    private void OnSlimeStateChanged(Entity<XenoSlimeComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState == MobState.Dead)
            Unlatch(ent);
    }

    private void OnBeforePulled(Entity<XenoSlimeComponent> ent, ref BeingPulledAttemptEvent args)
    {
        // Whoever is being eaten cannot get a grip on the slime, but can still hit it.
        if (args.Puller == ent.Comp.Victim)
            args.Cancel();
    }

    private void OnPulled(Entity<XenoSlimeComponent> ent, ref PullAttemptEvent args)
    {
        if (args.Cancelled || args.PulledUid != ent.Owner || ent.Comp.Victim is not { } victim)
            return;

        Unlatch(ent);
        _stun.TryUpdateStunDuration(ent, ent.Comp.TornOffStun);
        _popup.PopupEntity(
            Loc.GetString("xeno-slime-torn-off", ("slime", ent.Owner), ("victim", victim)),
            victim,
            PopupType.Medium);
    }

    private void OnSlimeInserted(Entity<XenoSlimeComponent> ent, ref EntGotInsertedIntoContainerMessage args)
    {
        Unlatch(ent);
    }

    private void OnSlimeSplit(Entity<XenoSlimeComponent> ent, ref XenoSlimeSplitEvent args)
    {
        if (ent.Comp.Victim is not { } victim)
            return;

        Unlatch(ent);
        if (TryComp<XenoSlimeComponent>(args.Offspring[0], out var child)
            && CanLatch((args.Offspring[0], child), victim))
        {
            Latch((args.Offspring[0], child), victim);
        }
    }

    private void OnSlimeShutdown(Entity<XenoSlimeComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.Victim is { } victim && !TerminatingOrDeleted(victim))
            RemCompDeferred<XenoSlimeVictimComponent>(victim);
    }

    private void OnVictimStateChanged(Entity<XenoSlimeVictimComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead || !TryComp<XenoSlimeComponent>(ent.Comp.Slime, out var comp))
            return;

        var slime = new Entity<XenoSlimeComponent>(ent.Comp.Slime, comp);
        Unlatch(slime);
        _audio.PlayPvs(comp.FeedSound, slime);

        if (!HasComp<HumanoidProfileComponent>(ent))
            comp.Friendship = MathF.Min(1f, comp.Friendship + comp.FriendshipPerMeal);
    }

    private void OnVictimInserted(Entity<XenoSlimeVictimComponent> ent, ref EntGotInsertedIntoContainerMessage args)
    {
        if (TryComp<XenoSlimeComponent>(ent.Comp.Slime, out var slime))
            Unlatch((ent.Comp.Slime, slime));
    }

    private void OnVictimTerminating(Entity<XenoSlimeVictimComponent> ent, ref EntityTerminatingEvent args)
    {
        // The slime is a child of its victim and would be deleted along with it.
        if (TryComp<XenoSlimeComponent>(ent.Comp.Slime, out var slime))
            Unlatch((ent.Comp.Slime, slime));
    }

    private void OnVictimPolymorphed(Entity<XenoSlimeVictimComponent> ent, ref PolymorphedEvent args)
    {
        if (!TryComp<XenoSlimeComponent>(ent.Comp.Slime, out var comp))
            return;

        // The old body has already been put away on another map, and the slime went along with it.
        var slime = new Entity<XenoSlimeComponent>(ent.Comp.Slime, comp);
        _transform.DropNextTo(slime.Owner, args.NewEntity);
        Unlatch(slime);
    }

    /// <summary>
    /// Whether the slime could feed on something if it were close enough.
    /// </summary>
    public bool IsEdible(EntityUid target)
    {
        return HasComp<MobStateComponent>(target)
            && HasComp<BloodstreamComponent>(target)
            && !_mobState.IsDead(target)
            && !HasComp<XenoSlimeComponent>(target)
            && !HasComp<XenoSlimeVictimComponent>(target)
            && !_container.IsEntityInContainer(target);
    }

    private bool CanLatch(Entity<XenoSlimeComponent> ent, EntityUid target)
    {
        return ent.Comp.Victim == null
            && !TerminatingOrDeleted(target)
            && !_mobState.IsIncapacitated(ent)
            && IsEdible(target)
            && _blocker.CanInteract(ent, target)
            && _interaction.InRangeUnobstructed(ent.Owner, target);
    }

    /// <summary>
    /// Starts wrapping the slime around a creature. The creature can still get away.
    /// </summary>
    public bool TryStartLatch(Entity<XenoSlimeComponent> ent, EntityUid target)
    {
        if (!CanLatch(ent, target))
            return false;

        var doAfter = new DoAfterArgs(EntityManager, ent, ent.Comp.LatchDelay, new XenoSlimeLatchDoAfterEvent(), ent, target)
        {
            BreakOnDamage = true,
            BreakOnMove = true,
            NeedHand = false,
        };

        if (!_doAfter.TryStartDoAfter(doAfter))
            return false;

        _popup.PopupEntity(
            Loc.GetString("xeno-slime-latch-attempt", ("slime", ent.Owner), ("target", target)),
            ent,
            PopupType.MediumCaution);
        return true;
    }

    private void Latch(Entity<XenoSlimeComponent> ent, EntityUid target)
    {
        ent.Comp.Victim = target;
        Dirty(ent);

        var victim = EnsureComp<XenoSlimeVictimComponent>(target);
        victim.Slime = ent;
        victim.NextFeed = _timing.CurTime + ent.Comp.FeedInterval;

        SetThinking(ent, false);
        _physics.SetCanCollide(ent, false);
        _transform.SetCoordinates(ent, Transform(target).Coordinates);
        _transform.SetParent(ent, target);
        _blocker.UpdateCanMove(ent);

        _audio.PlayPvs(ent.Comp.FeedSound, ent);
        _popup.PopupEntity(
            Loc.GetString("xeno-slime-latch-success", ("slime", ent.Owner), ("target", target)),
            target,
            PopupType.LargeCaution);

        if (HasComp<HumanoidProfileComponent>(target))
            _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(ent):entity} started feeding on {ToPrettyString(target):target}");

        var ev = new XenoSlimeLatchedEvent(target);
        RaiseLocalEvent(ent, ref ev);
    }

    /// <summary>
    /// Makes the slime let go of its victim.
    /// </summary>
    public void Unlatch(Entity<XenoSlimeComponent> ent)
    {
        if (ent.Comp.Victim is not { } victim)
            return;

        ent.Comp.Victim = null;
        if (!TerminatingOrDeleted(victim))
            RemComp<XenoSlimeVictimComponent>(victim);

        if (TerminatingOrDeleted(ent))
            return;

        Dirty(ent);
        // When the whole grid is being deleted, there is nowhere left to drop the slime.
        if (Transform(ent).ParentUid == victim && !TerminatingOrDeleted(Transform(victim).ParentUid))
            _transform.DropNextTo(ent.Owner, victim);

        _physics.SetCanCollide(ent, true);
        _blocker.UpdateCanMove(ent);
        SetThinking(ent, true);
    }

    /// <summary>
    /// Turns the slime's own will on or off.
    /// </summary>
    public void SetThinking(EntityUid uid, bool thinking, float delay = 1f)
    {
        if (TryComp<HTNComponent>(uid, out var htn))
            _htn.SetHTNEnabled((uid, htn), thinking, delay);
    }
}
