using System.Linq;
using Content.Shared._Polonium.Body;
using Content.Shared._Shitmed.Body;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Components;
using Content.Shared.Body;
using Content.Shared.FixedPoint;

namespace Content.Server._Polonium.Body;

/// <summary>
/// Regenerative stasis heals the changeling's body as well as its damage: wounds close, bleeding stops, bones mend,
/// missing organs and limbs grow back, dead organs come back to life and failures end.
/// </summary>
public sealed partial class ChangelingOrganRegenerationSystem : EntitySystem
{
    [Dependency] private BodyDebugSystem _bodyDebug = default!;
    [Dependency] private BodyRejuvenateSystem _bodyRejuvenate = default!;
    [Dependency] private CirculationSystem _circulation = default!;
    [Dependency] private OrganFailureSystem _failure = default!;
    [Dependency] private OrganHealingSystem _healing = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BodyComponent, RegenerativeStasisExitEvent>(OnStasisExit);
    }

    private void OnStasisExit(Entity<BodyComponent> ent, ref RegenerativeStasisExitEvent args)
    {
        // First, so organs it grows back also go through the revival and healing below.
        _bodyRejuvenate.HealBody(ent);

        foreach (var organ in ent.Comp.Organs?.ContainedEntities.ToList() ?? [])
        {
            if (HasComp<DeadOrganComponent>(organ))
            {
                _bodyDebug.TryReviveOrgan(ent, organ);
                continue;
            }

            if (TryComp<OrganIntegrityComponent>(organ, out var integrity))
            {
                var damage = integrity.IntegrityModifiers.Values.Where(v => v > FixedPoint2.Zero).Sum(v => v.Float());
                _healing.HealOrgan((organ, integrity), FixedPoint2.New(damage));
            }

            if (TryComp<OrganFailureComponent>(organ, out var failure))
                _failure.SetStage((organ, failure), 0);
        }

        _circulation.Refresh(ent);
    }
}
