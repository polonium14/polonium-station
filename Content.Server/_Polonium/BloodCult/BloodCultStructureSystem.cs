// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Server.Administration.Logs;
using Content.Server.Popups;
using Content.Shared._Polonium.BloodCult;
using Content.Shared._Polonium.BloodCult.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.Doors;
using Content.Shared.Eye;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Maps;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Throwing;
using Robust.Server.Audio;
using Robust.Server.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.BloodCult;

/// <summary>
/// Pylons, places that make cult equipment, runed doors, and hiding all of them from the crew.
/// </summary>
public sealed partial class BloodCultStructureSystem : EntitySystem
{
    [Dependency] private AppearanceSystem _appearance = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MetaDataSystem _meta = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private PhysicsSystem _physics = default!;
    [Dependency] private PointLightSystem _light = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private SharedBloodCultSystem _cult = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private ThrowingSystem _throwing = default!;
    [Dependency] private TileSystem _tile = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private TurfSystem _turf = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private VisibilitySystem _visibility = default!;
    [Dependency] private EntityQuery<BloodCultConcealableComponent> _concealableQuery = default!;
    [Dependency] private EntityQuery<CultRuneRendingComponent> _rendingQuery = default!;
    [Dependency] private EntityQuery<MapGridComponent> _gridQuery = default!;

    private static readonly ProtoId<ContentTileDefinition> CultFloor = "CultFloor";
    private static readonly ProtoId<ContentTileDefinition> ConcealedFloor = "CultFloorConcealed";

    private readonly HashSet<Entity<BloodCultConcealableComponent>> _concealable = new();
    private readonly HashSet<Entity<BloodCultMemberComponent>> _members = new();
    private readonly HashSet<Entity<CultPylonComponent>> _pylons = new();

    public override void Initialize()
    {
        base.Initialize();

        Subs.BuiEvents<CultFactoryComponent>(BloodCultUiKey.Pick, subs =>
        {
            subs.Event<BloodCultPickMessage>(OnFactoryPicked);
        });
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var pylons = EntityQueryEnumerator<CultPylonComponent>();
        while (pylons.MoveNext(out var uid, out var pylon))
        {
            if (!pylon.Active || IsConcealed(uid))
                continue;

            if (_timing.CurTime >= pylon.NextHeal)
            {
                pylon.NextHeal = _timing.CurTime + pylon.HealInterval;
                HealAround((uid, pylon));
            }

            if (_timing.CurTime >= pylon.NextTile)
            {
                pylon.NextTile = _timing.CurTime + pylon.TileInterval;
                ConvertTile((uid, pylon));
            }
        }

        var factories = EntityQueryEnumerator<CultFactoryComponent>();
        while (factories.MoveNext(out var uid, out var factory))
        {
            if (!factory.Cooling || _timing.CurTime < factory.NextUse)
                continue;

            factory.Cooling = false;
            _appearance.SetData(uid, CultStructureVisuals.Active, true);
        }
    }

    #region Pylon

    [SubscribeLocalEvent]
    private void OnPylonInteract(Entity<CultPylonComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        if (!_cult.IsMember(args.User))
        {
            if (ent.Comp.TouchDamage is { } damage)
                _damageable.TryChangeDamage(args.User, damage, origin: ent);

            _popup.PopupEntity(Loc.GetString("blood-cult-pylon-burn"), ent, args.User, PopupType.SmallCaution);
            return;
        }

        if (ent.Comp.Active)
        {
            SetPylon(ent, false);
            _popup.PopupEntity(Loc.GetString("blood-cult-pylon-off"), ent, args.User);
            return;
        }

        _pylons.Clear();
        _lookup.GetEntitiesInRange(Transform(ent).Coordinates, ent.Comp.Spacing, _pylons);
        if (!Transform(ent).Anchored || _pylons.Any(pylon => pylon.Owner != ent.Owner && pylon.Comp.Active))
        {
            _popup.PopupEntity(Loc.GetString("blood-cult-pylon-close", ("range", ent.Comp.Spacing)), ent, args.User, PopupType.MediumCaution);
            return;
        }

        SetPylon(ent, true);
        _popup.PopupEntity(Loc.GetString("blood-cult-pylon-on"), ent, args.User);
    }

    [SubscribeLocalEvent]
    private void OnPylonAnchor(Entity<CultPylonComponent> ent, ref AnchorStateChangedEvent args)
    {
        if (!args.Anchored && ent.Comp.Active && !args.Detaching)
            SetPylon(ent, false);
    }

