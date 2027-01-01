#nullable enable
#pragma warning disable RA0002
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._Polonium.Infiltrator;
using Content.Server.Atmos.EntitySystems;
using Content.Server.GameTicking;
using Content.Server.Mind;
using Content.Server.Objectives.Components;
using Content.Server.Power.Components;
using Content.Server.Roles;
using Content.Server.RoundEnd;
using Content.Server.Shuttles.Components;
using Content.Shared._Polonium.Infiltrator;
using Content.Shared.Access.Systems;
using Content.Shared.Atmos;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.GameTicking;
using Content.Shared.GameTicking.Prototypes;
using Content.Shared.Implants.Components;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.NPC.Prototypes;
using Content.Shared.NPC.Systems;
using Content.Shared.Objectives.Systems;
using Content.Shared.Shuttles.Components;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Station.Components;
using Content.Shared.Store.Components;
using Content.Shared.Trigger.Components.Effects;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Infiltrator;

/// <summary>
/// The whole way of an infiltration team: the start in the base, the cruiser, the objectives and the result,
/// and above all that nobody the team took away stays off the station for good.
/// </summary>
[TestFixture]
[TestOf(typeof(InfiltratorRuleSystem))]
public sealed class InfiltratorTest : GameTest
{
    private const int TeamSize = 3;
    private const string Human = "MobHuman";

    private static readonly ProtoId<NpcFactionPrototype> Syndicate = "Syndicate";
    private static readonly ProtoId<Content.Shared.StatusIcon.JobIconPrototype> ScientistIcon = "JobIconScientist";

    [TestPrototypes]
    private const string Prototypes = @"
- type: entity
  parent: Infiltrators
  id: TestInfiltrators
  components:
  - type: GameRule
    minPlayers: 0
  - type: InfiltratorRule
    objectivesDelay: 1
    checkInterval: 0.5

- type: entity
  parent: InfiltratorsMode
  id: TestInfiltratorsKidnapping
  components:
  - type: GameRule
    minPlayers: 0
  - type: InfiltratorRule
    objectivesDelay: 1
    checkInterval: 0.5
    captiveTime: 6
    abandonedCaptiveTime: 3
    majorObjectives:
    - InfiltratorKidnapObjective
    minMajorObjectives: 1
    maxMajorObjectives: 1
    minMinorObjectives: 0
    maxMinorObjectives: 0

- type: entity
  parent: AiHijackDevice
  id: TestAiHijackDevice
  components:
  - type: AiHijackDevice
    attachDelay: 0.5
    detachDelay: 0.5
    hijackTime: 3
    warningInterval: 1

- type: gamePreset
  id: TestInfiltrators
  name: infiltration-title
  description: infiltration-description
  rules:
  - TestInfiltrators

- type: gamePreset
  id: TestInfiltratorsKidnapping
  name: infiltration-title
  description: infiltration-description
  rules:
  - TestInfiltratorsKidnapping
";

    public override PoolSettings PoolSettings => new()
    {
        Dirty = true,
        DummyTicker = false,
        Connected = true,
        InLobby = true,
    };

