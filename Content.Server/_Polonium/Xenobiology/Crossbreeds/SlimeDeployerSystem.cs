using Content.Shared._Polonium.Xenobiology.Crossbreeds;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.EntityTable;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Maps;
using Content.Shared.Mind;
using Content.Shared.NPC.Systems;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Content.Shared.Timing.Systems;
using Robust.Shared.Map;

namespace Content.Server._Polonium.Xenobiology.Crossbreeds;

public sealed partial class SlimeDeployerSystem : EntitySystem
{
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private EntityTableSystem _table = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private NpcFactionSystem _faction = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private TurfSystem _turf = default!;
    [Dependency] private UseDelaySystem _useDelay = default!;

    private readonly HashSet<Entity<SlimePylonComponent>> _pylons = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SlimeDeployerComponent, UseInHandEvent>(OnUseInHand);
        SubscribeLocalEvent<SlimeDeployerComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<SlimeDeployerComponent, SlimeDeployDoAfterEvent>(OnDoAfter);
    }

    private void OnUseInHand(Entity<SlimeDeployerComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        TryStart(ent, Transform(args.User).Coordinates, args.User);
    }

    private void OnAfterInteract(Entity<SlimeDeployerComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach)
            return;

        if (args.Target is { } target)
        {
            if (!ent.Comp.Placed.Remove(target) || !TryTakeAway(target))
                return;

            args.Handled = true;
            _popup.PopupEntity(Loc.GetString("slime-deployer-removed"), args.User, args.User);
            return;
        }

        args.Handled = true;
        TryStart(ent, args.ClickLocation, args.User);
    }

    private void TryStart(Entity<SlimeDeployerComponent> ent, EntityCoordinates coords, EntityUid user)
    {
        if (_useDelay.IsDelayed(ent.Owner))
        {
            _popup.PopupEntity(Loc.GetString("slime-cross-resting", ("cross", ent.Owner)), user, user);
            return;
        }

        if (FindSpot(ent, coords, user) is not { } spot)
            return;

        var doAfter = new DoAfterArgs(EntityManager, user, ent.Comp.Delay, new SlimeDeployDoAfterEvent(GetNetCoordinates(spot)), ent, used: ent)
        {
            BreakOnDamage = true,
            BreakOnMove = true,
            NeedHand = true,
        };
        _doAfter.TryStartDoAfter(doAfter);
    }

    /// <summary>
    /// The middle of the tile to use, or null if nothing can be set up there.
    /// </summary>
    private EntityCoordinates? FindSpot(Entity<SlimeDeployerComponent> ent, EntityCoordinates coords, EntityUid user)
    {
        if (!_turf.TryGetTileRef(coords, out var tile)
            || tile.Value.Tile.IsEmpty
            || _turf.IsTileBlocked(tile.Value, CollisionGroup.MobMask))
        {
            _popup.PopupEntity(Loc.GetString("slime-deployer-blocked"), user, user);
            return null;
        }

        var spot = _turf.GetTileCenter(tile.Value);
        if (ent.Comp.PylonDistance <= 0f)
            return spot;

        _pylons.Clear();
        _lookup.GetEntitiesInRange(spot, ent.Comp.PylonDistance, _pylons);
        if (_pylons.Count == 0)
            return spot;

        _popup.PopupEntity(Loc.GetString("slime-deployer-too-close"), user, user);
        return null;
    }

    private void OnDoAfter(Entity<SlimeDeployerComponent> ent, ref SlimeDeployDoAfterEvent args)
    {
        // Someone else could have taken the spot in the meantime.
        if (args.Handled || args.Cancelled || FindSpot(ent, GetCoordinates(args.Location), args.User) is not { } spot)
            return;

        args.Handled = true;
        foreach (var id in _table.GetSpawns(ent.Comp.Table))
        {
            var placed = Spawn(id, spot);
            _faction.IgnoreEntity(placed, args.User);
            ent.Comp.Placed.Add(placed);
            _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(args.User):user} set up {ToPrettyString(placed):target} with {ToPrettyString(ent):tool}");
        }

        if (ent.Comp.SingleUse)
        {
            QueueDel(ent);
            return;
        }

        _useDelay.TryResetDelay(ent.Owner);
        ent.Comp.Placed.RemoveAll(placed => TerminatingOrDeleted(placed));
        while (ent.Comp.Placed.Count > ent.Comp.MaxPlaced)
        {
            TryTakeAway(ent.Comp.Placed[0]);
            ent.Comp.Placed.RemoveAt(0);
        }
    }

    private bool TryTakeAway(EntityUid placed)
    {
        // A summoned animal can have a player in it by now.
        if (_mind.TryGetMind(placed, out _, out _))
            return false;

        QueueDel(placed);
        return true;
    }
}
