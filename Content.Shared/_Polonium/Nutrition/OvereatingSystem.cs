using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.EntityEffects.Effects.Body;
using Content.Shared.IdentityManagement;
using Content.Shared.Medical;
using Content.Shared.Mobs.Systems;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Nutrition.Prototypes;
using Content.Shared.Popups;
using Content.Shared.Rejuvenate;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared._Polonium.Nutrition;

/// <summary>
/// Handles <see cref="OvereatingComponent"/>.
/// </summary>
public sealed partial class OvereatingSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SatiationSystem _satiation = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private VomitSystem _vomit = default!;

    // Threshold keys mark the top of their range, so being above one means being in the next stage.
    private static readonly SatiationValue OverfedThreshold = "Overfed";
    private static readonly SatiationValue OvereatenThreshold = "Overeaten";

    [SubscribeLocalEvent]
    private void OnSatiationUpdate(Entity<OvereatingComponent> ent, ref SatiationUpdateEvent args)
    {
        // Vomiting is not predicted.
        if (_net.IsClient ||
            args.Type != SatiationSystem.Hunger ||
            !TryComp<SatiationComponent>(ent, out var satiation))
            return;

        Entity<SatiationComponent> eater = (ent, satiation);
        if (_satiation.GetValueOrNull(eater, SatiationSystem.Hunger) >=
            _satiation.GetMaximumValue(eater, SatiationSystem.Hunger))
        {
            VomitFromOvereating(ent, eater);
            return;
        }

        var stage = GetStage(eater);
        if (stage > ent.Comp.Stage)
        {
            var message = stage == OvereatingStage.Overstuffed
                ? "overeating-popup-overstuffed"
                : "overeating-popup-overeaten";
            _popup.PopupEntity(Loc.GetString(message), ent, ent, PopupType.MediumCaution);
        }

        ent.Comp.Stage = stage;
    }

    [SubscribeLocalEvent]
    private void OnConsumeAttempt(Entity<OvereatingComponent> ent, ref ConsumeAttemptEvent args)
    {
        if (args.Cancelled ||
            _timing.CurTime >= ent.Comp.RefusesFoodUntil ||
            !IsNutritious(args.Solution))
            return;

        args.Cancelled = true;

        var message = args.User == ent.Owner
            ? Loc.GetString("overeating-popup-refuse")
            : Loc.GetString("overeating-popup-refuse-other", ("target", Identity.Entity(ent, EntityManager)));
        _popup.PopupEntity(message, ent, args.User);
    }

    [SubscribeLocalEvent]
    private void OnRejuvenate(Entity<OvereatingComponent> ent, ref RejuvenateEvent args)
    {
        ent.Comp.RefusesFoodUntil = TimeSpan.Zero;
        Dirty(ent);
    }

    private void VomitFromOvereating(Entity<OvereatingComponent> ent, Entity<SatiationComponent> eater)
    {
        if (_mobState.IsDead(ent))
            return;

        // Changing hunger below raises further satiation updates, which must not warn about this stage again.
        ent.Comp.Stage = OvereatingStage.Overstuffed;
        ent.Comp.RefusesFoodUntil = _timing.CurTime + ent.Comp.RefusalDuration;
        Dirty(ent);

        _vomit.Vomit(ent);
        _satiation.SetValue(eater, SatiationSystem.Hunger, OvereatenThreshold);
        _popup.PopupEntity(Loc.GetString("overeating-popup-vomit"), ent, ent, PopupType.LargeCaution);
    }

    private OvereatingStage GetStage(Entity<SatiationComponent> eater)
    {
        if (_satiation.IsValueInRange(eater, SatiationSystem.Hunger, above: OvereatenThreshold))
            return OvereatingStage.Overstuffed;

        return _satiation.IsValueInRange(eater, SatiationSystem.Hunger, above: OverfedThreshold)
            ? OvereatingStage.Overeaten
            : OvereatingStage.None;
    }

    /// <summary>
    /// Whether anything in the solution can satiate hunger. Ignores effect conditions, just like
    /// <see cref="IngestionSystem.TotalNutrition(Entity{EdibleComponent?})"/>.
    /// </summary>
    private bool IsNutritious(Solution solution)
    {
        foreach (var (reagent, _) in solution.Contents)
        {
            if (!ProtoMan.TryIndex<ReagentPrototype>(reagent.Prototype, out var proto) || proto.Metabolisms == null)
                continue;

            foreach (var entry in proto.Metabolisms.Metabolisms.Values)
            {
                foreach (var effect in entry.Effects)
                {
                    if (effect is Satiate { Factor: > 0 } satiate && satiate.SatiationType == SatiationSystem.Hunger)
                        return true;
                }
            }
        }

        return false;
    }
}
