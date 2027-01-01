// SPDX-FileCopyrightText: 2025 beck <163376292+widgetbeck@users.noreply.github.com>
// SPDX-FileCopyrightText: 2026 Damian Zieliński <zientasek.pl@gmail.com>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server._Polonium.Replicator; // POLONIUM
using Content.Shared._Impstation.Replicator;
using Content.Shared._Impstation.SpawnedFromTracker;
using Content.Shared.Ghost;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Mind.Components;
using Robust.Shared.Map;

namespace Content.Server._Impstation.Replicator;

public sealed partial class ReplicatorSystem : SharedReplicatorSystem
{
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private ReplicatorHiveSystem _hive = default!; // POLONIUM
    [Dependency] private ReplicatorQueenSystem _queen = default!; // POLONIUM

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ReplicatorComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<ReplicatorComponent, MindAddedMessage>(OnMindAdded);
        SubscribeLocalEvent<ReplicatorComponent, GhostRoleSpawnerUsedEvent>(OnGhostRoleSpawnerUsed);
        SubscribeLocalEvent<ReplicatorComponent, ReplicatorSpawnNestActionEvent>(OnSpawnNestAction);
    }

    private void OnMapInit(Entity<ReplicatorComponent> ent, ref MapInitEvent args)
    {
        if (ent.Comp.StunRayProto is not { } stunRayProto)
            return;

        var stunRay = SpawnAttachedTo(stunRayProto, Transform(ent).Coordinates);
        _hands.TryPickup(ent, stunRay, ent.Comp.StunRayHandId, checkActionBlocker: false);
    }

    private void OnMindAdded(Entity<ReplicatorComponent> ent, ref MindAddedMessage args)
    {
        _queen.RefreshNestAction(ent); // POLONIUM
    }

    private void OnGhostRoleSpawnerUsed(Entity<ReplicatorComponent> ent, ref GhostRoleSpawnerUsedEvent args)
    {
        if (!TryComp<SpawnedFromTrackerComponent>(args.Spawner, out var tracker)
            || !TryComp<ReplicatorNestComponent>(tracker.SpawnedFrom, out var nest))
            return;

        nest.UnclaimedSpawners.Remove(args.Spawner);
        _hive.JoinHive(ent.AsNullable(), (tracker.SpawnedFrom, nest)); // POLONIUM
    }

    private void OnSpawnNestAction(Entity<ReplicatorComponent> ent, ref ReplicatorSpawnNestActionEvent args)
    {
        if (args.Handled)
            return;

        var xform = Transform(ent);
        if (!xform.Coordinates.IsValid(EntityManager) || xform.MapID == MapId.Nullspace)
            return;

        args.Handled = true;

        var nest = SpawnAttachedTo(ent.Comp.Nest, xform.Coordinates);
        _hive.JoinHive(ent.AsNullable(), nest); // POLONIUM

        foreach (var related in ent.Comp.RelatedReplicators)
        {
            _hive.JoinHive(related, nest); // POLONIUM
        }

        ent.Comp.RelatedReplicators.Clear();
        ent.Comp.NestAction = null; // POLONIUM
        QueueDel(args.Action);
    }
}
