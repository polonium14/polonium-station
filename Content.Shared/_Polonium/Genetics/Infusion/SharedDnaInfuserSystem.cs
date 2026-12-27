using Content.Shared.Body;
using Content.Shared.DragDrop;
using Content.Shared.Examine;
using Content.Shared.Humanoid;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs.Systems;
using System.Diagnostics.CodeAnalysis;
using Robust.Shared.Containers;

namespace Content.Shared._Polonium.Genetics.Infusion;

/// <summary>
/// The parts of the infuser that the client needs to show what can be put inside.
/// </summary>
public abstract partial class SharedDnaInfuserSystem : EntitySystem
{
    [Dependency] protected SharedContainerSystem Container = default!;
    [Dependency] private EntityQuery<BodyComponent> _bodyQuery = default!;
    [Dependency] private EntityQuery<HumanoidProfileComponent> _humanoidQuery = default!;
    [Dependency] private EntityQuery<MindContainerComponent> _mindQuery = default!;
    [Dependency] private MobStateSystem _mob = default!;

    [SubscribeLocalEvent]
    private void OnInit(Entity<DnaInfuserComponent> ent, ref ComponentInit args)
    {
        Container.EnsureContainer<ContainerSlot>(ent, ent.Comp.OccupantContainer);
        Container.EnsureContainer<ContainerSlot>(ent, ent.Comp.SourceContainer);
    }

    [SubscribeLocalEvent]
    private void OnCanDropTarget(Entity<DnaInfuserComponent> ent, ref CanDropTargetEvent args)
    {
        args.Handled = true;
        args.CanDrop |= TryGetSlot(ent, args.Dragged, out _);
    }

    [SubscribeLocalEvent]
    private void OnExamined(Entity<DnaInfuserComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString("dna-infuser-examine-tier", ("tier", ent.Comp.Tier), ("max", ent.Comp.MaxTier)));
        if (!args.IsInDetailsRange)
            return;

        args.PushMarkup(GetContained(ent, ent.Comp.SourceContainer) is { } source
            ? Loc.GetString("dna-infuser-examine-source", ("source", source))
            : Loc.GetString("dna-infuser-examine-no-source"));
    }

    protected EntityUid? GetContained(EntityUid uid, string id)
    {
        return Container.TryGetContainer(uid, id, out var container) && container is ContainerSlot slot
            ? slot.ContainedEntity
            : null;
    }

    /// <summary>
    /// Gets the container that a mob can be put into: people are infused and dead animals are used as the source of DNA.
    /// </summary>
    protected bool TryGetSlot(Entity<DnaInfuserComponent> ent, EntityUid mob, [NotNullWhen(true)] out ContainerSlot? slot)
    {
        slot = null;
        if (ent.Comp.EndTime != null || !_bodyQuery.HasComp(mob) && !_mob.IsDead(mob))
            return false;

        string id;
        if (_humanoidQuery.HasComp(mob))
            id = ent.Comp.OccupantContainer;
        // somebody could still come back to a body with a mind, so it can't be destroyed
        else if (_mob.IsDead(mob) && _mindQuery.CompOrNull(mob)?.HasMind != true)
            id = ent.Comp.SourceContainer;
        else
            return false;

        if (!Container.TryGetContainer(ent, id, out var container) || container is not ContainerSlot found || found.ContainedEntity != null)
            return false;

        slot = found;
        return true;
    }
}
