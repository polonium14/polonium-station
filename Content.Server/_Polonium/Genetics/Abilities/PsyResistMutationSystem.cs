using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Popups;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class PsyResistMutationSystem : EntitySystem
{
    [Dependency] private EntityQuery<MutationComponent> _query = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    [SubscribeLocalEvent]
    private void OnMentalMutation(Entity<PsyResistMutationComponent> ent, ref MentalMutationAttemptEvent args)
    {
        args.Cancelled = true;
        if (_query.CompOrNull(ent)?.Target is { } target)
            _popup.PopupEntity(Loc.GetString("mutation-psy-resist-blocked"), target, target, PopupType.Medium);
    }
}
