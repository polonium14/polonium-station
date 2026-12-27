using System.Linq;
using Content.Shared._Funkystation.Footprints;
using Content.Shared._Funkystation.WallStains.Components;
using Content.Shared._Polonium.GunDeathmatch;
using Content.Shared.Fluids.Components;
using Content.Shared.Item;
using Content.Shared.Weapons.Ranged.Components;

namespace Content.Server._Polonium.GunDeathmatch;

public sealed partial class GunDeathmatchSystem
{
    [Dependency] private SharedMapSystem _map = default!;

    private readonly List<Entity<GunDeathmatchLitterComponent>> _litter = [];

    private void AddLitter(EntityUid uid, TimeSpan time)
    {
        if (HasComp<GunDeathmatchLitterComponent>(uid))
            return;

        var litter = AddComp<GunDeathmatchLitterComponent>(uid);
        litter.RemoveAt = Timing.CurTime + time;
        Dirty(uid, litter);
    }

    private void UpdateLitter(Entity<GunDeathmatchRuleComponent, GunDeathmatchMatchComponent> match)
    {
        CollectLitter(match.Comp1);

        _litter.Clear();
        var query = EntityQueryEnumerator<GunDeathmatchLitterComponent>();
        while (query.MoveNext(out var uid, out var litter))
        {
            if (Timing.CurTime >= litter.RemoveAt)
                QueueDel(uid);
            else if (!HasComp<GunDeathmatchBodyComponent>(uid))
                _litter.Add((uid, litter));
        }

        if (_litter.Count <= match.Comp1.MaxLitter)
            return;

        var fadeNow = Timing.CurTime + GunDeathmatchLitterComponent.FadeTime;
        foreach (var litter in _litter.OrderBy(litter => litter.Comp.RemoveAt).Take(_litter.Count - match.Comp1.MaxLitter))
        {
            if (litter.Comp.RemoveAt <= fadeNow)
                continue;

            litter.Comp.RemoveAt = fadeNow;
            Dirty(litter);
        }
    }

    /// <summary>
    /// Sets the time for everything that has come to lie on the arena since the last look.
    /// </summary>
    private void CollectLitter(GunDeathmatchRuleComponent rule)
    {
        var puddles = EntityQueryEnumerator<PuddleComponent, TransformComponent>();
        while (puddles.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapID == rule.Arena)
                AddLitter(uid, rule.StainTime);
        }

        var footprints = EntityQueryEnumerator<FootprintComponent, TransformComponent>();
        while (footprints.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapID == rule.Arena)
                AddLitter(uid, rule.StainTime);
        }

        var stains = EntityQueryEnumerator<WallStainComponent, TransformComponent>();
        while (stains.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapID == rule.Arena)
                AddLitter(uid, rule.StainTime);
        }

        // The map stays paused until the round has started, and there is nothing to see on it yet.
        var first = rule.Scenery == null && !_map.IsPaused(rule.Arena);
        if (first)
            rule.Scenery = [];

        var items = EntityQueryEnumerator<ItemComponent, TransformComponent>();
        while (items.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapID != rule.Arena || xform.Anchored || xform.ParentUid != xform.GridUid && xform.ParentUid != xform.MapUid)
                continue;

            if (first)
                rule.Scenery?.Add(uid);

            if (rule.Scenery?.Contains(uid) == true)
                continue;

            var ammo = HasComp<AmmoComponent>(uid) || HasComp<CartridgeAmmoComponent>(uid) || HasComp<BallisticAmmoProviderComponent>(uid);
            AddLitter(uid, ammo ? rule.AmmoTime : rule.TrashTime);
        }
    }
}
