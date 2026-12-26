using Content.Server.Popups;
using Content.Server.Power.Components;
using Content.Server.Station.Systems;
using Content.Shared.Examine;
using Content.Shared.Popups;
using Content.Shared.Station.Components;
using Robust.Shared.Audio.Systems;

namespace Content.Server._Polonium.Infiltrator;

/// <summary>
/// Collects energy for the objective of an infiltration team.
/// </summary>
public sealed partial class InfiltratorPowerSinkSystem : EntitySystem
{
    [Dependency] private InfiltratorObjectiveSystem _objectives = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private ServerStationSystem _station = default!;
    [Dependency] private SharedAudioSystem _audio = default!;

    private const float Megajoule = 1_000_000f;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<InfiltratorPowerSinkComponent, ExaminedEvent>(OnExamined);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<InfiltratorPowerSinkComponent, PowerConsumerComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var sink, out var consumer, out var xform))
        {
            var active = xform.Anchored && !sink.Finished && IsOnStation(uid, xform);
            var draw = active ? sink.DrawRate : 0f;
            if (!consumer.DrawRate.Equals(draw))
                consumer.DrawRate = draw;

            if (!active || consumer.ReceivedPower <= 0f || _objectives.AddEnergy(uid, consumer.ReceivedPower * frameTime))
                continue;

            sink.Finished = true;
            consumer.DrawRate = 0f;
            _audio.PlayPvs(sink.FinishSound, uid);
            _popup.PopupEntity(Loc.GetString("infiltrator-power-sink-finished"), uid, PopupType.Medium);
        }
    }

    private void OnExamined(Entity<InfiltratorPowerSinkComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        if (ent.Comp.Finished || !_objectives.TryGetEnergy(ent, out var drained, out var needed))
        {
            args.PushMarkup(Loc.GetString("infiltrator-power-sink-examine-finished"));
            return;
        }

        args.PushMarkup(Loc.GetString("infiltrator-power-sink-examine", ("drained", (int) (drained / Megajoule)), ("needed", (int) (needed / Megajoule))));
        if (!IsOnStation(ent, Transform(ent)))
            args.PushMarkup(Loc.GetString("infiltrator-power-sink-examine-off-station"));
    }

    /// <summary>
    /// The energy has to be stolen from the crew, the generators of the base and the cruiser do not count.
    /// </summary>
    private bool IsOnStation(EntityUid uid, TransformComponent xform)
    {
        return HasComp<StationEventEligibleComponent>(_station.GetOwningStation(uid, xform));
    }
}
