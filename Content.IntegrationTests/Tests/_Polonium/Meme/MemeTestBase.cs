#nullable enable
#pragma warning disable RA0002
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Tests.Helpers;
using Content.Server._Polonium.Meme;
using Content.Server.Atmos.Components;
using Content.Server.Body.Components;
using Content.Shared._Polonium.Meme;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Actions.Events;
using Content.Shared.Body.Systems;
using Content.Shared.Chat;
using Content.Shared.Chemistry.Components;
using Content.Shared.Dataset;
using Content.Shared.Implants;
using Content.Shared.Mind;
using Content.Shared.Roles;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Reflection;

namespace Content.IntegrationTests.Tests._Polonium.Meme;

/// <summary>
/// A row of people with players behind them and an anomaly in the head of the first one.
/// </summary>
public abstract class MemeTestBase : GameTest
{
    public override PoolSettings PoolSettings => new() { Connected = true, Dirty = true, DummyTicker = false, InLobby = true };

    protected EntityUid Grid;
    protected EntityUid Node;
    protected EntityUid Host;
    protected EntityUid Target;
    protected EntityUid Witness;

    protected MemeSystem System => SEntMan.System<MemeSystem>();
    protected SharedMindSystem Minds => SEntMan.System<SharedMindSystem>();
    protected MemeComponent Comp => SComp<MemeComponent>(Node);
    protected Entity<MemeComponent> Anomaly => (Node, Comp);

    protected EntityUid Human(float x, string name, ICommonSession? session)
    {
        var human = SSpawnAtPosition("MobHuman", new EntityCoordinates(Grid, new Vector2(x + 0.5f, 0.5f)));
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

    protected async Task Setup()
    {
        var map = await Pair.CreateTestMap();
        var sessions = await Server.AddDummySessions(4);
        // A session that ends before the server has finished letting it in throws.
        await RunTicksSync(10);
        await Server.WaitPost(() =>
        {
            Grid = map.Grid.Owner;
            var maps = SEntMan.System<SharedMapSystem>();
            for (var x = 0; x < 12; x++)
                maps.SetTile(Grid, map.Grid.Comp, new Vector2i(x, 0), map.Tile.Tile);

            Host = Human(1, "Host Hostowski", sessions[0]);
            Target = Human(2, "Target Targetowski", sessions[1]);
            Witness = Human(3, "Witness Witnesowski", sessions[2]);
            Node = SSpawnAtPosition("MobMemeticAnomaly", new EntityCoordinates(Grid, new Vector2(0.5f, 0.5f)));
            // The goals have tests of their own, elsewhere a random victim would only get in the way.
            Comp.ObjectivesGiven = true;
            Assert.That(System.Enter(Anomaly, Host), Is.True);
            SEntMan.System<SharedRoleSystem>().MindAddRole(GiveMind(Node, "meme", sessions[3]), "MindRoleMeme");
            Comp.Attention = Comp.MaxAttention;
        });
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

    protected string[] NobodysWords()
    {
        return SProtoMan.Index<LocalizedDatasetPrototype>(Comp.TransferPhrases).Values.Select(id => Loc.GetString(id)).ToArray();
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

    protected float Cost(EntProtoId action)
    {
        Assert.That(SProtoMan.Index(action).TryComp<MemeActionComponent>(out var comp, SEntMan.ComponentFactory), Is.True);
        return comp!.Cost;
    }

    protected void Shield(EntityUid person)
    {
        Assert.That(SEntMan.System<SharedSubdermalImplantSystem>().AddImplant(person, "MindShieldImplant"), Is.Not.Null);
    }

    protected void Inject(EntityUid person, float amount)
    {
        Assert.That(SEntMan.System<BloodstreamSystem>().TryAddToBloodstream(person, new Solution("Haloperidol", amount)));
    }

    protected void MoveTo(EntityUid uid, float x)
    {
        SEntMan.System<SharedTransformSystem>().SetCoordinates(uid, new EntityCoordinates(Grid, new Vector2(x + 0.5f, 0.5f)));
    }
}
