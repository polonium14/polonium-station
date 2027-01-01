using System.Numerics;
using Content.Shared._Impstation.Replicator;
using Content.Shared._Polonium.Replicator.Colossus;
using Content.Shared.Humanoid;
using Content.Shared.Mind;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Robust.Server.GameStates;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Replicator.Colossus;

/// <summary>
/// Spreads the assimilation wave over a grid, then ends the round.
/// </summary>
public sealed partial class ReplicatorAssimilationWaveSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private PvsOverrideSystem _pvsOverride = default!;
    [Dependency] private ReplicatorColossusSystem _colossus = default!;
    [Dependency] private ReplicatorConversionSystem _conversion = default!;
    [Dependency] private ReplicatorHiveSystem _hive = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private readonly List<EntityUid> _victims = new();

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<ReplicatorAssimilationWaveComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var wave, out var xform))
        {
            if (TryComp<MapGridComponent>(wave.Grid, out var grid))
                UpdateWave((uid, wave), xform, (wave.Grid, grid));
            else
                QueueDel(uid);
        }
    }

    /// <summary>
    /// Releases a wave from the centre over the whole grid the centre stands on.
    /// </summary>
    /// <param name="prototype">The wave to spawn.</param>
    /// <param name="center">Where the wave starts.</param>
    /// <param name="nest">The nest that the rebuilt victims join.</param>
    public bool TryStartWave(EntProtoId prototype, EntityUid center, EntityUid? nest)
    {
        var xform = Transform(center);
        if (xform.GridUid is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
            return false;

        var uid = SpawnAttachedTo(prototype, xform.Coordinates);
        var wave = EnsureComp<ReplicatorAssimilationWaveComponent>(uid);
        var origin = _transform.GetWorldPosition(xform);

        var tiles = _map.GetAllTiles(gridUid, grid);
        while (tiles.MoveNext(out var tile))
        {
            var indices = tile.Value.GridIndices;
            var distance = Vector2.Distance(_map.GridTileToWorldPos(gridUid, grid, indices), origin);
            wave.Tiles.Add((distance, indices));
            wave.MaxRadius = MathF.Max(wave.MaxRadius, distance + 1f);
        }

        wave.Tiles.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        wave.Grid = gridUid;
        wave.Nest = nest;
        wave.StartTime = _timing.CurTime;
        Dirty(uid, wave);

        _pvsOverride.AddGlobalOverride(uid);
        _audio.PlayGlobal(wave.Sound, Filter.Broadcast(), true);
        return true;
    }

    private void UpdateWave(Entity<ReplicatorAssimilationWaveComponent> ent, TransformComponent xform, Entity<MapGridComponent> grid)
    {
        var radius = (float) (_timing.CurTime - ent.Comp.StartTime).TotalSeconds * ent.Comp.Speed;
        while (ent.Comp.NextTile < ent.Comp.Tiles.Count && ent.Comp.Tiles[ent.Comp.NextTile].Distance <= radius)
        {
            _conversion.ConvertTile(grid, ent.Comp.Tiles[ent.Comp.NextTile].Indices, ent.Comp.Conversion);
            ent.Comp.NextTile++;
        }

        AssimilateMobs(ent, _transform.GetWorldPosition(xform), radius);

        if (radius < ent.Comp.MaxRadius)
            return;

        QueueDel(ent);
        _colossus.EndRoundAssimilated();
    }

    private void AssimilateMobs(Entity<ReplicatorAssimilationWaveComponent> ent, Vector2 origin, float radius)
    {
        // Collected first, because the victims are replaced by new mobs.
        _victims.Clear();
        var query = EntityQueryEnumerator<MobStateComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.GridUid == ent.Comp.Grid
                && !HasComp<ReplicatorComponent>(uid)
                && Vector2.Distance(_transform.GetWorldPosition(xform), origin) <= radius)
            {
                _victims.Add(uid);
            }
        }

        foreach (var victim in _victims)
        {
            if (HasComp<HumanoidProfileComponent>(victim) && !_mobState.IsDead(victim))
                Rebuild(ent, victim);
            else
                Spawn(ent.Comp.Remains, _transform.GetMapCoordinates(victim));

            QueueDel(victim);
        }
    }

    private void Rebuild(Entity<ReplicatorAssimilationWaveComponent> ent, EntityUid victim)
    {
        var replicator = Spawn(ent.Comp.Replicator, _transform.GetMapCoordinates(victim));
        if (ent.Comp.Nest is { } nest)
            _hive.JoinHive(replicator, nest);

        if (!_mind.TryGetMind(victim, out var mind, out _))
            return;

        _mind.TransferTo(mind, replicator);
        _popup.PopupEntity(Loc.GetString("replicator-colossus-assimilated"), replicator, replicator, PopupType.LargeCaution);
    }
}
