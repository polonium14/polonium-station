using Content.Shared.Slippery;
using Content.Shared.StatusEffectNew;
using Content.Shared.StatusEffectNew.Components;

namespace Content.Shared._Polonium.Xenobiology.Crossbreeds;

public sealed partial class NoSlipStatusEffectSystem : EntitySystem
{
    [Dependency] private StatusEffectsSystem _status = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<StatusEffectContainerComponent, SlipAttemptEvent>(OnSlipAttempt);
    }

    private void OnSlipAttempt(Entity<StatusEffectContainerComponent> ent, ref SlipAttemptEvent args)
    {
        if (_status.HasEffectComp<NoSlipStatusEffectComponent>(ent))
            args.NoSlip = true;
    }
}