    private void SetPylon(Entity<CultPylonComponent> ent, bool active)
    {
        ent.Comp.Active = active;
        ent.Comp.NextHeal = _timing.CurTime + ent.Comp.HealInterval;
        ent.Comp.NextTile = _timing.CurTime + ent.Comp.TileInterval;
        _appearance.SetData(ent, CultStructureVisuals.Active, active);
        _light.SetEnabled(ent, active);
    }

    private void HealAround(Entity<CultPylonComponent> ent)
    {
        _members.Clear();
        _lookup.GetEntitiesInRange(Transform(ent).Coordinates, ent.Comp.Range, _members);
        foreach (var member in _members)
        {
            if (!_mobState.IsDead(member))
                _damageable.TryChangeDamage(member.Owner, ent.Comp.Healing, true, false);
        }
    }

    private void ConvertTile(Entity<CultPylonComponent> ent)
    {
        var xform = Transform(ent);
        if (xform.GridUid is not { } gridUid || !_gridQuery.TryComp(gridUid, out var grid))
            return;

        var floor = ProtoMan.Index(ent.Comp.Tile);
        var tiles = _map.GetTilesIntersecting(gridUid, grid, new Circle(_transform.GetWorldPosition(xform), ent.Comp.Range))
            .Where(tile => tile.Tile.TypeId != floor.TileId && !_turf.IsSpace(tile))
            .ToList();
        if (tiles.Count == 0)
            return;

        var picked = _random.Pick(tiles);
        _tile.ReplaceTile(picked, floor);
        Spawn(ent.Comp.TileEffect, _turf.GetTileCenter(picked));
    }

    #endregion

    #region Factories

    [SubscribeLocalEvent]
    private void OnFactoryInteract(Entity<CultFactoryComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled || !_cult.IsMember(args.User))
            return;

        args.Handled = true;
        if (GetFactoryProblem(ent) is { } problem)
        {
            _popup.PopupEntity(problem, ent, args.User);
            return;
        }

