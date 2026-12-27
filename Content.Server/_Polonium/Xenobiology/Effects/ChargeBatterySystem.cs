using Content.Shared._Polonium.Xenobiology.Effects;
using Content.Shared.EntityEffects;
using Content.Shared.Power.Components;
using Content.Shared.Power.EntitySystems;

namespace Content.Server._Polonium.Xenobiology.Effects;

public sealed partial class ChargeBatterySystem : EntityEffectSystem<TransformComponent, ChargeBattery>
{
    [Dependency] private CarriedItemsSystem _carried = default!;
    [Dependency] private SharedBatterySystem _battery = default!;

    protected override void Effect(Entity<TransformComponent> entity, ref EntityEffectEvent<ChargeBattery> args)
    {
        if (TryCharge(entity, args.Effect.Fraction))
            return;

        foreach (var item in _carried.GetCarried(entity))
        {
            if (TryCharge(item, args.Effect.Fraction))
                return;
        }
    }

    private bool TryCharge(EntityUid uid, float fraction)
    {
        if (!TryComp<BatteryComponent>(uid, out var battery) || _battery.IsFull((uid, battery)))
            return false;

        _battery.ChangeCharge((uid, battery), battery.MaxCharge * fraction);
        return true;
    }
}
