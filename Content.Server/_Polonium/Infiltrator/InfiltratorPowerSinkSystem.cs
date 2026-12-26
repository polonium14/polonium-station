using Content.Server.Popups;
using Content.Server.Power.Components;
using Content.Shared.Examine;
using Content.Shared.Popups;
using Robust.Shared.Audio.Systems;

namespace Content.Server._Polonium.Infiltrator;

/// <summary>
/// Collects energy for the objective of an infiltration team.
/// </summary>
public sealed partial class InfiltratorPowerSinkSystem : EntitySystem
{
    [Dependency] private InfiltratorObjectiveSystem _objectives = default!;
    [Dependency] private PopupSystem _popup = default!;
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
            var active = xform.Anchored && !sink.Finished;
            var draw = active ? sink.DrawRate : 0f;
            if (!consumer.DrawRate.Equals(draw))
                consumer.DrawRate = draw;

            if (!active || consumer.ReceivedPower <= 0f || _objectives.AddEnergy(consumer.ReceivedPower * frameTime))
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

        args.PushMarkup(ent.Comp.Finished || !_objectives.TryGetEnergy(out var drained, out var needed)
            ? Loc.GetString("infiltrator-power-sink-examine-finished")
            : Loc.GetString("infiltrator-power-sink-examine", ("drained", (int) (drained / Megajoule)), ("needed", (int) (needed / Megajoule))));
    }
}
