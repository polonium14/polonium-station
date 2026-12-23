using Content.Shared._Polonium.Radar;
using Content.Shared.Examine;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Labels.Components;
using Content.Shared.Shuttles.BUIStates;
using Content.Shared.Shuttles.Components;
using Robust.Server.GameObjects;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Radar;

public sealed partial class RadarTrackerSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ItemToggleSystem _toggle = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);

    private TimeSpan _nextUpdate;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RadarTrackerComponent, ExaminedEvent>(OnExamined);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + UpdateInterval;

        var radars = EntityQueryEnumerator<ActiveUserInterfaceComponent, RadarConsoleComponent>();
        while (radars.MoveNext(out var uid, out _, out var radar))
        {
            if (!_ui.IsUiOpen(uid, RadarConsoleUiKey.Key))
                continue;

            var message = new RadarTrackersMessage(GetTrackersInRange(uid, radar.MaxRange));
            _ui.ServerSendUiMessage(uid, RadarConsoleUiKey.Key, message);
        }
    }

    private void OnExamined(Entity<RadarTrackerComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        args.PushMarkup(_toggle.IsActivated(ent.Owner)
            ? Loc.GetString("radar-tracker-examine-on", ("range", ent.Comp.Range))
            : Loc.GetString("radar-tracker-examine-off"));
    }

    private List<RadarTrackerData> GetTrackersInRange(EntityUid radar, float radarRange)
    {
        var trackers = new List<RadarTrackerData>();
        var radarPosition = _transform.GetMapCoordinates(radar);

        var query = EntityQueryEnumerator<RadarTrackerComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var tracker, out var xform))
        {
            if (!_toggle.IsActivated(uid) || (xform.GridUid ?? xform.MapUid) is not { } parent)
                continue;

            var position = _transform.GetMapCoordinates(uid, xform);
            if (!position.InRange(radarPosition, MathF.Min(tracker.Range, radarRange)))
                continue;

            // Clients may not know the carrier or container, but they know the grid or the map.
            var coordinates = GetNetCoordinates(_transform.ToCoordinates(parent, position));
            trackers.Add(new RadarTrackerData(coordinates, CompOrNull<LabelComponent>(uid)?.CurrentLabel));
        }

        return trackers;
    }
}
