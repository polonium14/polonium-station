// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Popups;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class InjectChemicalsMutationSystem : EntitySystem
{
    [Dependency] private BloodstreamSystem _bloodstream = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<InjectChemicalsMutationComponent, MutationComponent>();
        while (query.MoveNext(out _, out var comp, out var mutation))
        {
            if (comp.NextComedown is not { } next || now < next)
                continue;

            comp.NextComedown = null;
            if (mutation.Target is { } target)
                Inject(target, comp.ComedownReagents, comp.ComedownPopup);
        }
    }

    [SubscribeLocalEvent]
    private void OnAction(Entity<InjectChemicalsMutationComponent> ent, ref MutationInstantActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        ent.Comp.NextComedown = _timing.CurTime + ent.Comp.ComedownDelay;
        Inject(args.Performer, ent.Comp.Reagents, ent.Comp.Popup);
    }

    private void Inject(EntityUid target, Dictionary<ProtoId<ReagentPrototype>, FixedPoint2> reagents, LocId popup)
    {
        _popup.PopupEntity(Loc.GetString(popup), target, target);
        foreach (var (reagent, quantity) in reagents)
        {
            _bloodstream.TryAddToBloodstream(target, new Solution(reagent, quantity));
        }
    }
}