    [Test]
    public async Task TeamStartsInTheBaseWithSharedGear()
    {
        var rule = await StartRound("TestInfiltrators");
        var agents = await GetAgents(rule);
        await RunSeconds(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(agents, Has.Count.EqualTo(TeamSize));
            Assert.That(rule.Comp.BaseMap, Is.Not.Null);
            Assert.That(rule.Comp.BaseGrid, Is.Not.Null);
            Assert.That(rule.Comp.Shuttle, Is.Not.Null);
            Assert.That(rule.Comp.Store, Is.Not.Null);
            Assert.That(rule.Comp.Objectives, Is.Not.Empty);

            // The store is one for everybody and every agent brings their own share.
            var store = SEntMan.GetComponent<StoreComponent>(rule.Comp.Store!.Value);
            Assert.That(store.Balance["Telecrystal"], Is.EqualTo(FixedPoint2.New(rule.Comp.TelecrystalsPerAgent * TeamSize)));

            var minds = Server.System<MindSystem>();
            foreach (var agent in agents)
            {
                Assert.That(SEntMan.GetComponent<TransformComponent>(agent).MapUid, Is.EqualTo(rule.Comp.BaseMap));
                Assert.That(Server.System<NpcFactionSystem>().IsMember(agent, Syndicate));
                Assert.That(SEntMan.HasComponent<InfiltratorLocatorComponent>(agent));

                var mind = minds.GetMind(agent)!.Value;
                Assert.That(Server.System<RoleSystem>().MindHasRole<InfiltratorRoleComponent>(mind));
                Assert.That(SEntMan.GetComponent<MindComponent>(mind).Objectives, Is.EquivalentTo(rule.Comp.Objectives));

                Assert.That(GetImplants<RemoteStoreComponent>(agent).Single().Comp.Store, Is.EqualTo(rule.Comp.Store));
                Assert.That(GetImplants<SubdermalImplantComponent>(agent).Count(), Is.EqualTo(3), "store, radio and acidifier");
            }
        });
    }

    [Test]
    public async Task BaseAndCruiserAreReadyToUse()
    {
        var rule = await StartRound("TestInfiltrators");
        var agents = await GetAgents(rule);
        await RunSeconds(30);

        await Server.WaitAssertion(() =>
        {
            var baseGrid = rule.Comp.BaseGrid!.Value;
            var shuttle = rule.Comp.Shuttle!.Value;
            var atmosphere = Server.System<AtmosphereSystem>();
            Assert.That(IsDockedTo(shuttle, baseGrid), "the cruiser waits docked to the base");
            Assert.That(SEntMan.GetComponent<IFFComponent>(shuttle).Flags.HasFlag(IFFFlags.Hide));

            foreach (var agent in agents)
            {
                Assert.That(Server.System<DamageableSystem>().GetTotalDamage(agent), Is.EqualTo(FixedPoint2.Zero));
                var air = atmosphere.GetContainingMixture(agent);
                Assert.That(air?.Pressure, Is.EqualTo(Atmospherics.OneAtmosphere).Within(10f));
            }

            Assert.Multiple(() =>
            {
                var receivers = SEntMan.EntityQueryEnumerator<ApcPowerReceiverComponent, TransformComponent>();
                while (receivers.MoveNext(out var uid, out var receiver, out var xform))
                {
                    if (xform.GridUid == baseGrid || xform.GridUid == shuttle)
                        Assert.That(receiver.Powered || !receiver.NeedsPower, $"{SEntMan.ToPrettyString(uid)} at {xform.LocalPosition} has no power");
                }

                var thrusters = SEntMan.EntityQueryEnumerator<ThrusterComponent, TransformComponent>();
                while (thrusters.MoveNext(out var uid, out var thruster, out var xform))
                {
                    if (xform.GridUid == shuttle)
                        Assert.That(thruster.IsOn, $"{SEntMan.ToPrettyString(uid)} at {xform.LocalPosition} does not work");
                }
            });
        });
    }

    [Test]
    public async Task CruiserFliesThereAndBack()
    {
        var rule = await StartRound("TestInfiltratorsKidnapping");
        var agents = await GetAgents(rule);
        var system = Server.System<InfiltratorShuttleSystem>();
        var shuttle = rule.Comp.Shuttle!.Value;

        await Server.WaitAssertion(() =>
        {
            // The ground of a planet is a grid too, and it must not count as an obstacle.
            var ground = SEntMan.GetComponent<TransformComponent>(GetStationGrid()).MapUid!.Value;
            SEntMan.EnsureComponent<MapGridComponent>(ground);
            Assert.That(system.CanReturn(rule), Is.False, "it is already in the base");
            Assert.That(system.TryCall(rule, agents[0]));
        });
        await RunUntil(() => system.CanReturn(rule), 90);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.GetComponent<TransformComponent>(shuttle).MapUid, Is.EqualTo(SEntMan.GetComponent<TransformComponent>(GetStationGrid()).MapUid), "next to the station and not at Central Command");
        });

        // Somebody who got stuck on the cruiser in space does not have to wait for the team.
        var target = SEntMan.GetComponent<InfiltratorKidnapConditionComponent>(rule.Comp.Objectives.Single()).Body;
        var visitor = (await GetCrew()).Single(uid => uid != target);
        await MoveTo(visitor, shuttle);
        await RunSeconds(3);
        await Server.WaitAssertion(() => Assert.That(IsHeld(rule, visitor)));
        await RunSeconds(5);
        await Server.WaitAssertion(() => AssertOnStation(visitor));

        await RunUntil(() => system.TryReturn(rule, agents[0]), 90);
        await RunUntil(() => system.CanCall(rule), 90);
        await Server.WaitAssertion(() => Assert.That(IsDockedTo(shuttle, rule.Comp.BaseGrid!.Value)));
    }

    [Test]
    public async Task KidnappingEndsWithTheReturnOfTheVictim()
    {
        var rule = await StartRound("TestInfiltratorsKidnapping");
        var agents = await GetAgents(rule);
        await RunUntil(() => rule.Comp.Objectives.Count > 0, 10);
        var objective = rule.Comp.Objectives.Single();
        var kidnap = SEntMan.GetComponent<InfiltratorKidnapConditionComponent>(objective);
        var victim = kidnap.Body!.Value;
        Assert.That(agents, Does.Not.Contain(victim));

        // One agent went out, so the mission can end when everybody is back.
        await MoveTo(agents[0], GetStationGrid());
        await RunSeconds(1);
        await MoveTo(victim, rule.Comp.Shuttle!.Value);
        await RunSeconds(3);
        await Server.WaitAssertion(() =>
        {
            Assert.That(kidnap.Progress, Is.GreaterThan(0f).And.LessThan(1f));
            Assert.That(IsHeld(rule, victim));
        });

        // Taking them away from the cruiser starts the questioning over.
        await MoveTo(victim, GetStationGrid());
        await RunSeconds(1);
        await Server.WaitAssertion(() => Assert.That(kidnap.Progress, Is.Zero));

        await MoveTo(victim, rule.Comp.Shuttle!.Value);
        await RunSeconds(8);
        await Server.WaitAssertion(() =>
        {
            Assert.That(GetProgress(agents[0], objective), Is.EqualTo(1f));
            AssertOnStation(victim);
            Assert.That(rule.Comp.Finished, Is.False, "one agent is still on the station");
        });

        await MoveTo(agents[0], rule.Comp.BaseGrid!.Value);
        await RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(rule.Comp.Finished);
            Assert.That(Server.System<InfiltratorRuleSystem>().GetResult(rule), Is.EqualTo(InfiltratorResult.AllComplete));
            Assert.That(Server.System<RoundEndSystem>().IsRoundEndRequested(), "the preset ends together with the mission");

            // The result is final, whatever happens to the team later.
            foreach (var agent in agents)
            {
                Server.System<MobStateSystem>().ChangeMobState(agent, MobState.Dead);
            }

            Assert.That(Server.System<InfiltratorRuleSystem>().GetResult(rule), Is.EqualTo(InfiltratorResult.AllComplete));
        });
    }

    [Test]
    public async Task CaptivesComeBackWhenTheTeamDies()
    {
        var rule = await StartRound("TestInfiltratorsKidnapping");
        var agents = await GetAgents(rule);
        await RunUntil(() => rule.Comp.Objectives.Count > 0, 10);
        var victim = SEntMan.GetComponent<InfiltratorKidnapConditionComponent>(rule.Comp.Objectives.Single()).Body!.Value;

        await MoveTo(victim, rule.Comp.Shuttle!.Value);
        await RunSeconds(1);
        await Server.WaitPost(() =>
        {
            // One body has to stay in one piece to get back up later.
            SEntMan.DeleteEntity(GetImplants<GibOnTriggerComponent>(agents[0]).Single());
            foreach (var agent in agents)
            {
                Server.System<MobStateSystem>().ChangeMobState(agent, MobState.Dead);
            }
        });
        await RunSeconds(2);
        await Server.WaitAssertion(() => Assert.That(IsHeld(rule, victim), "there is a moment to look around first"));
        await RunSeconds(4);
        await Server.WaitAssertion(() =>
        {
            AssertOnStation(victim);
            Assert.That(Server.System<InfiltratorRuleSystem>().GetResult(rule), Is.EqualTo(InfiltratorResult.AllDead));
            Assert.That(rule.Comp.Finished, Is.False);
        });

        // The questioning goes on if an agent gets back up.
        var objective = rule.Comp.Objectives.Single();
        await Server.WaitPost(() => Server.System<MobStateSystem>().ChangeMobState(agents[0], MobState.Alive));
        await MoveTo(victim, rule.Comp.Shuttle!.Value);
        await RunSeconds(3);
        await Server.WaitAssertion(() => Assert.That(GetProgress(agents[0], objective), Is.GreaterThan(0f)));

        // A dead team gets no credit for a target who is gone for good.
        await Server.WaitPost(() =>
        {
            Server.System<MobStateSystem>().ChangeMobState(agents[0], MobState.Dead);
            SEntMan.DeleteEntity(victim);
        });
        await RunSeconds(2);
        await Server.WaitAssertion(() => Assert.That(SEntMan.GetComponent<InfiltratorObjectiveComponent>(objective).Frozen, Is.Null));
    }

    [Test]
    public async Task CaptivesComeBackWhenTheRuleIsEnded()
    {
        var rule = await StartRound("TestInfiltratorsKidnapping");
        await RunUntil(() => rule.Comp.Objectives.Count > 0, 10);
        var victim = SEntMan.GetComponent<InfiltratorKidnapConditionComponent>(rule.Comp.Objectives.Single()).Body!.Value;

        await MoveTo(victim, rule.Comp.BaseGrid!.Value);
        await RunSeconds(1);
        await Server.WaitAssertion(() =>
        {
            Assert.That(IsHeld(rule, victim));
            Assert.That(Server.System<ServerGameTicker>().EndGameRule(rule.Owner));
            AssertOnStation(victim);
        });
    }

    [Test]
    public async Task EquipmentWorksOnlyForItsOwnTeam()
    {
        var rule = await StartRound("TestInfiltrators");
        await RunUntil(() => rule.Comp.Objectives.Count > 0, 10);
        await Server.WaitAssertion(() =>
        {
            var system = Server.System<InfiltratorObjectiveSystem>();
            var other = SEntMan.SpawnEntity(null, MapCoordinates.Nullspace);
            var ours = SEntMan.SpawnEntity("InfiltratorEnergyObjective", MapCoordinates.Nullspace);
            var theirs = SEntMan.SpawnEntity("InfiltratorEnergyObjective", MapCoordinates.Nullspace);
            SEntMan.GetComponent<InfiltratorEnergyConditionComponent>(ours).Energy = 1000f;
            SEntMan.GetComponent<InfiltratorEnergyConditionComponent>(theirs).Energy = 1000f;

            var before = SEntMan.EntityQuery<InfiltratorPowerSinkComponent>().Select(sink => sink.Owner).ToHashSet();
            system.Setup(theirs, other, rule.Comp.BaseMap);
            var sink = SEntMan.EntityQuery<InfiltratorPowerSinkComponent>().Select(comp => comp.Owner).Single(uid => !before.Contains(uid));
            system.Setup(ours, rule, rule.Comp.BaseMap);

            Assert.That(system.AddEnergy(sink, 500f));
            Assert.That(SEntMan.GetComponent<InfiltratorEnergyConditionComponent>(theirs).Drained, Is.EqualTo(500f));
            Assert.That(SEntMan.GetComponent<InfiltratorEnergyConditionComponent>(ours).Drained, Is.Zero);
        });
    }

    [Test]
    public async Task DeadAndHiddenCaptivesComeBackFromTheBase()
    {
        var rule = await StartRound("TestInfiltratorsKidnapping");
        await RunUntil(() => rule.Comp.Objectives.Count > 0, 10);
        var objective = rule.Comp.Objectives.Single();
        var victim = SEntMan.GetComponent<InfiltratorKidnapConditionComponent>(objective).Body!.Value;
        var visitor = (await GetCrew()).Single(uid => uid != victim);

        // The victim is dead and locked up, the visitor sits in the base for no reason.
        EntityUid locker = default;
        await MoveTo(victim, rule.Comp.BaseGrid!.Value);
        await MoveTo(visitor, rule.Comp.BaseGrid!.Value);
        await Server.WaitPost(() =>
        {
            Server.System<MobStateSystem>().ChangeMobState(victim, MobState.Dead);
            locker = SEntMan.SpawnEntity("ClosetSteelBase", SEntMan.GetComponent<TransformComponent>(victim).Coordinates);
            var containers = Server.System<SharedContainerSystem>();
            Assert.That(containers.Insert(victim, containers.GetContainer(locker, "entity_storage")));
        });
        await RunSeconds(9);

        await Server.WaitAssertion(() =>
        {
            AssertOnStation(victim);
            AssertOnStation(visitor);
            Assert.That(GetProgress((SEntMan.EntityQuery<InfiltratorComponent>().First()).Owner, objective), Is.Zero, "a dead body has nothing to say");
        });
    }

    [Test]
    public async Task HijackedAiServesTheSyndicate()
    {
        var rule = await StartRound("TestInfiltrators");
        var agents = await GetAgents(rule);
        EntityUid core = default, otherCore = default, ai = default, device = default;
        await Server.WaitPost(() =>
        {
            var coords = CentreOf(rule.Comp.BaseGrid!.Value);
            core = SEntMan.SpawnEntity("PlayerStationAiEmpty", coords);
            otherCore = SEntMan.SpawnEntity("PlayerStationAiEmpty", coords);
            ai = SEntMan.SpawnEntity("StationAiBrain", coords);
            MoveAi(core);
        });

        await PlugIn();
        await RunSeconds(1);
        await Server.WaitAssertion(() => Assert.That(SEntMan.HasComponent<AiHijackInProgressComponent>(core)));

        // Moving the AI out saves it.
        await Server.WaitPost(() => MoveAi(otherCore));
        await RunSeconds(1);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<AiHijackInProgressComponent>(core), Is.False);
            Assert.That(SEntMan.EntityExists(device), "the device falls off and can be used again");
            MoveAi(core);
            SEntMan.DeleteEntity(device);
        });

        await PlugIn();
        await RunSeconds(5);
        await Server.WaitAssertion(() =>
        {
            var laws = Server.System<Content.Server.Silicons.Laws.SiliconLawSystem>().GetLaws(ai);
            Assert.That(laws.Laws.MinBy(law => law.Order)!.LawString, Is.EqualTo(Server.ResolveDependency<ILocalizationManager>().GetString("ai-hijack-law")));
            Assert.That(SEntMan.HasComponent<AiHijackInProgressComponent>(core), Is.False);
        });

        return;

        void MoveAi(EntityUid target)
        {
            var containers = Server.System<SharedContainerSystem>();
            Assert.That(containers.Insert(ai, containers.GetContainer(target, StationAiCoreComponent.Container)));
        }

        async Task PlugIn()
        {
            await MoveTo(agents[0], rule.Comp.BaseGrid!.Value);
            await Server.WaitPost(() =>
            {
                device = SEntMan.SpawnEntity("TestAiHijackDevice", SEntMan.GetComponent<TransformComponent>(agents[0]).Coordinates);
                var hands = Server.System<Content.Shared.Hands.EntitySystems.SharedHandsSystem>();
                hands.TryDrop(agents[0], checkActionBlocker: false);
                Assert.That(hands.TryPickupAnyHand(agents[0], device, checkActionBlocker: false));
                Server.System<SharedInteractionSystem>().InteractUsing(agents[0], device, core, SEntMan.GetComponent<TransformComponent>(core).Coordinates, false, false);
            });
        }
    }

    [Test]
    public async Task PowerSinkFillsTheEnergyObjective()
    {
        var rule = await StartRound("TestInfiltrators");
        await RunUntil(() => rule.Comp.Objectives.Count > 0, 10);
        await Server.WaitPost(() =>
        {
            var objective = rule.Comp.Objectives.Cast<EntityUid?>().FirstOrDefault(SEntMan.HasComponent<InfiltratorEnergyConditionComponent>);
            if (objective == null)
            {
                var leader = Server.System<Content.Shared.Antag.AntagSelectionSystem>().GetAntagMinds(rule.Owner).First();
                Assert.That(Server.System<InfiltratorRuleSystem>().TryGiveObjective(rule, leader, "InfiltratorEnergyObjective"));
                objective = rule.Comp.Objectives.Last();
            }

            SEntMan.GetComponent<InfiltratorEnergyConditionComponent>(objective.Value).Energy = 20_000f;
        });

        await Server.WaitAssertion(() =>
        {
            var sinks = SEntMan.EntityQuery<InfiltratorPowerSinkComponent>().ToList();
            Assert.That(sinks, Is.Not.Empty, "the objective comes with its equipment");

            // On the high voltage cable behind the generators of the base, which is not the station yet.
            var generators = SEntMan.EntityQueryEnumerator<PowerSupplierComponent, TransformComponent>();
            while (generators.MoveNext(out _, out var xform))
            {
                if (xform.GridUid != rule.Comp.BaseGrid)
                    continue;

                var sink = sinks[0].Owner;
                var transform = Server.System<SharedTransformSystem>();
                transform.SetCoordinates(sink, xform.Coordinates);
                Assert.That(transform.AnchorEntity(sink));
                return;
            }

            Assert.Fail("the base has no generators");
        });

        await RunSeconds(5);
        await Server.WaitAssertion(() =>
        {
            var objective = rule.Comp.Objectives.First(SEntMan.HasComponent<InfiltratorEnergyConditionComponent>);
            Assert.That(SEntMan.GetComponent<InfiltratorEnergyConditionComponent>(objective).Drained, Is.Zero, "the team cannot steal from itself");

            // The test station has no power, so the grid of the base joins it.
            Assert.That(Server.System<Content.Server.Station.Systems.ServerStationSystem>().TryGetRandomStation<StationEventEligibleComponent>(out var station));
            Server.System<Content.Server.Station.Systems.ServerStationSystem>().AddGridToStation(station!.Value.Owner, rule.Comp.BaseGrid!.Value);
        });

        await RunUntil(() => SEntMan.EntityQuery<InfiltratorPowerSinkComponent>().Any(sink => sink.Finished), 20);
        await Server.WaitAssertion(() =>
        {
            var objective = rule.Comp.Objectives.First(SEntMan.HasComponent<InfiltratorEnergyConditionComponent>);
            Assert.That(SEntMan.GetComponent<InfiltratorObjectiveComponent>(objective).Frozen, Is.EqualTo(1f));
        });
    }

    [Test]
    public async Task UplinkServicesWork()
    {
        var rule = await StartRound("TestInfiltrators");
        var agent = (await GetAgents(rule))[0];
        await RunSeconds(1);

        await Server.WaitAssertion(() =>
        {
            var cards = Server.System<SharedIdCardSystem>();
            Assert.That(cards.TryFindIdCard(agent, out var card), "the PDA comes with an agent ID");
            Assert.That(cards.TryChangeFullName(card!.Value, "Jan Testowy", card.Value.Comp));

            var records = CountRecords();
            var spoof = new InfiltratorManifestSpoofEvent();
            SEntMan.EventBus.RaiseLocalEvent(agent, spoof);
            Assert.That(CountRecords(), Is.EqualTo(records + 1));

            // An agent ID only pretends to have a job, its menu changes the icon and the title.
            Assert.That(cards.TryChangeFullName(card.Value, "Anna Testowa", card.Value.Comp));
            Assert.That(cards.TryChangeJobIcon(card.Value, Server.ProtoMan.Index(ScientistIcon), card.Value.Comp));
            SEntMan.EventBus.RaiseLocalEvent(agent, new InfiltratorManifestSpoofEvent());
            Assert.That(GetRecords().Single(record => record.Name == "Anna Testowa").JobPrototype, Is.EqualTo("Scientist"));
        });

        int CountRecords()
        {
            return GetRecords().Count;
        }

        List<Content.Shared.StationRecords.GeneralStationRecord> GetRecords()
        {
            var system = Server.System<Content.Shared.StationRecords.Systems.StationRecordsSystem>();
            var found = new List<Content.Shared.StationRecords.GeneralStationRecord>();
            var query = SEntMan.EntityQueryEnumerator<Content.Shared.StationRecords.Components.StationRecordsComponent>();
            while (query.MoveNext(out var uid, out var comp))
            {
                found.AddRange(system.GetRecordsOfType<Content.Shared.StationRecords.GeneralStationRecord>((uid, comp)).Select(record => record.Item2));
            }

            return found;
        }
    }

    #region Helpers

    private async Task<Entity<InfiltratorRuleComponent>> StartRound(string preset)
    {
        var ticker = Server.System<ServerGameTicker>();
        var dummies = await Server.AddDummySessions(TeamSize + 1);
        await RunTicksSync(5);

        // The player stays in the crew together with one dummy.
        foreach (var dummy in dummies.Take(TeamSize))
        {
            await Pair.SetAntagPreference("Infiltrator", true, dummy.UserId);
        }

        ticker.ToggleReadyAll(true);
        await Pair.WaitCommand($"forcepreset {preset}");
        await RunTicksSync(10);
        Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.InRound));

        // The round has started, and a forced preset would leak into the next test that gets this pooled server.
        await Server.WaitPost(() => ticker.SetGamePreset((GamePresetPrototype?) null));

        Entity<InfiltratorRuleComponent> rule = default;
        await Server.WaitPost(() =>
        {
            var query = SEntMan.EntityQueryEnumerator<InfiltratorRuleComponent>();
            Assert.That(query.MoveNext(out var uid, out var comp), "the rule did not start");
            rule = (uid, comp!);
        });
        return rule;
    }

    private async Task<List<EntityUid>> GetAgents(Entity<InfiltratorRuleComponent> rule)
    {
        List<EntityUid> agents = new();
        await Server.WaitPost(() => agents = Server.System<InfiltratorRuleSystem>().GetLivingAgents(rule).ToList());
        return agents;
    }

    private async Task<List<EntityUid>> GetCrew()
    {
        List<EntityUid> crew = new();
        await Server.WaitPost(() =>
        {
            crew = Server.ResolveDependency<ISharedPlayerManager>().Sessions
                .Select(session => session.AttachedEntity)
                .OfType<EntityUid>()
                .Where(uid => !SEntMan.HasComponent<InfiltratorComponent>(uid))
                .ToList();
        });
        return crew;
    }

    private async Task RunUntil(Func<bool> condition, int seconds)
    {
        var done = false;
        for (var i = 0; i < seconds && !done; i++)
        {
            await RunSeconds(1);
            await Server.WaitPost(() => done = condition());
        }

        Assert.That(done, $"still waiting after {seconds} seconds");
    }

    private EntityUid GetStationGrid()
    {
        // Central Command is a station too, so not just any of them.
        var stations = Server.System<Content.Server.Station.Systems.ServerStationSystem>();
        Assert.That(stations.TryGetRandomStation<StationEventEligibleComponent>(out var station));
        return stations.GetLargestGrid(station!.Value.Owner)!.Value;
    }

    private EntityCoordinates CentreOf(EntityUid grid)
    {
        // The middle of the bounds is a floor on the cruiser and in the base, the test station has only a few tiles.
        var comp = SEntMan.GetComponent<MapGridComponent>(grid);
        var map = Server.System<SharedMapSystem>();
        var tile = map.GetAllTiles(grid, comp).MinBy(t => Vector2.Distance(t.GridIndices, comp.LocalAABB.Center));
        return map.GridTileToLocal(grid, comp, tile.GridIndices);
    }

    private async Task MoveTo(EntityUid uid, EntityUid grid)
    {
        await Server.WaitPost(() => Server.System<SharedTransformSystem>().SetCoordinates(uid, CentreOf(grid)));
    }

    private bool IsHeld(Entity<InfiltratorRuleComponent> rule, EntityUid uid)
    {
        var xform = SEntMan.GetComponent<TransformComponent>(uid);
        return xform.MapUid == rule.Comp.BaseMap || xform.GridUid == rule.Comp.Shuttle;
    }

    private void AssertOnStation(EntityUid uid)
    {
        var xform = SEntMan.GetComponent<TransformComponent>(uid);
        Assert.That(xform.GridUid, Is.EqualTo(GetStationGrid()), $"{SEntMan.ToPrettyString(uid)} should be back on the station");
        Assert.That(xform.ParentUid, Is.EqualTo(xform.GridUid), "not inside of anything");
    }

    private bool IsDockedTo(EntityUid shuttle, EntityUid grid)
    {
        var query = SEntMan.EntityQueryEnumerator<DockingComponent, TransformComponent>();
        while (query.MoveNext(out _, out var dock, out var xform))
        {
            if (xform.GridUid == shuttle
                && dock.DockedWith is { } other
                && SEntMan.GetComponent<TransformComponent>(other).GridUid == grid)
            {
                return true;
            }
        }

        return false;
    }

    private float GetProgress(EntityUid agent, EntityUid objective)
    {
        var mind = Server.System<MindSystem>().GetMind(agent)!.Value;
        return Server.System<SharedObjectivesSystem>().GetProgress(objective, (mind, SEntMan.GetComponent<MindComponent>(mind))) ?? 0f;
    }

    private IEnumerable<Entity<T>> GetImplants<T>(EntityUid agent) where T : IComponent
    {
        foreach (var implant in SEntMan.GetComponent<ImplantedComponent>(agent).ImplantContainer.ContainedEntities)
        {
            if (SEntMan.TryGetComponent<T>(implant, out var comp))
                yield return (implant, comp);
        }
    }

    #endregion
}
