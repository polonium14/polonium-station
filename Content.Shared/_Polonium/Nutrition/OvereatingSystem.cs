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

    /// <summary>
    /// Those who reached the maximum this tick. Hunger usually rises in the middle of digestion, which works on
    /// a copy of the stomach contents, so the stomach can only be emptied after it ends.
    /// </summary>
    private readonly HashSet<EntityUid> _aboutToVomit = new();

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_aboutToVomit.Count == 0)
            return;

        foreach (var uid in _aboutToVomit)
        {
            if (TryComp<OvereatingComponent>(uid, out var overeating) && TryComp<SatiationComponent>(uid, out var satiation))
                VomitFromOvereating((uid, overeating), (uid, satiation));
        }

        _aboutToVomit.Clear();
    }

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
            // Warning about the last stage makes no sense anymore.
            ent.Comp.Stage = OvereatingStage.Overstuffed;
            _aboutToVomit.Add(ent);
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
            !RefusesFood(ent.AsNullable()) ||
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
        _aboutToVomit.Remove(ent);
        ent.Comp.RefusesFoodUntil = TimeSpan.Zero;
        Dirty(ent);
    }

    /// <summary>
    /// Whether the entity can't eat anything nutritious yet after vomiting from overeating.
    /// </summary>
    public bool RefusesFood(Entity<OvereatingComponent?> ent)
    {
        return Resolve(ent, ref ent.Comp, false) && _timing.CurTime < ent.Comp.RefusesFoodUntil;
    }

    private void VomitFromOvereating(Entity<OvereatingComponent> ent, Entity<SatiationComponent> eater)
    {
        if (_mobState.IsDead(ent))
            return;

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
