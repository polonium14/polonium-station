using System.Linq;
using Content.Client.Replay.Spectator;
using Content.Shared.Access.Systems;
using Content.Shared.Actions.Components;
using Content.Shared.Body;
using Content.Shared.GameTicking;
using Content.Shared.Ghost.Components;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Roles;
using Content.Shared.Roles.Components;
using Content.Shared.Station.Components;
using Content.Shared.StatusEffectNew.Components;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.Markdown.Mapping;
using Robust.Shared.Serialization.Markdown.Sequence;
using Robust.Shared.Serialization.Markdown.Value;

namespace Content.Client._Polonium.Replay;

public sealed partial class ReplayViewerSystem
{
    [Dependency] private SharedIdCardSystem _idCard = default!;

    private const int SmallGridArea = 64;

    // Ghost role antagonists carry one of these, often next to a more specific antagonist role.
    private static readonly HashSet<ProtoId<AntagPrototype>> GenericAntags = new()
    {
        "GenericAntagonist",
        "GenericTeamAntagonist",
        "GenericFreeAgent",
        "GenericSiliconAntagonist",
    };

    private readonly Dictionary<NetUserId, RoundEndMessageEvent.RoundEndPlayerInfo> _roundEndPlayers = new();
    private readonly Dictionary<NetUserId, Entity<MindComponent>> _mindsByUser = new();
    private readonly HashSet<NetUserId> _seenUsers = new();
    private readonly List<string> _antagNames = new();
    private readonly List<string> _genericAntagNames = new();
    private readonly List<(EntityUid Uid, float Distance)> _searchMatches = new();

    public string? RoundId { get; private set; }
    public string? RoundMap { get; private set; }
    public string? RoundMode { get; private set; }

    private void ReadRoundInfo(MappingDataNode metadata, MappingDataNode? final)
    {
        ClearRoundInfo();
        RoundId = ReadValue(metadata, "roundId");

        if (final == null)
            return;

        RoundId ??= ReadValue(final, "roundId");
        RoundMap = ReadValue(final, "map");
        RoundMode = ReadValue(final, "gamemode");

        if (!final.TryGet<SequenceDataNode>("roundEndPlayers", out var players))
            return;

        try
        {
            var infos = _serialization.Read<RoundEndMessageEvent.RoundEndPlayerInfo[]>(players, notNullableOverride: true);
            foreach (var info in infos)
            {
                if (info.PlayerGuid is { } guid)
                    _roundEndPlayers[guid] = info;
            }
        }
        catch (Exception e)
        {
            Log.Warning($"Could not read the round end players of the replay: {e}");
        }
    }

    private static string? ReadValue(MappingDataNode node, string key)
    {
        if (!node.TryGet<ValueDataNode>(key, out var value) || value.IsNull || string.IsNullOrWhiteSpace(value.Value))
            return null;

        return value.Value;
    }

    private void ClearRoundInfo()
    {
        RoundId = null;
        RoundMap = null;
        RoundMode = null;
        _roundEndPlayers.Clear();
    }

    public void GetPlayers(List<ReplayPlayerInfo> players)
    {
        players.Clear();
        _mindsByUser.Clear();

        var minds = EntityQueryEnumerator<MindComponent>();
        while (minds.MoveNext(out var uid, out var mind))
        {
            if (mind.UserId is { } user)
                _mindsByUser[user] = (uid, mind);
        }

        _seenUsers.Clear();
        foreach (var session in _player.Sessions)
        {
            if (session.UserId == ReplaySpectatorSystem.DefaultUser)
                continue;

            _seenUsers.Add(session.UserId);
            Entity<MindComponent>? mind = _mindsByUser.TryGetValue(session.UserId, out var found) ? found : null;
            players.Add(BuildPlayer(session.UserId, session.Name, session.Status, session.AttachedEntity, mind));
        }

        // The server forgets the session of a player who disconnects, but their mind stays in the round.
        foreach (var (user, mind) in _mindsByUser)
        {
            if (_seenUsers.Contains(user))
                continue;

            var name = _player.TryGetPlayerData(user, out var data) ? data.UserName
                : _roundEndPlayers.TryGetValue(user, out var info) ? info.PlayerOOCName
                : user.ToString();

            players.Add(BuildPlayer(user, name, SessionStatus.Disconnected, null, mind));
        }
    }

