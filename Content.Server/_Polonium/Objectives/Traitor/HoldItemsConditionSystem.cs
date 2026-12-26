using Content.Server.Objectives.Systems;
using Content.Shared.Atmos.Components;
using Content.Shared.Body;
using Content.Shared.Interaction;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Objectives.Components;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Whitelist;
using Robust.Shared.Containers;

namespace Content.Server._Polonium.Objectives.Traitor;

/// <summary>
/// Handles objectives about having things, and lists what a mob carries for other objectives.
/// </summary>
public sealed partial class HoldItemsConditionSystem : EntitySystem
{
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private NumberObjectiveSystem _number = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private EntityQuery<ContainerManagerComponent> _containerQuery = default!;
    [Dependency] private EntityQuery<MindContainerComponent> _mindContainerQuery = default!;

    private readonly HashSet<EntityUid> _found = new();
    private readonly HashSet<EntityUid> _nearby = new();
    private readonly Stack<EntityUid> _stack = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HoldItemsConditionComponent, ObjectiveGetProgressEvent>(OnGetProgress);
        SubscribeLocalEvent<HoldStationAiConditionComponent, ObjectiveGetProgressEvent>(OnGetAiProgress);
    }

    private void OnGetProgress(Entity<HoldItemsConditionComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        _found.Clear();
        if (ent.Comp.InStealArea)
            GetEntitiesInStealAreas(args.MindId, _found);
        else if (args.Mind.OwnedEntity is { } body)
            GetHeldEntities(body, _found);

        var count = 0;
        foreach (var uid in _found)
        {
            if (Matches(uid, ent.Comp))
                count++;
        }

        args.Progress = Math.Clamp(count / (float) Math.Max(1, _number.GetTarget(ent)), 0f, 1f);
    }

    private void OnGetAiProgress(Entity<HoldStationAiConditionComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        args.Progress = 0f;
        if (args.Mind.OwnedEntity is not { } body)
            return;

        _found.Clear();
        GetHeldEntities(body, _found);
        foreach (var uid in _found)
        {
            // the AI itself only has StationAiHeldComponent while it is in its core
            if (!TryComp<StationAiHolderComponent>(uid, out var holder)
                || holder.Slot.Item is not { } ai
                || !_mind.TryGetMind(ai, out _, out var mind)
                || _mind.IsCharacterDeadIc(mind))
                continue;

            args.Progress = 1f;
            return;
        }
    }

    private bool Matches(EntityUid uid, HoldItemsConditionComponent comp)
    {
        if (_whitelist.IsWhitelistFail(comp.Whitelist, uid) || _whitelist.IsWhitelistPass(comp.Blacklist, uid))
            return false;

        if (comp.OrganCategories.Count > 0
            && (!TryComp<OrganComponent>(uid, out var organ)
                || organ.Category is not { } category
                || !comp.OrganCategories.Contains(category)))
            return false;

        if (comp.TankGas is { } gas
            && (!TryComp<GasTankComponent>(uid, out var tank) || tank.Air.GetMoles(gas) < comp.MinMoles))
            return false;

        return !comp.RequireDead || _mobState.IsDead(uid);
    }

    /// <summary>
    /// Adds everything the mob carries, including contents of bags, to the set. Its own organs don't count.
    /// </summary>
    public void GetHeldEntities(EntityUid holder, HashSet<EntityUid> results)
    {
        if (!_containerQuery.TryComp(holder, out var manager))
            return;

        foreach (var (id, container) in manager.Containers)
        {
            if (id == BodyComponent.ContainerID)
                continue;

            foreach (var contained in container.ContainedEntities)
            {
                _stack.Push(contained);
            }
        }

        AddStackContents(results);
    }

    private void GetEntitiesInStealAreas(EntityUid mindId, HashSet<EntityUid> results)
    {
        var query = EntityQueryEnumerator<StealAreaComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var area, out var xform))
        {
            if (!area.Owners.Contains(mindId))
                continue;

            _nearby.Clear();
            _lookup.GetEntitiesInRange(xform.Coordinates, area.Range, _nearby, LookupFlags.Uncontained);
            foreach (var near in _nearby)
            {
                if (near == uid || !_interaction.InRangeUnobstructed(uid, near, area.Range))
                    continue;

                results.Add(near);
                // what a player carries is theirs, not part of the hoard
                if (!_mindContainerQuery.TryComp(near, out var mindContainer) || !mindContainer.HasMind)
                    PushContents(near);
            }
        }

        AddStackContents(results);
    }

    private void AddStackContents(HashSet<EntityUid> results)
    {
        while (_stack.TryPop(out var uid))
        {
            if (results.Add(uid))
                PushContents(uid);
        }
    }

    private void PushContents(EntityUid uid)
    {
        if (!_containerQuery.TryComp(uid, out var manager))
            return;

        foreach (var container in manager.Containers.Values)
        {
            foreach (var contained in container.ContainedEntities)
            {
                _stack.Push(contained);
            }
        }
    }
}
