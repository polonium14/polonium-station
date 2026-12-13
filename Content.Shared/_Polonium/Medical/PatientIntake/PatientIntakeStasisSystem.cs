using Content.Shared.Body.Events;
using Content.Shared.Examine;
using Content.Shared.Metabolism;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared._Polonium.Medical.PatientIntake;

public sealed partial class PatientIntakeStasisSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private MetabolizerSystem _metabolizer = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PatientIntakeStasisComponent, GetMetabolicMultiplierEvent>(OnGetMultiplier);
        SubscribeLocalEvent<PatientIntakeStasisComponent, ExaminedEvent>(OnExamined);
    }

    /// <summary>
    /// Puts the patient in stasis for the given time.
    /// </summary>
    public void Start(EntityUid patient, TimeSpan duration, float multiplier)
    {
        var comp = EnsureComp<PatientIntakeStasisComponent>(patient);
        comp.End = _timing.CurTime + duration;
        comp.Multiplier = multiplier;
        Dirty(patient, comp);
        _metabolizer.UpdateMetabolicMultiplier(patient);
    }

    private void OnGetMultiplier(Entity<PatientIntakeStasisComponent> ent, ref GetMetabolicMultiplierEvent args)
    {
        if (_timing.CurTime < ent.Comp.End)
            args.Multiplier *= ent.Comp.Multiplier;
    }

    private void OnExamined(Entity<PatientIntakeStasisComponent> ent, ref ExaminedEvent args)
    {
        var seconds = (int) Math.Ceiling((ent.Comp.End - _timing.CurTime).TotalSeconds);
        if (seconds > 0)
            args.PushMarkup(Loc.GetString("patient-intake-examine-stasis", ("seconds", seconds)));
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // The server ends the stasis; the client gets the removal and the new multiplier.
        if (_net.IsClient)
            return;

        var query = EntityQueryEnumerator<PatientIntakeStasisComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (_timing.CurTime < comp.End)
                continue;

            // Past End the multiplier no longer counts, so the update already sees it gone.
            _metabolizer.UpdateMetabolicMultiplier(uid);
            RemCompDeferred(uid, comp);
        }
    }
}
