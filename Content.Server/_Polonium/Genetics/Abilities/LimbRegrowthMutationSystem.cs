using Content.Server._Polonium.Genetics.Mutations;
using Content.Shared.Body;
using Content.Shared.IdentityManagement;
using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Popups;
using Content.Shared._Shitmed.Body;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class LimbRegrowthMutationSystem : EntitySystem
{
    [Dependency] private BodyRejuvenateSystem _rejuvenate = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    [SubscribeLocalEvent]
    private void OnSymptom(Entity<LimbRegrowthMutationComponent> ent, ref MutationSymptomEvent args)
    {
        var target = args.Target;
        if (!TryComp<BodyComponent>(target, out var body))
            return;

        foreach (var category in ent.Comp.Limbs)
        {
            if (_rejuvenate.TryRespawnOrgan((target, body), category) is not { } limb)
                continue;

            var others = Loc.GetString("mutation-limb-regrowth-others", ("target", Identity.Entity(target, EntityManager)), ("limb", limb));
            _popup.PopupEntity(Loc.GetString("mutation-limb-regrowth-you", ("limb", limb)), others, target, target, PopupType.Medium);
            return;
        }
    }
}