    private ReplayPlayerInfo BuildPlayer(NetUserId user,
        string oocName,
        SessionStatus sessionStatus,
        EntityUid? attached,
        Entity<MindComponent>? mind)
    {
        var hasEndInfo = _roundEndPlayers.TryGetValue(user, out var endInfo);
        var body = mind?.Comp.OwnedEntity is { } owned && Exists(owned) ? owned : (EntityUid?) null;
        var current = attached is { } a && Exists(a) ? a : body;

        var icName = mind?.Comp.CharacterName;
        if (string.IsNullOrEmpty(icName))
            icName = body is { } b ? Name(b) : hasEndInfo ? endInfo.PlayerICName : null;

        var roleColor = RoleTypePrototype.FallbackColor;
        if (mind is { } m && _proto.TryIndex(m.Comp.RoleType, out var roleType))
            roleColor = roleType.Color;

        var antag = GetAntagNames(mind);
        if (antag == null && mind == null && hasEndInfo)
            antag = GetAntagNames(endInfo.AntagPrototypes);

        string? job = null;
        if (hasEndInfo && endInfo.JobPrototypes is { Length: > 0 } jobs)
            job = _proto.TryIndex<JobPrototype>(jobs[0], out var jobProto) ? jobProto.LocalizedName : jobs[0];
        else if (body is { } bodyUid && _idCard.TryFindIdCard(bodyUid, out var idCard))
            job = idCard.Value.Comp.LocalizedJobTitle;

        ReplayPlayerStatus status;
        if (sessionStatus == SessionStatus.Disconnected)
            status = ReplayPlayerStatus.Disconnected;
        else if (current is { } ghost && HasComp<GhostComponent>(ghost))
            status = ReplayPlayerStatus.Ghost;
        else if (current is { } mob && TryComp<MobStateComponent>(mob, out var mobState))
            status = mobState.CurrentState switch
            {
                MobState.Critical => ReplayPlayerStatus.Critical,
                MobState.Dead => ReplayPlayerStatus.Dead,
                _ => ReplayPlayerStatus.Alive,
            };
        else
            status = current != null ? ReplayPlayerStatus.Alive : ReplayPlayerStatus.Missing;

        return new ReplayPlayerInfo(user,
            oocName,
            string.IsNullOrEmpty(icName) ? oocName : icName,
            string.IsNullOrEmpty(job) ? null : job,
            antag,
            roleColor,
            status,
            current,
            body);
    }

    private string? GetAntagNames(Entity<MindComponent>? mind)
    {
        if (mind is not { } m)
            return null;

        _antagNames.Clear();
        _genericAntagNames.Clear();
        foreach (var role in m.Comp.MindRoleContainer.ContainedEntities)
        {
            if (!TryComp<MindRoleComponent>(role, out var mindRole) || mindRole.AntagPrototype is not { } antagId)
                continue;

            if (_proto.TryIndex(antagId, out var antag) && antag.Antagonist)
                AddAntagName(antagId, Loc.GetString(antag.Name));
        }

        return JoinAntagNames();
    }

    private string? GetAntagNames(string[]? antagIds)
    {
        if (antagIds == null || antagIds.Length == 0)
            return null;

        _antagNames.Clear();
        _genericAntagNames.Clear();
        foreach (var id in antagIds)
        {
            AddAntagName(id, _proto.TryIndex<AntagPrototype>(id, out var antag) ? Loc.GetString(antag.Name) : id);
        }

        return JoinAntagNames();
    }

    private void AddAntagName(ProtoId<AntagPrototype> id, string name)
    {
        var names = GenericAntags.Contains(id) ? _genericAntagNames : _antagNames;
        if (!names.Contains(name))
            names.Add(name);
    }

    private string? JoinAntagNames()
    {
        var names = _antagNames.Count > 0 ? _antagNames : _genericAntagNames;
        return names.Count == 0 ? null : string.Join(", ", names);
    }

