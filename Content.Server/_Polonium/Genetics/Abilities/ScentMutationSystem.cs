using Content.Shared.Forensics.Components;
using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Popups;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class ScentMutationSystem : EntitySystem
{
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    [SubscribeLocalEvent]
    private void OnAction(Entity<ScentMutationComponent> ent, ref MutationEntityActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        var user = args.Performer;
        if (GetTrail(ent, user, args.Target) is not { } offset)
        {
            _popup.PopupEntity(Loc.GetString("mutation-dog-nose-nothing"), user, user);
            return;
        }

        var key = offset.Length() <= ent.Comp.CloseRange ? "mutation-dog-nose-close" : "mutation-dog-nose-far";
        _popup.PopupEntity(Loc.GetString(key, ("direction", FormatDirection(offset))), user, user, PopupType.Medium);
    }

    private string FormatDirection(System.Numerics.Vector2 offset)
        => Loc.GetString($"zzzz-fmt-direction-{offset.ToWorldAngle().GetDir()}");

    /// <summary>
    /// Returns an offset to a random mob that left its fingerprints on the item.
    /// </summary>
    private System.Numerics.Vector2? GetTrail(Entity<ScentMutationComponent> ent, EntityUid user, EntityUid item)
    {
        if (!TryComp<ForensicsComponent>(item, out var forensics) || forensics.Fingerprints.Count == 0)
            return null;

        var origin = _transform.GetMapCoordinates(user);
        var trails = new List<System.Numerics.Vector2>();
        var query = EntityQueryEnumerator<FingerprintComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (uid == user || comp.Fingerprint is not { } print || !forensics.Fingerprints.Contains(print))
                continue;

            var position = _transform.GetMapCoordinates(uid);
            if (position.InRange(origin, ent.Comp.Range))
                trails.Add(position.Position - origin.Position);
        }

        return trails.Count == 0 ? null : _random.Pick(trails);
    }
}
