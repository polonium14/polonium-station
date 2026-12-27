using Content.Shared.Administration.Logs;
using Content.Shared.Clothing.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.EntityEffects;
using Content.Shared.Inventory;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Xenobiology.Crossbreeds;

/// <summary>
/// Items that work on whoever carries them: stabilized crossbreeds and some of the things made by others.
/// </summary>
public sealed partial class SlimeCharmSystem : EntitySystem
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// A bit longer than the time between the checks, so that the effects do not flicker.
    /// </summary>
    private static readonly TimeSpan StatusDuration = TimeSpan.FromSeconds(3);

    [Dependency] private CarriedItemsSystem _carried = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private SharedEntityEffectsSystem _effects = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private StatusEffectsSystem _status = default!;

    private readonly HashSet<(EntityUid Carrier, string? Charm)> _working = new();
    private readonly List<(Entity<SlimeCharmComponent> Charm, Entity<MobStateComponent> Carrier)> _carriedCharms = new();
    private TimeSpan _nextCheck;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextCheck)
            return;

        _nextCheck = _timing.CurTime + CheckInterval;
        _working.Clear();
        _carriedCharms.Clear();
        var query = EntityQueryEnumerator<SlimeCharmComponent>();
        while (query.MoveNext(out var uid, out var charm))
        {
            if (FindCarrier(uid) is { } carrier
                && TryComp<MobStateComponent>(carrier, out var state)
                && (!charm.WornOnly || IsWorn(uid))
                && _working.Add((carrier, Prototype(uid)?.ID)))
            {
                _carriedCharms.Add(((uid, charm), (carrier, state)));
            }
        }

        // The effects can move things around, so they have to wait until everything has been found.
        foreach (var (charm, carrier) in _carriedCharms)
        {
            if (!TerminatingOrDeleted(charm) && !TerminatingOrDeleted(carrier))
                Work(charm, carrier);
        }
    }

    private EntityUid? FindCarrier(EntityUid uid)
    {
        var carrier = _carried.GetCarrier(uid);
        if (!TryComp<SlimeRescueCharmComponent>(uid, out var rescue))
            return carrier;

        // Whoever collapses drops what they hold, and that is when they need the charm.
        var last = rescue.LastCarrier;
        rescue.LastCarrier = carrier;
        if (carrier == null && TryComp<MobStateComponent>(last, out var state) && state.CurrentState == rescue.State)
            return last;

        return carrier;
    }

    private bool IsWorn(EntityUid uid)
    {
        return TryComp<ClothingComponent>(uid, out var clothing) && _inventory.InSlotWithAnyFlags(uid, clothing.Slots);
    }

    private void Work(Entity<SlimeCharmComponent> ent, Entity<MobStateComponent> carrier)
    {
        if (TryComp<SlimeRescueCharmComponent>(ent, out var rescue) && carrier.Comp.CurrentState == rescue.State)
        {
            _popup.PopupEntity(Loc.GetString("slime-charm-rescue", ("charm", ent.Owner)), carrier, PopupType.Medium);
            _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(ent):entity} was used up to save {ToPrettyString(carrier):target}");
            _effects.ApplyEffects(carrier, rescue.Effects, 1f, carrier);
            QueueDel(ent);
            return;
        }

        if (carrier.Comp.CurrentState == MobState.Dead)
            return;

        foreach (var status in ent.Comp.StatusEffects)
        {
            _status.TryUpdateStatusEffectDuration(carrier, status, StatusDuration);
        }

        if (TryComp<SlimeReflexCharmComponent>(ent, out var reflex))
            React((ent, reflex), carrier);

        if (_timing.CurTime < ent.Comp.NextEffects)
            return;

        ent.Comp.NextEffects = _timing.CurTime + ent.Comp.Interval;
        _effects.ApplyEffects(carrier, ent.Comp.Effects, 1f, carrier);
    }

    private void React(Entity<SlimeReflexCharmComponent> ent, EntityUid carrier)
    {
        var damage = _damageable.GetTotalDamage(carrier);
        var hurt = ent.Comp.Last is { } last && last.Carrier == carrier && damage - last.Damage >= ent.Comp.MinDamage;
        ent.Comp.Last = (carrier, damage);
        if (!hurt || _timing.CurTime < ent.Comp.ReadyAt)
            return;

        ent.Comp.ReadyAt = _timing.CurTime + ent.Comp.Cooldown;
        _effects.ApplyEffects(carrier, ent.Comp.Effects, 1f, carrier);
    }
}