    /// <summary>
    /// Finds entities by name, prototype id or entity id, nearest to the camera first.
    /// </summary>
    /// <returns>The number of all matches, which can be more than the limit.</returns>
    public int SearchEntities(string text, bool mobsOnly, int limit, List<EntityUid> results)
    {
        results.Clear();
        _searchMatches.Clear();
        text = text.Trim();
        if (text.Length == 0 && !mobsOnly)
            return 0;

        EntityUid? byId = null;
        if (NetEntity.TryParse(text, out var netEntity) && TryGetEntity(netEntity, out var found) && Exists(found))
        {
            byId = found;
            results.Add(found.Value);
        }

        var query = EntityQueryEnumerator<MetaDataComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var meta, out var xform))
        {
            if (uid == byId || xform.MapID == MapId.Nullspace || IsClientSide(uid))
                continue;

            if (mobsOnly && !HasComp<MobStateComponent>(uid))
                continue;

            if (text.Length > 0
                && !meta.EntityName.Contains(text, StringComparison.CurrentCultureIgnoreCase)
                && meta.EntityPrototype?.ID.Contains(text, StringComparison.OrdinalIgnoreCase) != true)
                continue;

            // Actions, status effects and organs inside a body would bury the things a viewer looks for.
            if (HasComp<ActionComponent>(uid)
                || HasComp<StatusEffectComponent>(uid)
                || TryComp<OrganComponent>(uid, out var organ) && organ.Body != null)
                continue;

            var position = _transform.GetMapCoordinates(uid, xform);
            var distance = position.MapId == _cameraPosition.MapId
                ? (position.Position - _cameraPosition.Position).LengthSquared()
                : float.MaxValue;

            _searchMatches.Add((uid, distance));
        }

        _searchMatches.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        for (var i = 0; i < _searchMatches.Count && results.Count < limit; i++)
        {
            results.Add(_searchMatches[i].Uid);
        }

        var total = _searchMatches.Count + (byId != null ? 1 : 0);
        _searchMatches.Clear();
        return total;
    }

    /// <summary>
    /// Describes where an entity is: its grid or map and the distance from the camera.
    /// </summary>
    public string DescribeLocation(EntityUid uid)
    {
        var xform = Transform(uid);
        var place = xform.GridUid is { } grid ? GetPlaceName(grid) : xform.MapUid is { } map ? GetPlaceName(map) : "?";
        var position = _transform.GetMapCoordinates(uid, xform);
        if (position.MapId != _cameraPosition.MapId)
            return place;

        var distance = (position.Position - _cameraPosition.Position).Length();
        return Loc.GetString("replay-viewer-location", ("place", place), ("distance", MathF.Round(distance)));
    }

    public void GetGrids(bool includeSmall, List<ReplayGridInfo> grids)
    {
        grids.Clear();
        var cameraGrid = GetCameraGrid();

        var query = EntityQueryEnumerator<MapGridComponent, TransformComponent, MetaDataComponent>();
        while (query.MoveNext(out var uid, out var grid, out var xform, out var meta))
        {
            if (xform.MapID == MapId.Nullspace)
                continue;

            var bounds = grid.LocalAABB.Size;
            var size = new Vector2i((int) MathF.Round(bounds.X), (int) MathF.Round(bounds.Y));
            var area = size.X * size.Y;
            var station = HasComp<StationMemberComponent>(uid);
            var isMap = HasComp<MapComponent>(uid);
            if (!includeSmall && !station && !isMap && area < SmallGridArea && uid != cameraGrid)
                continue;

            var mapName = xform.MapUid is { } map && map != uid ? GetPlaceName(map) : null;
            grids.Add(new ReplayGridInfo(uid, GetPlaceName(uid, meta), mapName, size, station, isMap, uid == cameraGrid));
        }

        grids.Sort((a, b) =>
        {
            if (a.Station != b.Station)
                return a.Station ? -1 : 1;

            return b.Area.CompareTo(a.Area);
        });
    }

    private string GetPlaceName(EntityUid uid, MetaDataComponent? meta = null)
    {
        var name = Name(uid, meta);
        return string.IsNullOrWhiteSpace(name)
            ? Loc.GetString("replay-viewer-unnamed", ("id", GetNetEntity(uid).Id))
            : name;
    }

    private EntityUid? GetCameraGrid()
    {
        if (_player.LocalEntity is not { } local || !Exists(local))
            return null;

        return Transform(local).GridUid;
    }

    public void ShowGrid(EntityUid grid)
    {
        if (!TryComp<MapGridComponent>(grid, out var gridComp))
            return;

        MoveCameraTo(new EntityCoordinates(grid, gridComp.LocalAABB.Center));
    }
}

public enum ReplayPlayerStatus : byte
{
    Alive,
    Critical,
    Dead,
    Ghost,
    Disconnected,
    Missing,
}

public sealed record ReplayPlayerInfo(
    NetUserId UserId,
    string OocName,
    string IcName,
    string? Job,
    string? Antag,
    Color RoleColor,
    ReplayPlayerStatus Status,
    EntityUid? Entity,
    EntityUid? Body);

public sealed record ReplayGridInfo(
    EntityUid Uid,
    string Name,
    string? MapName,
    Vector2i Size,
    bool Station,
    bool IsMap,
    bool HasCamera)
{
    public int Area => Size.X * Size.Y;
}
