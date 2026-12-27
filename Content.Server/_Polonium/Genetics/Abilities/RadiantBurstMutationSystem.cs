using Content.Shared.Flash;
using Content.Shared._Polonium.Genetics.Mutations;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class RadiantBurstMutationSystem : EntitySystem
{
    [Dependency] private SharedFlashSystem _flash = default!;

    /// <summary>
    /// The user closes their eyes, so only the people around them are blinded.
    /// </summary>
    private EntityUid? _user;

    [SubscribeLocalEvent]
    private void OnAction(Entity<RadiantBurstMutationComponent> ent, ref MutationInstantActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        _user = args.Performer;
        _flash.FlashArea(args.Performer, args.Performer, ent.Comp.Range, ent.Comp.Duration, displayPopup: true, sound: ent.Comp.Sound);
        _user = null;
    }

    [SubscribeLocalEvent]
    private void OnFlashAttempt(Entity<MutatableComponent> ent, ref FlashAttemptEvent args)
    {
        if (ent.Owner == _user)
            args.Cancelled = true;
    }
}
