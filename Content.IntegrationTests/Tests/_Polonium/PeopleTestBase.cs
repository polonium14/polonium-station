#nullable enable
#pragma warning disable RA0002
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Tests.Helpers;
using Content.Server.Atmos.Components;
using Content.Server.Body.Components;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Actions.Events;
using Content.Shared.Chat;
using Content.Shared.Implants;
using Content.Shared.Mind;
using Content.Shared.Radio;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Reflection;

namespace Content.IntegrationTests.Tests._Polonium;

/// <summary>
/// Helpers for antagonists that deal with people who have players behind them.
/// </summary>
public abstract class PeopleTestBase : GameTest
{
    public override PoolSettings PoolSettings => new() { Connected = true, Dirty = true, DummyTicker = false, InLobby = true };

    /// <summary>
    /// Shared by all tests, because only one system can listen to an event on a test listener.
    /// </summary>
    protected sealed class RadioListenerSystem : TestListenerSystem<RadioReceiveEvent>;

    protected EntityUid Grid;

    protected SharedMindSystem Minds => SEntMan.System<SharedMindSystem>();

    /// <summary>
    /// Makes a grid out of one row of tiles and lets the players in.
    /// </summary>
    protected async Task<ICommonSession[]> SetupRow(int tiles, int players)
    {
        var map = await Pair.CreateTestMap();
        var sessions = await Server.AddDummySessions(players);
        // A session that ends before the server has finished letting it in throws.
        await RunTicksSync(10);
        await Server.WaitPost(() =>
        {
            Grid = map.Grid.Owner;
            var maps = SEntMan.System<SharedMapSystem>();
            for (var x = 0; x < tiles; x++)
                maps.SetTile(Grid, map.Grid.Comp, new Vector2i(x, 0), map.Tile.Tile);
        });

        return sessions;
    }

    protected EntityCoordinates Tile(float x)
    {
        return new EntityCoordinates(Grid, new Vector2(x + 0.5f, 0.5f));
    }

    protected EntityUid Human(float x, string name, ICommonSession? session)
    {
        var human = SSpawnAtPosition("MobHuman", Tile(x));
        SEntMan.RemoveComponent<BarotraumaComponent>(human);
        SEntMan.RemoveComponent<RespiratorComponent>(human);
        SEntMan.System<MetaDataSystem>().SetEntityName(human, name);
        GiveMind(human, name, session);
        return human;
    }

    protected EntityUid GiveMind(EntityUid uid, string name, ICommonSession? session)
    {
        var mind = Minds.CreateMind(session?.UserId, name);
        Minds.TransferTo(mind, uid);
        return mind;
    }

    protected Func<List<EntitySpokeEvent>> Listen(EntityUid speaker)
    {
        SEntMan.EnsureComponent<TestListenerComponent>(speaker);
        var type = Server.Resolve<IReflectionManager>().GetAllChildren<TestListenerSystem<EntitySpokeEvent>>().Single();
        var listener = (TestListenerSystem<EntitySpokeEvent>) SEntMan.EntitySysManager.GetEntitySystem(type);
        return () => listener.GetEvents(speaker).ToList();
    }

    protected void Say(EntityUid speaker, string message, InGameICChatType type = InGameICChatType.Speak)
    {
        SEntMan.System<SharedChatSystem>().TrySendInGameICMessage(speaker, message, type, ChatTransmitRange.Normal);
    }

    /// <summary>
    /// Uses an action the way the game does: checked, performed and paid for.
    /// </summary>
    protected bool Use(EntityUid user, EntProtoId id, EntityUid? target = null)
    {
        var actions = SEntMan.System<SharedActionsSystem>();
        var action = SComp<ActionsComponent>(user).Actions.Single(action => SComp<MetaDataComponent>(action).EntityPrototype?.ID == id.Id);
        var attempt = new ActionAttemptEvent(user, target);
        SEntMan.EventBus.RaiseLocalEvent(action, ref attempt);
        if (attempt.Cancelled)
            return false;

        var ev = actions.GetEvent(action)!;
        if (target is { } entity)
        {
            if (!actions.ValidateEntityTarget(user, entity, (action, SComp<EntityTargetActionComponent>(action))))
                return false;

            ((EntityTargetActionEvent) ev).Target = entity;
        }

        ev.Handled = false;
        actions.PerformAction(user, (action, SComp<ActionComponent>(action)), ev);
        return ev.Handled;
    }

    protected void Shield(EntityUid person)
    {
        Assert.That(SEntMan.System<SharedSubdermalImplantSystem>().AddImplant(person, "MindShieldImplant"), Is.Not.Null);
    }

    protected void MoveTo(EntityUid uid, float x)
    {
        SEntMan.System<SharedTransformSystem>().SetCoordinates(uid, Tile(x));
    }
}