        var entries = ent.Comp.Items.Select(item => new BloodCultPickEntry(item, item)).ToList();
        _ui.SetUiState(ent.Owner, BloodCultUiKey.Pick, new BloodCultPickState(entries));
        _ui.OpenUi(ent.Owner, BloodCultUiKey.Pick, args.User);
    }

    private void OnFactoryPicked(Entity<CultFactoryComponent> ent, ref BloodCultPickMessage args)
    {
        _ui.CloseUi(ent.Owner, BloodCultUiKey.Pick);
        if (!_cult.IsMember(args.Actor) || !ent.Comp.Items.Contains(args.Id) || IsConcealed(ent))
            return;

        if (GetFactoryProblem(ent) is { } problem)
        {
            _popup.PopupEntity(problem, ent, args.Actor);
            return;
        }

        ent.Comp.NextUse = _timing.CurTime + ent.Comp.Cooldown;
        ent.Comp.Cooling = true;
        _appearance.SetData(ent, CultStructureVisuals.Active, false);

        var item = Spawn(args.Id, Transform(args.Actor).Coordinates);
        _hands.PickupOrDrop(args.Actor, item);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(args.Actor):player} made {ToPrettyString(item):item} at {ToPrettyString(ent):structure}");
    }

    private string? GetFactoryProblem(Entity<CultFactoryComponent> ent)
    {
        if (!Transform(ent).Anchored)
            return Loc.GetString("blood-cult-factory-anchor");

        var left = ent.Comp.NextUse - _timing.CurTime;
        return left > TimeSpan.Zero
            ? Loc.GetString("blood-cult-factory-cooldown", ("seconds", (int) Math.Ceiling(left.TotalSeconds)))
            : null;
    }

    #endregion

    #region Doors and dispelling

    [SubscribeLocalEvent]
    private void OnDoorRejected(Entity<RunedDoorComponent> ent, ref RunedDoorRejectedEvent args)
    {
        var user = args.User;
        if (IsConcealed(ent) || Transform(user).Anchored)
            return;

        var direction = _transform.GetWorldPosition(user) - _transform.GetWorldPosition(ent);
        if (direction.LengthSquared() <= 0)
            return;

        _throwing.TryThrow(user, direction.Normalized() * ent.Comp.ThrowDistance, ent.Comp.ThrowSpeed);
        _audio.PlayPvs(ent.Comp.RepelSound, ent);
        _popup.PopupEntity(Loc.GetString("blood-cult-door-repel"), user, user, PopupType.SmallCaution);
    }

    [SubscribeLocalEvent]
    private void OnDispel(Entity<CultDispelComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !HasComp<RuneDrawerComponent>(args.Used) || !_cult.IsMember(args.User))
            return;

        args.Handled = true;
        _popup.PopupCoordinates(Loc.GetString("blood-cult-dispelled"), Transform(ent).Coordinates, args.User);
        QueueDel(ent);
    }

    #endregion

    #region Concealing

    [SubscribeLocalEvent]
    private void OnConceal(Entity<BloodCultSpellComponent> ent, ref BloodCultConcealEvent args)
    {
        if (args.Handled)
            return;

        var user = args.Performer;
        _concealable.Clear();
        _lookup.GetEntitiesInRange(Transform(user).Coordinates, args.Range, _concealable, LookupFlags.All | LookupFlags.StaticSundries);
        // The crew has to be able to find the rune and stop the ritual
        _concealable.RemoveWhere(thing => _rendingQuery.TryComp(thing, out var rending) && rending.Ritual != null);

        // Anything still visible is hidden first, and only then the spell works the other way around
        var conceal = _concealable.Any(thing => !thing.Comp.Concealed) || HasTile(user, args.Range, CultFloor);
        var changed = ReplaceTiles(user, args.Range, conceal ? CultFloor : ConcealedFloor, conceal ? ConcealedFloor : CultFloor);
        foreach (var thing in _concealable)
        {
            if (thing.Comp.Concealed == conceal)
                continue;

            SetConcealed(thing, conceal);
            changed = true;
        }

        if (!changed)
        {
            _popup.PopupEntity(Loc.GetString("blood-cult-conceal-nothing"), user, user);
            return;
        }

        args.Handled = true;
        _popup.PopupEntity(Loc.GetString(conceal ? "blood-cult-conceal-hidden" : "blood-cult-conceal-revealed"), user, user);
    }

    /// <summary>
    /// Whether a cult structure or a rune is hidden now.
    /// </summary>
    public bool IsConcealed(EntityUid uid)
    {
        return _concealableQuery.TryComp(uid, out var concealable) && concealable.Concealed;
    }

    /// <summary>
    /// Hides a cult structure or a rune, or brings it back.
    /// </summary>
    public void SetConcealed(Entity<BloodCultConcealableComponent> ent, bool concealed)
    {
        ent.Comp.Concealed = concealed;
        if (ent.Comp.Disguise is { } disguise)
        {
            // Doors and girders pretend to be ordinary ones, because a hole in a wall would be more suspicious
            var look = ProtoMan.Index(concealed ? disguise : Prototype(ent)!.ID);
            _meta.SetEntityName(ent, look.Name);
            _meta.SetEntityDescription(ent, look.Description);
            _appearance.SetData(ent, CultStructureVisuals.Concealed, concealed);
            return;
        }

        var visibility = EnsureComp<VisibilityComponent>(ent);
        if (concealed)
        {
            _visibility.RemoveLayer((ent, visibility), (ushort) VisibilityFlags.Normal, false);
            _visibility.AddLayer((ent, visibility), (ushort) VisibilityFlags.Ghost, false);
        }
        else
        {
            _visibility.RemoveLayer((ent, visibility), (ushort) VisibilityFlags.Ghost, false);
            _visibility.AddLayer((ent, visibility), (ushort) VisibilityFlags.Normal, false);
        }

        _visibility.RefreshVisibility(ent, visibility);

        if (!TryComp<PhysicsComponent>(ent, out var physics))
            return;

        if (concealed)
            ent.Comp.Collidable = physics.CanCollide;

        _physics.SetCanCollide(ent, !concealed && ent.Comp.Collidable, body: physics);
    }

    private bool HasTile(EntityUid user, float range, ProtoId<ContentTileDefinition> tile)
    {
        return GetTiles(user, range, tile).Count > 0;
    }

    private bool ReplaceTiles(EntityUid user, float range, ProtoId<ContentTileDefinition> from, ProtoId<ContentTileDefinition> to)
    {
        var tiles = GetTiles(user, range, from);
        if (tiles.Count == 0)
            return false;

        // The tile is set directly, because pulling it up would leave a cult tile on the floor
        var replacement = ProtoMan.Index(to).TileId;
        foreach (var tile in tiles)
        {
            _map.SetTile(tile.GridUid, _gridQuery.Comp(tile.GridUid), tile.GridIndices, new Tile(replacement));
        }

        return true;
    }

    private List<TileRef> GetTiles(EntityUid user, float range, ProtoId<ContentTileDefinition> tile)
    {
        var xform = Transform(user);
        if (xform.GridUid is not { } gridUid || !_gridQuery.TryComp(gridUid, out var grid))
            return new List<TileRef>();

        var id = ProtoMan.Index(tile).TileId;
        return _map.GetTilesIntersecting(gridUid, grid, new Circle(_transform.GetWorldPosition(xform), range))
            .Where(found => found.Tile.TypeId == id)
            .ToList();
    }

    #endregion
}
