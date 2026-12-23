using System.Linq;
using System.Numerics;
using Content.Client._Polonium.Navigation;
using Content.Client.UserInterface.Systems.Alerts;
using Content.IntegrationTests.Tests.Interaction;
using Content.Server.Shuttles.Components;
using Content.Server.Station.Systems;
using Content.Shared._Polonium.Modules.Components;
using Content.Shared._Polonium.Modules.Components.Modules;
using Content.Shared._Polonium.Modules.Modules;
using Content.Shared._Polonium.Modules.ModSuit;
using Content.Shared._Polonium.Navigation;
using Content.Shared.Actions;
using Content.Shared.Alert;
using Content.Shared.Inventory;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Modules;

[TestOf(typeof(NavigationArrowsSystem))]
public sealed class RigNavigationTest : InteractionTest
{
    private static readonly EntProtoId Rig = "ClothingBackpackModSuitSalvage";
    private static readonly EntProtoId Station = "TestStation";
    private static readonly EntProtoId NanotrasenStation = "StandardNanotrasenStation";
    private static readonly EntProtoId Marker = "Crowbar";

    private const int Directions = 16;

    protected override string PlayerPrototype => "MobHuman";

    private EntityUid _rig;
    private EntityUid _module;
    private EntityUid _helmet;

    private async Task EquipRig()
    {
        await Server.WaitPost(() =>
        {
            _rig = SEntMan.SpawnAtPosition(Rig, SEntMan.GetComponent<TransformComponent>(SPlayer).Coordinates);
            var modules = SEntMan.GetComponent<ModuleContainerComponent>(_rig).Modules.ContainedEntities;
            _module = modules.Single(SEntMan.HasComponent<ToggleableComponentUserModuleComponent>);

            Assert.That(SEntMan.System<InventorySystem>().TryEquip(SPlayer, _rig, "back", true, true), "R.I.G. was not equipped.");
            Assert.That(SEntMan.System<SharedModSuitSystem>().TryGetDeployedPart(_rig, ModSuitPartType.Helmet, out var helmet));
            _helmet = helmet!.Value;
        });

        await RunTicks(10);
    }

    private async Task SealHelmet(bool seal)
    {
        await Server.WaitPost(() => Assert.That(SEntMan.System<SharedModSuitSystem>().SetSeal(_helmet, seal)));
        await RunTicks(5);
    }

    private async Task ToggleWithAction()
    {
        var action = SEntMan.GetComponent<ToggleableModuleActionComponent>(_module).Action;
        Assert.That(action, Is.Not.Null, "Navigation module has no toggle action.");

        var netAction = SEntMan.GetNetEntity(action!.Value);
        await Client.WaitPost(() => CEntMan.RaisePredictiveEvent(new RequestPerformActionEvent(netAction)));
        await RunTicks(15);
    }

    private async Task AssertAlert(bool shown, string message)
    {
        var alert = new NavigationAlertComponent().Alert;

        await Server.WaitAssertion(() =>
            Assert.That(SEntMan.System<AlertsSystem>().IsShowingAlert(SPlayer, alert), Is.EqualTo(shown), message));
        await Client.WaitAssertion(() =>
            Assert.That(CEntMan.System<AlertsSystem>().IsShowingAlert(CPlayer, alert), Is.EqualTo(shown), $"{message} (client)"));
    }

    [Test]
    public async Task AlertNeedsEnabledModuleAndSealedHelmet()
    {
        await EquipRig();

        await ToggleWithAction();
        await AssertAlert(false, "The module works with an open helmet.");

        await SealHelmet(true);
        await AssertAlert(false, "The module turned itself on.");

        await ToggleWithAction();
        await AssertAlert(true, "The enabled module shows no alert.");

        await SealHelmet(false);
        await AssertAlert(false, "The alert stayed after the helmet was opened.");
    }

    [Test]
    public async Task AlertEndsWithoutModuleOrSuit()
    {
        await EquipRig();
        await SealHelmet(true);
        await ToggleWithAction();
        await AssertAlert(true, "The enabled module shows no alert.");

        var container = SEntMan.System<SharedContainerSystem>();
        var modules = SEntMan.GetComponent<ModuleContainerComponent>(_rig).Modules;
        await Server.WaitPost(() => Assert.That(container.Remove(_module, modules), "Navigation module was not removed."));
        await RunTicks(5);
        await AssertAlert(false, "The alert stayed after the module was removed.");

        await Server.WaitPost(() => Assert.That(container.Insert(_module, modules), "Navigation module was not installed back."));
        await RunTicks(5);
        await ToggleWithAction();
        await AssertAlert(true, "The reinstalled module shows no alert.");

        await Server.WaitPost(() => Assert.That(SEntMan.System<InventorySystem>().TryUnequip(SPlayer, "back", true, true), "R.I.G. was not taken off."));
        await RunTicks(5);
        await AssertAlert(false, "The alert stayed after the R.I.G. was taken off.");

        await RunSeconds(5);
        Assert.That(SEntMan.System<ToggleableModuleSystem>().IsToggled(_module), Is.False, "The module works without a wearer.");
        await AssertAlert(false, "The alert came back after the R.I.G. unsealed.");
    }

