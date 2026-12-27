using Content.Server._Polonium.Genetics.Mutations;
using Content.Shared.EntityEffects;
using Content.Shared.IdentityManagement;
using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Popups;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class EffectSymptomSystem : EntitySystem
{
    [Dependency] private SharedEntityEffectsSystem _effects = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    [SubscribeLocalEvent]
    private void OnSymptom(Entity<EffectSymptomComponent> ent, ref MutationSymptomEvent args)
    {
        var target = args.Target;
        var you = ent.Comp.Popup is { } popup ? Loc.GetString(popup) : null;
        if (ent.Comp.OthersPopup is { } others)
            _popup.PopupEntity(you, Loc.GetString(others, ("target", Identity.Entity(target, EntityManager))), target, target, PopupType.MediumCaution);
        else if (you != null)
            _popup.PopupEntity(you, target, target, PopupType.MediumCaution);

        _effects.ApplyEffects(target, ent.Comp.Effects);
    }
}
