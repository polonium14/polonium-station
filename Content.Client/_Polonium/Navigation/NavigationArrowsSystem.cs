using System.Numerics;
using Content.Client.Alerts;
using Content.Shared._Polonium.Navigation;
using Content.Shared.Station.Components;
using Content.Shared.Station.Systems;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Map.Components;

namespace Content.Client._Polonium.Navigation;

/// <summary>
/// Points the arrows of <see cref="NavigationAlertComponent"/>.
/// Grids are always sent to every client, so this needs no positions from the server.
/// </summary>
public sealed partial class NavigationArrowsSystem : EntitySystem
{
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private const int Directions = 16;

    private static readonly ArrowStates StationStates = new("station");
    private static readonly ArrowStates ShuttleStates = new("shuttle");

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<NavigationAlertComponent, UpdateAlertSpriteEvent>(OnUpdateAlertSprite);
    }

    private void OnUpdateAlertSprite(Entity<NavigationAlertComponent> ent, ref UpdateAlertSpriteEvent args)
    {
        if (args.Alert.ID != ent.Comp.Alert)
            return;

        var xform = Transform(ent);
        var station = new ClosestGrid();
        var shuttle = new ClosestGrid();

        var stations = EntityQueryEnumerator<StationDataComponent>();
        while (stations.MoveNext(out var uid, out var data))
        {
            if (_station.GetLargestGrid((uid, data)) is { } grid)
                CompareGrid((ent, xform), grid, ref station);
        }

        var shuttles = EntityQueryEnumerator<MiningShuttleComponent>();
        while (shuttles.MoveNext(out var uid, out _))
        {
            CompareGrid((ent, xform), uid, ref shuttle);
        }

        var sprite = args.SpriteViewEnt.AsNullable();
        _sprite.LayerSetRsiState(sprite, NavigationAlertLayers.Station, GetState(xform, station, StationStates));
        _sprite.LayerSetRsiState(sprite, NavigationAlertLayers.Shuttle, GetState(xform, shuttle, ShuttleStates));
    }

    private void CompareGrid(Entity<TransformComponent> viewer, EntityUid uid, ref ClosestGrid closest)
    {
        if (!TryComp<MapGridComponent>(uid, out var grid))
            return;

        var xform = Transform(uid);
        if (xform.MapID != viewer.Comp.MapID)
            return;

        var center = Vector2.Transform(grid.LocalAABB.Center, _transform.GetWorldMatrix(xform));
        var offset = center - _transform.GetWorldPosition(viewer.Comp);

        if (closest.Grid != null && offset.LengthSquared() >= closest.Offset.LengthSquared())
            return;

        closest = new ClosestGrid(uid, offset);
    }

    private RSI.StateId GetState(TransformComponent viewer, ClosestGrid target, ArrowStates states)
    {
        if (target.Grid == null)
            return states.Lost;

        if (target.Grid == viewer.GridUid)
            return states.Here;

        var angle = (target.Offset.ToWorldAngle() + _eye.CurrentEye.Rotation).Reduced().FlipPositive();
        var step = (int) Math.Round(angle.Theta / Math.Tau * Directions) % Directions;
        return states.Arrows[step];
    }

    private readonly record struct ClosestGrid(EntityUid? Grid, Vector2 Offset);

    private sealed class ArrowStates
    {
        // Arrow 0 points down, every next one is turned counterclockwise.
        public readonly RSI.StateId[] Arrows = new RSI.StateId[Directions];
        public readonly RSI.StateId Here;
        public readonly RSI.StateId Lost;

        public ArrowStates(string prefix)
        {
            for (var i = 0; i < Directions; i++)
            {
                Arrows[i] = $"{prefix}{i}";
            }

            Here = $"{prefix}-here";
            Lost = $"{prefix}-lost";
        }
    }
}

public enum NavigationAlertLayers : byte
{
    Station,
    Shuttle,
}
