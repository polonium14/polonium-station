using Content.Shared._Polonium.Meme;
using Content.Shared.Bed.Sleep;
using Content.Shared.Body.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Database;
using Content.Shared.EntityEffects;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Meme;

public sealed partial class MemeSystem
{
    [Dependency] private SharedSolutionContainerSystem _solution = default!;

    private static readonly ProtoId<ReagentPrototype> Medicine = "Haloperidol";
    private static readonly EntProtoId Drowsiness = "StatusEffectDrowsiness";

    private void InitializeMedicine()
    {
        SubscribeLocalEvent<MemeTraceComponent, SleepStateChangedEvent>(OnDozed);
    }

    private bool IsMedicated(EntityUid uid)
    {
        return TryComp<BloodstreamComponent>(uid, out var blood)
               && _solution.TryGetSolution(uid, blood.BloodSolutionName, out _, out var solution)
               && solution.GetTotalPrototypeQuantity(Medicine) > FixedPoint2.Zero;
    }

    /// <summary>
    /// The doses add up while the person stays drowsy from them. They burn the anomaly's attention, and it can't stay without any.
    /// </summary>
    public void Treat(Entity<MemeTraceComponent> ent, float dose)
    {
        if (!TryComp<MemeComponent>(ent.Comp.Meme, out var comp))
            return;

        Entity<MemeComponent> meme = (ent.Comp.Meme, comp);
        if (ent.Comp.Dose <= 0f)
            ent.Comp.Suspect = IsInfected(ent, comp);

        ent.Comp.Dose += dose;

        var needed = ent.Comp.Depth == MemeDepth.Deep ? comp.DeepCureDose : comp.LightCureDose;
        if (ent.Comp.Growth > 0f && ent.Comp.Dose >= needed)
        {
            _adminLog.Add(LogType.Mind, LogImpact.Medium, $"{ToPrettyString(ent):target} was cured of the trace of {ToPrettyString(meme):meme}");
            Cure(ent);
        }

        if (comp.Host != ent.Owner)
            return;

        AddAttention(meme, -dose * comp.BurnPerUnit);
        if (comp.Attention <= 0f && ent.Comp.Dose >= comp.ExpelDose)
            Expel(meme);
    }

    private void OnDozed(Entity<MemeTraceComponent> ent, ref SleepStateChangedEvent args)
    {
        if (!args.FellAsleep || ent.Comp.Dose <= 0f || !TryComp<MemeComponent>(ent.Comp.Meme, out var comp))
            return;

        // A small trace is gone before the first nap, but the test has to show that it was there.
        if (!ent.Comp.Suspect && !IsInfected(ent, comp))
            return;

        ent.Comp.Suspect = false;
        Mutter((ent.Comp.Meme, comp), ent);
    }

    private static bool IsInfected(Entity<MemeTraceComponent> ent, MemeComponent meme)
    {
        return ent.Comp.Depth != MemeDepth.None || meme.Host == ent.Owner;
    }

    private void UpdateTreatment()
    {
        var query = EntityQueryEnumerator<MemeTraceComponent>();
        while (query.MoveNext(out var uid, out var trace))
        {
            if (trace.Dose <= 0f || _status.HasStatusEffect(uid, Drowsiness) || IsMedicated(uid))
                continue;

            trace.Dose = 0f;
            if (trace.Growth <= 0f && !HasComp<MemeHostComponent>(uid))
                RemCompDeferred<MemeTraceComponent>(uid);
        }
    }
}

/// <inheritdoc cref="TreatMeme"/>
public sealed partial class TreatMemeEffectSystem : EntityEffectSystem<MemeTraceComponent, TreatMeme>
{
    [Dependency] private MemeSystem _meme = default!;

    protected override void Effect(Entity<MemeTraceComponent> entity, ref EntityEffectEvent<TreatMeme> args)
    {
        _meme.Treat(entity, args.Effect.Dose * args.Scale);
    }
}
