#nullable enable
#pragma warning disable RA0002
using System.Linq;
using System.Numerics;
using Content.Server.Gravity;
using Content.Shared._Impstation.Replicator;
using Content.Shared._Polonium.Replicator;
using Content.Shared._Polonium.Replicator.Components;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.GameTicking;
using Content.Shared.Gravity;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Maps;
using Content.Shared.Materials;
using Content.Shared.Mobs.Systems;
using Content.Shared.Stacks;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Replicator;

/// <summary>
/// A square of plating with gravity and a replicator nest in one of its corners.
/// </summary>
public abstract class ReplicatorTestBase : PeopleTestBase
{
    protected const int Size = 21;
    protected const string Sheet = "SheetReplisteel1";

    protected static readonly Vector2i NestTile = new(2, 2);

    private static readonly ProtoId<ContentTileDefinition> HiveFloor = "FloorReplicator";
    private static readonly ProtoId<DamageTypePrototype> Blunt = "Blunt";

    protected ICommonSession[] Players = [];
    protected EntityUid Nest;

    protected SharedHandsSystem Hands => SEntMan.System<SharedHandsSystem>();
    protected DamageableSystem Damage => SEntMan.System<DamageableSystem>();
    protected MobStateSystem MobStates => SEntMan.System<MobStateSystem>();
    protected SharedMapSystem Maps => SEntMan.System<SharedMapSystem>();
    protected MapGridComponent GridComp => SComp<MapGridComponent>(Grid);
    protected ReplicatorNestComponent NestComp => SComp<ReplicatorNestComponent>(Nest);

    protected int Stock
    {
        get => Storage.GetMaterialAmount(Nest, Material);
        set => Storage.TryChangeMaterialAmount(Nest, Material, value - Stock);
    }

    protected string Material => SComp<ReplicatorHiveComponent>(Nest).Material;
    protected SharedMaterialStorageSystem Storage => SEntMan.System<SharedMaterialStorageSystem>();

    protected async Task Setup(int players = 0)
    {
        Players = await SetupRow(Size, players);
        await Server.WaitPost(() =>
        {
            var plating = Maps.GetTileRef(Grid, GridComp, Vector2i.Zero).Tile;
            for (var x = 0; x < Size; x++)
            {
                for (var y = 0; y < Size; y++)
                {
                    Maps.SetTile(Grid, GridComp, new Vector2i(x, y), plating);
                }
            }

            var gravity = SEntMan.EnsureComponent<GravityComponent>(Grid);
            SEntMan.System<GravitySystem>().EnableGravity(Grid, gravity);
            gravity.Inherent = true;
            Nest = Spawn("ReplicatorNest", NestTile);
        });
        await RunTicksSync(5);
    }

    /// <summary>
    /// Queens reign and assimilation wins only during a round. Goes before <see cref="Setup"/>.
    /// </summary>
    protected async Task StartRound()
    {
        await Pair.WaitClientCommand("toggleready True");
        await Pair.WaitCommand("startround");
        await RunTicksSync(10);
        Assert.That(SEntMan.System<GameTicker>().RunLevel, Is.EqualTo(GameRunLevel.InRound));
    }

    protected string RoundEndText()
    {
        var ev = new RoundEndTextAppendEvent();
        SEntMan.EventBus.RaiseEvent(EventSource.Local, ref ev);
        return ev.Text;
    }

    protected EntityCoordinates At(Vector2i tile)
    {
        return Maps.GridTileToLocal(Grid, GridComp, tile);
    }

    protected EntityUid Spawn(EntProtoId proto, Vector2i tile)
    {
        return SSpawnAtPosition(proto, At(tile));
    }

    /// <summary>
    /// The ready-made replicators join the nest on their own.
    /// </summary>
    protected EntityUid Replicator(Vector2i tile, string proto = "MobReplicatorTest")
    {
        var uid = Spawn(proto, tile);
        Assert.That(SComp<ReplicatorComponent>(uid).MyNest, Is.EqualTo(Nest));
        return uid;
    }

    protected EntityUid Person(Vector2i tile, ICommonSession? session = null)
    {
        var human = Human(0, "Person Personowski", session);
        SEntMan.System<SharedTransformSystem>().SetCoordinates(human, At(tile));
        return human;
    }

    protected bool IsHiveFloor(Vector2i tile)
    {
        return Maps.GetTileRef(Grid, GridComp, tile).Tile.TypeId == SProtoMan.Index(HiveFloor).TileId;
    }

    protected void LayHiveFloor(Vector2i center, int radius)
    {
        for (var x = -radius; x <= radius; x++)
        {
            for (var y = -radius; y <= radius; y++)
            {
                Maps.SetTile(Grid, GridComp, center + new Vector2i(x, y), new Tile(SProtoMan.Index(HiveFloor).TileId));
            }
        }
    }

    protected EntityUid? Standing(Vector2i tile, EntProtoId proto)
    {
        return Maps.GetAnchoredEntities(Grid, GridComp, tile)
            .Where(uid => SEntMan.GetComponent<MetaDataComponent>(uid).EntityPrototype?.ID == proto.Id)
            .Select(uid => (EntityUid?) uid)
            .FirstOrDefault();
    }

    protected void Hurt(EntityUid uid, int amount)
    {
        Damage.TryChangeDamage(uid, new DamageSpecifier(SProtoMan.Index(Blunt), amount), true);
    }

    protected EntityUid Action(EntityUid user, EntProtoId id)
    {
        return SComp<ActionsComponent>(user).Actions.Single(action => SComp<MetaDataComponent>(action).EntityPrototype?.ID == id.Id);
    }

    protected bool HasAction(EntityUid user, EntProtoId id)
    {
        return SComp<ActionsComponent>(user).Actions.Any(action => SComp<MetaDataComponent>(action).EntityPrototype?.ID == id.Id);
    }

    protected T ActionEvent<T>(EntityUid user, EntProtoId id) where T : BaseActionEvent
    {
        return (T) SEntMan.System<SharedActionsSystem>().GetEvent(Action(user, id))!;
    }

    protected bool UseAt(EntityUid user, EntProtoId id, Vector2i tile)
    {
        var ev = ActionEvent<WorldTargetActionEvent>(user, id);
        var action = Action(user, id);
        ev.Target = At(tile);
        ev.Handled = false;
        SEntMan.System<SharedActionsSystem>().PerformAction(user, (action, SComp<ActionComponent>(action)), ev);
        return ev.Handled;
    }

    protected EntityUid GiveSheets(EntityUid replicator, int count)
    {
        var sheets = SSpawnAtPosition(Sheet, SComp<TransformComponent>(replicator).Coordinates);
        SEntMan.System<SharedStackSystem>().SetCount(sheets, count);
        Assert.That(Hands.TryPickup(replicator, sheets, SComp<ReplicatorSheetHandComponent>(replicator).HandId, checkActionBlocker: false), Is.True);
        return sheets;
    }

    /// <summary>
    /// Sheets lying anywhere on the grid.
    /// </summary>
    protected int LooseSheets()
    {
        return SEntMan.EntityQuery<ReplicatorBuildMenuComponent, StackComponent>().Sum(sheets => sheets.Item2.Count);
    }

    protected float DistanceTo(EntityUid uid, Vector2i tile)
    {
        return Vector2.Distance(SEntMan.System<SharedTransformSystem>().GetWorldPosition(uid),
            SEntMan.System<SharedTransformSystem>().ToMapCoordinates(At(tile)).Position);
    }
}
