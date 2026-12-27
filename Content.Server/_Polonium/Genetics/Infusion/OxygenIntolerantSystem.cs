using Content.Server.Atmos.EntitySystems;
using Content.Server.Body.Components;
using Content.Server.Body.Systems;
using Content.Shared.Atmos;
using Content.Shared.Damage.Systems;

namespace Content.Server._Polonium.Genetics.Infusion;

public sealed partial class OxygenIntolerantSystem : EntitySystem
{
    [Dependency] private AtmosphereSystem _atmos = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private RespiratorSystem _respirator = default!;

    // there is nothing to inhale outside of grids, but these lungs don't need anything
    [SubscribeLocalEvent(after: [typeof(InternalsSystem)])]
    private void OnInhaleLocation(Entity<OxygenIntolerantComponent> ent, ref InhaleLocationEvent args)
    {
        args.Gas ??= _atmos.GetContainingMixture(ent.Owner, excite: true) ?? new GasMixture(args.Respirator.BreathVolume);
    }

    [SubscribeLocalEvent]
    private void OnInhaled(Entity<OxygenIntolerantComponent> ent, ref InhaledGasEvent args)
    {
        var gas = args.Gas;
        var pressure = gas.TotalMoles > 0f
            ? gas.Pressure * gas.GetMoles(Gas.Oxygen) / gas.TotalMoles
            : 0f;

        if (ent.Comp.MaxPressure is not { } max || pressure <= max)
            _respirator.UpdateSaturation(ent, ent.Comp.Saturation);
        else
            _damageable.ChangeDamage(ent.Owner, ent.Comp.Damage, interruptsDoAfters: false);
    }
}
