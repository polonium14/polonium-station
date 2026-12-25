using Content.Server.Research.Systems;
using Content.Shared._Polonium.Abductors;
using Content.Shared.Administration.Logs;
using Content.Shared.Body;
using Content.Shared.Cargo;
using Content.Shared.Database;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Research.Components;
using Content.Shared.StatusEffectNew;
using Content.Shared.Trigger.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Abductors;

public sealed partial class AbductorGlandSystem : EntitySystem
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(1);

    [Dependency] private BodySystem _body = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private ResearchSystem _research = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private StatusEffectsSystem _status = default!;
    [Dependency] private TriggerSystem _trigger = default!;

    private readonly List<Entity<AbductorGlandComponent>> _pulsed = new();
    private TimeSpan _nextCheck;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AbductorGlandComponent, OrganGotInsertedEvent>(OnInserted);
        SubscribeLocalEvent<AbductorGlandComponent, OrganGotRemovedEvent>(OnRemoved);
        SubscribeLocalEvent<AbductorGlandComponent, PriceCalculationEvent>(OnPriceCalculation);
        SubscribeLocalEvent<AbductorGlandComponent, AfterInteractEvent>(OnAfterInteract);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        if (now < _nextCheck)
            return;

        _nextCheck = now + CheckInterval;

        var query = EntityQueryEnumerator<AbductorGlandComponent>();
        while (query.MoveNext(out var uid, out var gland))
        {
            if (gland.Body is not { } body || gland.Uses == 0 || now < gland.NextTrigger)
                continue;

            gland.NextTrigger = now + NextDelay(gland);
            if (_mobState.IsDead(body))
                continue;

            if (gland.Uses is { } uses)
                gland.Uses = uses - 1;

            _trigger.Trigger(uid, body, predicted: false);
        }
    }

    /// <summary>
    /// Wakes every gland in the body and collects what the Curator has to report about them.
    /// </summary>
    public List<ProtoId<AbductorCuratorLinePrototype>> WakeAll(EntityUid body)
    {
        var reports = new List<ProtoId<AbductorCuratorLinePrototype>>();
        foreach (var gland in _body.EnumerateOrgans<AbductorGlandComponent>(body))
        {
            var comp = gland.Comp2;
            reports.Add(comp.Report);
            if (comp.Awake)
                continue;

            comp.Awake = true;
            Start((gland.Owner, comp), body);
        }

        return reports;
    }

    public bool HasAwakeGland(EntityUid body)
    {
        foreach (var gland in _body.EnumerateOrgans<AbductorGlandComponent>(body))
        {
            if (gland.Comp2.Awake)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Collects the living bodies that carry a gland the chamber has woken.
    /// </summary>
    public void GetCarriers(HashSet<EntityUid> carriers)
    {
        var query = EntityQueryEnumerator<AbductorGlandComponent>();
        while (query.MoveNext(out var gland))
        {
            if (gland.Awake && gland.Body is { } body && !_mobState.IsDead(body))
                carriers.Add(body);
        }
    }

    /// <summary>
    /// Makes the awake glands of this body act right away instead of waiting for their own rhythm.
    /// </summary>
    public AbductorPulseResult Pulse(EntityUid body)
    {
        _pulsed.Clear();
        foreach (var gland in _body.EnumerateOrgans<AbductorGlandComponent>(body))
        {
            if (gland.Comp2.Awake && gland.Comp2.Body == body)
                _pulsed.Add((gland.Owner, gland.Comp2));
        }

        var now = _timing.CurTime;
        var result = AbductorPulseResult.NoGland;
        foreach (var (uid, gland) in _pulsed)
        {
            if (now < gland.NextPulse)
            {
                if (result == AbductorPulseResult.NoGland)
                    result = AbductorPulseResult.Recharging;

                continue;
            }

            gland.NextPulse = now + gland.PulseCooldown;
            if (gland.Uses == 0)
            {
                if (result != AbductorPulseResult.Fired)
                    result = AbductorPulseResult.Passive;

                continue;
            }

            if (gland.Uses is { } uses)
                gland.Uses = uses - 1;

            result = AbductorPulseResult.Fired;
            _trigger.Trigger(uid, body, predicted: false);
        }

        return result;
    }

    /// <summary>
    /// Makes every woken gland in a living body act at once. Neither the rest after a pulse nor the uses
    /// the gland has left matter, and none are spent.
    /// </summary>
    public void Resonate()
    {
        _pulsed.Clear();
        var query = EntityQueryEnumerator<AbductorGlandComponent>();
        while (query.MoveNext(out var uid, out var gland))
        {
            if (gland.Awake && gland.Body is { } body && !_mobState.IsDead(body))
                _pulsed.Add((uid, gland));
        }

        foreach (var (uid, gland) in _pulsed)
        {
            if (gland.Body is { } body && !TerminatingOrDeleted(body))
                _trigger.Trigger(uid, body, predicted: false);
        }
    }

    private void OnInserted(Entity<AbductorGlandComponent> ent, ref OrganGotInsertedEvent args)
    {
        if (ent.Comp.Awake)
            Start(ent, args.Target);
    }

    private void OnRemoved(Entity<AbductorGlandComponent> ent, ref OrganGotRemovedEvent args)
    {
        if (ent.Comp.Body is not { } body)
            return;

        ent.Comp.Body = null;
        if (!TerminatingOrDeleted(body))
        {
            EntityManager.RemoveComponents(body, ent.Comp.AddedComponents);
            if (ent.Comp.BodyStatusEffect is { } effect)
                _status.TryRemoveStatusEffect(body, effect);
        }

        ent.Comp.AddedComponents = new ComponentRegistry();
    }

    private void OnPriceCalculation(Entity<AbductorGlandComponent> ent, ref PriceCalculationEvent args)
    {
        if (ent.Comp.Awake && ent.Comp.Body == null)
            args.Price += ent.Comp.TrophyPrice;
    }

    private void OnAfterInteract(Entity<AbductorGlandComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled
            || !args.CanReach
            || args.Target is not { } target
            || !TryComp<ResearchServerComponent>(target, out var server))
        {
            return;
        }

        args.Handled = true;
        if (!ent.Comp.Awake)
        {
            _popup.PopupEntity(Loc.GetString("abductor-gland-research-dormant"), target, args.User);
            return;
        }

        _research.ModifyServerPoints(target, ent.Comp.TrophyPoints, server);
        _popup.PopupEntity(Loc.GetString("abductor-gland-research-done", ("points", ent.Comp.TrophyPoints)), target, args.User);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(args.User):user} fed the abductor gland {ToPrettyString(ent):gland} to {ToPrettyString(target):server} for {ent.Comp.TrophyPoints} research points");
        QueueDel(ent);
    }

    private void Start(Entity<AbductorGlandComponent> ent, EntityUid body)
    {
        ent.Comp.Body = body;
        ent.Comp.NextTrigger = _timing.CurTime + NextDelay(ent.Comp);

        var missing = new ComponentRegistry();
        foreach (var (name, entry) in ent.Comp.BodyComponents)
        {
            if (!HasComp(body, entry.Component.GetType()))
                missing[name] = entry;
        }

        EntityManager.AddComponents(body, missing, removeExisting: false);
        ent.Comp.AddedComponents = missing;

        if (ent.Comp.BodyStatusEffect is { } effect)
            _status.TrySetStatusEffectDuration(body, effect);
    }

    private TimeSpan NextDelay(AbductorGlandComponent gland)
    {
        return _random.Next(gland.MinInterval, gland.MaxInterval);
    }
}

public enum AbductorPulseResult : byte
{
    NoGland,
    Recharging,

    /// <summary>
    /// The gland answered, but it has nothing to fire: its effect works all the time.
    /// </summary>
    Passive,
    Fired,
}