    [Test]
    public async Task ArrowsPointAtGridsOutsideOfView()
    {
        await Server.WaitPost(() => Server.CfgMan.SetCVar(CVars.NetPVS, true));

        EntityUid station = default, shuttle = default, marker = default, otherMap = default;
        await Server.WaitPost(() =>
        {
            station = SpawnGrid(new Vector2(420, 130));
            shuttle = SpawnGrid(new Vector2(-90, -310));
            marker = SEntMan.SpawnAtPosition(Marker, new EntityCoordinates(station, 0.5f, 0.5f));
            otherMap = SEntMan.System<SharedMapSystem>().CreateMap();

            SEntMan.System<ServerStationSystem>().AddGridToStation(SEntMan.Spawn(Station, MapCoordinates.Nullspace), station);
            SEntMan.AddComponent<MiningShuttleComponent>(shuttle);
        });

        await EquipRig();
        await SealHelmet(true);
        await ToggleWithAction();
        await RunTicks(15);

        await Client.WaitAssertion(() =>
        {
            Assert.That(CEntMan.TryGetEntity(SEntMan.GetNetEntity(marker), out _), Is.False, "The station is inside of the view range.");
            AssertPointsAt("station", NavigationAlertLayers.Station, station);
            AssertPointsAt("shuttle", NavigationAlertLayers.Shuttle, shuttle);
        });

        var transform = SEntMan.System<SharedTransformSystem>();
        await Server.WaitPost(() => transform.SetWorldPosition(shuttle, new Vector2(35, 280)));
        await RunTicks(15);
        await Client.WaitAssertion(() => AssertPointsAt("shuttle", NavigationAlertLayers.Shuttle, shuttle));

        await Server.WaitPost(() => transform.SetCoordinates(shuttle, new EntityCoordinates(otherMap, 0, 0)));
        await RunTicks(15);
        await Client.WaitAssertion(() => Assert.That(GetArrow(NavigationAlertLayers.Shuttle), Is.EqualTo("shuttle-lost")));

        await Server.WaitPost(() => transform.SetCoordinates(SPlayer, new EntityCoordinates(shuttle, 0.5f, 0.5f)));
        await RunTicks(15);
        await Client.WaitAssertion(() =>
        {
            Assert.That(GetArrow(NavigationAlertLayers.Shuttle), Is.EqualTo("shuttle-here"));
            Assert.That(GetArrow(NavigationAlertLayers.Station), Is.EqualTo("station-lost"));
        });
    }

    [Test]
    public async Task SpawnedMiningShuttleIsMarked()
    {
        await Server.WaitAssertion(() =>
        {
            Assert.That(SProtoMan.Index(NanotrasenStation).TryComp<GridSpawnComponent>(out var spawns, SEntMan.ComponentFactory));
            Assert.That(spawns!.Groups["mining"].AddComponents.Keys, Does.Contain(SEntMan.ComponentFactory.GetComponentName<MiningShuttleComponent>()));
        });
    }

    private EntityUid SpawnGrid(Vector2 position)
    {
        var maps = SEntMan.System<SharedMapSystem>();
        var grid = maps.CreateGridEntity(MapData.MapId);
        for (var x = 0; x < 3; x++)
        {
            maps.SetTile(grid.Owner, grid.Comp, new Vector2i(x, 0), new Tile(1));
        }

        SEntMan.System<SharedTransformSystem>().SetWorldPosition(grid, position);
        return grid;
    }

    private void AssertPointsAt(string prefix, NavigationAlertLayers layer, EntityUid target)
    {
        var eyes = Client.ResolveDependency<IEyeManager>();
        var transform = CEntMan.System<SharedTransformSystem>();
        var grid = ToClient(target);
        var center = Vector2.Transform(CEntMan.GetComponent<MapGridComponent>(grid).LocalAABB.Center, transform.GetWorldMatrix(grid));
        var offset = center - transform.GetWorldPosition(CPlayer);

        Assert.Multiple(() =>
        {
            for (var degrees = 0; degrees < 360; degrees += 35)
            {
                eyes.CurrentEye.Rotation = Angle.FromDegrees(degrees);
                eyes.CurrentEye.GetViewMatrix(out var view, Vector2.One);
                var onScreen = Vector2.Normalize(Vector2.TransformNormal(offset, view));

                // Arrow 0 points down and every next one is turned counterclockwise.
                var expected = Enumerable.Range(0, Directions)
                    .MaxBy(i => Vector2.Dot(onScreen, new Angle(i * Math.Tau / Directions).ToWorldVec()));
                Assert.That(GetArrow(layer), Is.EqualTo($"{prefix}{expected}"), $"Camera turned by {degrees} degrees.");
            }
        });
    }

    private string GetArrow(NavigationAlertLayers layer)
    {
        var alert = CProtoMan.Index(CEntMan.GetComponent<NavigationAlertComponent>(CPlayer).Alert);
        var view = CEntMan.Spawn(alert.AlertViewEntity, MapCoordinates.Nullspace);
        UiMan.GetUIController<AlertsUIController>().UpdateAlertSpriteEntity(view, alert);

        var sprites = CEntMan.System<SpriteSystem>();
        var state = sprites.LayerGetRsiState(view, sprites.LayerMapGet(view, layer)).Name;
        CEntMan.DeleteEntity(view);
        return state!;
    }
}
