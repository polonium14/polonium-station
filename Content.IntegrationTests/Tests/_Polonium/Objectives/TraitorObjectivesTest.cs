#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server._Polonium.Objectives.Traitor;
using Content.Server._Polonium.Photography;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Communications;
using Content.Server.Defusable.Systems;
using Content.Server.GameTicking;
using Content.Server.Nuke;
using Content.Server.Objectives.Components;
using Content.Server.Power.Components;
using Content.Server.Power.EntitySystems;
using Content.Server.Revolutionary.Components;
using Content.Shared._Polonium.Objectives.Traitor;
using Content.Shared.Body;
using Content.Shared.CCVar;
using Content.Shared.Construction;
using Content.Shared.DoAfter;
using Content.Shared.Forensics;
using Content.Shared.Forensics.Components;
using Content.Shared.Forensics.Systems;
using Content.Shared.GameTicking;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Objectives.Components;
using Content.Shared.Objectives.Systems;
using Content.Shared.Radio.Components;
using Content.Shared.Random;
using Content.Shared.Roles;
using Content.Shared.Silicons.StationAi;
using Content.Shared.StationRecords;
using Content.Shared.StationRecords.Components;
using Content.Shared.StationRecords.Systems;
using Content.Shared.Station.Components;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Objectives;

/// <summary>
/// Plays the ported traitor objectives on a real station.
/// </summary>
[TestOf(typeof(ObjectiveItemSystem))]
public sealed class TraitorObjectivesTest : GameTest
{
    private const int Players = 14;

    // these need a job, a player in a rare role or more players than the test has
    private static readonly HashSet<string> MayBeUnavailable =
    [
        "ReplaceCaptainObjective", "KillOnceObjective", "StationAiStealObjective", "HackedLawObjective",
        "PoloniumHijackShuttleObjective", "ClownShoesStealObjective", "MimeMaskStealObjective",
        "KineticAcceleratorStealObjective", "ChefMoustacheStealObjective", "DetectiveRevolverStealObjective",
        "LawyerBadgeStealObjective", "ChiefEngineerBeltStealObjective", "WardenHatStealObjective",
        "SupermatterSliverStealObjective", "SupermatterSabotageObjective",
        "BartenderShotgunStealObjective", "FireAxeTraitorStealObjective", "GoldMedalStealObjective",
        "RiotSuitStealObjective",
    ];

    public override PoolSettings PoolSettings => new()
    {
        Dirty = true,
        DummyTicker = false,
        Connected = true,
        InLobby = true,
    };

    [Test]
    public async Task PlayObjectivesTest()
    {
        var pair = Pair;
        var server = pair.Server;
        var entMan = server.EntMan;
        var ticker = server.System<ServerGameTicker>();
        var objectives = server.System<SharedObjectivesSystem>();
        var items = server.System<ObjectiveItemSystem>();
        var hands = server.System<SharedHandsSystem>();
        var mindSys = server.System<SharedMindSystem>();
        var mobState = server.System<MobStateSystem>();
        var roles = server.System<SharedRoleSystem>();
        var transform = server.System<SharedTransformSystem>();
        var containers = server.System<SharedContainerSystem>();
        var bodies = server.System<BodySystem>();

        server.CfgMan.SetCVar(CCVars.GameMap, PoolManager.TestStation);
        server.CfgMan.SetCVar(CCVars.GridFill, false);
        await server.AddDummySessions(Players);
        await pair.RunTicksSync(5);
        await server.WaitPost(() =>
        {
            ticker.ToggleReadyAll(true);
            ticker.StartRound();
        });
        await pair.RunTicksSync(20);
        Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.InRound));

        var traitor = pair.Player!.AttachedEntity!.Value;
        var minds = new List<Entity<MindComponent>>();
        Entity<MindComponent> mind = default;
        await server.WaitPost(() =>
        {
            Assert.That(mindSys.TryGetMind(traitor, out var mindId, out var mindComp));
            mind = (mindId, mindComp!);
            var query = entMan.EntityQueryEnumerator<MindComponent>();
            while (query.MoveNext(out var uid, out var comp))
            {
                if (uid != mindId && comp.OwnedEntity != null)
                    minds.Add((uid, comp));
            }

            roles.MindAddRole(mind, "MindRoleTraitor", mind.Comp, silent: true);
            roles.MindAddRole(minds[0], "MindRoleTraitor", minds[0].Comp, silent: true);
        });

        // every objective can be given, gets a proper title and starts without progress
        await server.WaitAssertion(() =>
        {
            using (Assert.EnterMultipleScope())
            {
                foreach (var proto in GetPortedObjectives(server.ProtoMan))
                {
                    if (objectives.TryCreateObjective(mind, mind.Comp!, proto) is not { } objective)
                    {
                        Assert.That(MayBeUnavailable, Does.Contain(proto), $"{proto} could not be created");
                        continue;
                    }

                    var meta = entMan.GetComponent<MetaDataComponent>(objective);
                    TestContext.Out.WriteLine($"{proto}: {meta.EntityName} | {meta.EntityDescription}");
                    Assert.That(meta.EntityName, Is.Not.Empty.And.Not.Contains("traitor-").And.Not.Contains("{"), proto);
                    Assert.That(meta.EntityName, Is.Not.EqualTo(proto));
                    Assert.That(meta.EntityDescription, Is.Not.Empty.And.Not.Contains("traitor-objective"), proto);
                    var info = objectives.GetInfo(objective, mind, mind.Comp);
                    Assert.That(info, Is.Not.Null, proto);
                    Assert.That(info!.Value.Progress, proto == "GimmickObjective" ? Is.EqualTo(1f) : Is.Zero, proto);

                    entMan.DeleteEntity(objective);
                }
            }

            // the exchange partner and the backstabbed got an objective too
            while (minds[0].Comp.Objectives.Count > 0)
            {
                Assert.That(mindSys.TryRemoveObjective(minds[0], minds[0].Comp, 0));
            }
        });

        EntityUid Create(string proto)
        {
            var uid = objectives.TryCreateObjective(mind, mind.Comp!, proto);
            Assert.That(uid, Is.Not.Null, proto);
            mindSys.AddObjective(mind, mind.Comp!, uid!.Value);
            return uid.Value;
        }

        float Progress(EntityUid objective) => objectives.GetProgress(objective, mind) ?? -1f;

        EntityUid FindItem<T>(EntityUid objective) where T : IComponent
        {
            var query = entMan.EntityQueryEnumerator<T, ObjectiveItemComponent>();
            while (query.MoveNext(out var uid, out _, out var link))
            {
                if (link.Objective == objective)
                    return uid;
            }

            Assert.Fail($"No {typeof(T).Name} was given");
            return default;
        }

        // the documents work both ways
        await server.WaitAssertion(() =>
        {
            var exchange = Create("DocumentExchangeRedObjective");
            var comp = entMan.GetComponent<DocumentExchangeConditionComponent>(exchange);
            Assert.That(Progress(exchange), Is.Zero);
            Take(comp.Wanted!.Value);
            Assert.That(Progress(exchange), Is.EqualTo(1f));
            entMan.DeleteEntity(comp.Wanted.Value);

            // who already trades with somebody can't be picked again
            roles.MindAddRole(minds[1], "MindRoleTraitor", minds[1].Comp, silent: true);
            for (var i = 0; i < 10; i++)
            {
                var other = entMan.Spawn("DocumentExchangeRedObjective");
                var ev = new ObjectiveAssignedEvent(minds[1], minds[1].Comp);
                entMan.EventBus.RaiseLocalEvent(other, ref ev);
                Assert.That(ev.Cancelled, Is.False);
                Assert.That(entMan.GetComponent<DocumentExchangeConditionComponent>(other).Partner, Is.EqualTo(mind.Owner));
                entMan.DeleteEntity(other);
            }
        });

        // the AI has to be alive on a carried intellicard
        await server.WaitAssertion(() =>
        {
            var objective = entMan.Spawn("StationAiStealObjective");
            var coords = entMan.GetComponent<TransformComponent>(traitor).Coordinates;
            var card = entMan.SpawnAtPosition("Intellicard", coords);
            var ai = entMan.SpawnAtPosition("StationAiBrain", coords);
            var holder = entMan.GetComponent<StationAiHolderComponent>(card);
            Assert.That(containers.Insert(ai, holder.Slot.ContainerSlot!));
            Take(card);
            Assert.That(Progress(objective), Is.Zero, "Nobody plays the AI");
            var aiMind = mindSys.CreateMind(null, "AI");
            mindSys.TransferTo(aiMind, ai, mind: aiMind.Comp);
            Assert.That(Progress(objective), Is.EqualTo(1f));
            entMan.DeleteEntity(card);
            entMan.DeleteEntity(objective);
        });

        void Take(EntityUid item)
        {
            foreach (var held in hands.EnumerateHeld(traitor).ToArray())
            {
                hands.TryDrop(traitor, held, checkActionBlocker: false);
            }

            transform.SetCoordinates(item, entMan.GetComponent<TransformComponent>(traitor).Coordinates);
            Assert.That(hands.TryPickupAnyHand(traitor, item, checkActionBlocker: false), $"{entMan.ToPrettyString(item)} can't be picked up");
        }

        // killing once is remembered, the head and the photo have to be carried
        await server.WaitAssertion(() =>
        {
            var behead = Create("BeheadObjective");
            var comp = entMan.GetComponent<BeheadConditionComponent>(behead);
            var victim = comp.Body!.Value;
            Assert.That(Progress(behead), Is.Zero);
            mobState.ChangeMobState(victim, MobState.Dead);
            Assert.That(Progress(behead), Is.EqualTo(0.5f));
            Assert.That(containers.TryGetContainingContainer(comp.Head!.Value, out var container));
            Assert.That(containers.Remove(comp.Head.Value, container!));
            Take(comp.Head.Value);
            Assert.That(Progress(behead), Is.EqualTo(1f));
        });

        // coming back to life doesn't undo it
        await server.WaitAssertion(() =>
        {
            var victim = minds.First(m => mobState.IsAlive(m.Comp.OwnedEntity!.Value) && m.Owner != minds[0].Owner);
            entMan.EnsureComponent<CommandStaffComponent>(victim.Comp.OwnedEntity!.Value);
            var objective = Create("KillOnceObjective");
            Assert.That(entMan.GetComponent<TargetObjectiveComponent>(objective).Target, Is.EqualTo(victim.Owner));
            Assert.That(Progress(objective), Is.Zero);
            mobState.ChangeMobState(victim.Comp.OwnedEntity.Value, MobState.Dead);
            mobState.ChangeMobState(victim.Comp.OwnedEntity.Value, MobState.Alive);
            Assert.That(Progress(objective), Is.EqualTo(1f));
        });

        // the card has to be on the body and the photo has to show it
        await server.WaitAssertion(() =>
        {
            var cardObjective = Create("CallingCardObjective");
            var body = KillCloneAndGhost(cardObjective);
            Assert.That(Progress(cardObjective), Is.EqualTo(0.5f));
            var card = FindItem<CallingCardComponent>(cardObjective);
            var bag = entMan.GetComponent<TransformComponent>(card).ParentUid;
            if (entMan.HasComponent<ContainerManagerComponent>(bag))
                containers.TryRemoveFromContainer(card);
            Assert.That(containers.Insert(card, containers.EnsureContainer<Container>(body, "test_pocket")));
            Assert.That(Progress(cardObjective), Is.EqualTo(1f));

            var photoObjective = Create("CorpsePhotoObjective");
            var here = entMan.GetComponent<TransformComponent>(traitor).Coordinates;
            var photo = entMan.SpawnAtPosition("PoloniumPhotograph", here);
            Take(photo);
            var target = entMan.GetComponent<TargetObjectiveComponent>(photoObjective).Target!.Value;
            transform.SetCoordinates(entMan.GetComponent<MindComponent>(target).OwnedEntity!.Value, here);

            // what matters is the moment of the shot, not when the picture arrives
            var alive = PressShutter();
            body = KillCloneAndGhost(photoObjective);
            Develop(alive);
            Assert.That(Progress(photoObjective), Is.EqualTo(0.5f), "The target was still alive");
            var dead = PressShutter();
            transform.SetCoordinates(body, here.Offset(new System.Numerics.Vector2(50f, 0f)));
            Develop(dead);
            Assert.That(Progress(photoObjective), Is.EqualTo(1f));

            HashSet<EntityUid> PressShutter()
            {
                var ev = new PhotographShutterEvent(traitor, transform.GetMapCoordinates(traitor), []);
                entMan.EventBus.RaiseEvent(EventSource.Local, ref ev);
                return ev.DeadMinds;
            }

            void Develop(HashSet<EntityUid> deadMinds)
            {
                var ev = new PhotographTakenEvent(photo, deadMinds);
                entMan.EventBus.RaiseEvent(EventSource.Local, ref ev);
            }
        });

        // the target dies in a second body and leaves it as a ghost, the way it goes after cloning
        EntityUid KillCloneAndGhost(EntityUid objective)
        {
            var target = entMan.GetComponent<TargetObjectiveComponent>(objective).Target!.Value;
            var targetMind = entMan.GetComponent<MindComponent>(target);
            var coords = entMan.GetComponent<TransformComponent>(traitor).Coordinates;
            var clone = entMan.SpawnAtPosition("MobHuman", coords);
            mindSys.TransferTo(target, clone, mind: targetMind);
            mobState.ChangeMobState(clone, MobState.Dead);
            mindSys.TransferTo(target, entMan.SpawnAtPosition("MobObserver", coords), mind: targetMind);
            return clone;
        }

        // one use tools
        await server.WaitAssertion(() =>
        {
            var record = Create("ForgedRecordObjective");
            var forger = FindItem<RecordForgerComponent>(record);
            var recordComp = entMan.GetComponent<ForgedRecordConditionComponent>(record);
            var profile = recordComp.Profile!;
            var records = entMan.AllComponentsList<StationRecordsComponent>().First();
            var existing = server.System<StationRecordsSystem>().GetRecordsOfType<GeneralStationRecord>((records.Uid, records.Component)).First().Item2;
#pragma warning disable RA0002
            recordComp.Profile = profile.WithName(existing.Name);
            RaiseDoAfter(forger, FindMachine<GeneralStationRecordConsoleComponent>(), new RecordForgerDoAfterEvent());
            Assert.That(Progress(record), Is.Zero, "Somebody else's record counted");
            recordComp.Profile = profile;
#pragma warning restore RA0002
            RaiseDoAfter(forger, FindMachine<GeneralStationRecordConsoleComponent>(), new RecordForgerDoAfterEvent());
            Assert.That(Progress(record), Is.EqualTo(1f));

            var data = Create("TelecomDataStealObjective");
            var extractor = FindItem<DataExtractorComponent>(data);
            RaiseDoAfter(extractor, FindMachine<TelecomServerComponent>(), new DataExtractorDoAfterEvent());
            Assert.That(entMan.Deleted(extractor));
            Take(FindItem<StealTargetComponent>(data));
            Assert.That(Progress(data), Is.EqualTo(1f));

            var comms = Create("CommsHackObjective");
            var interceptor = FindItem<CommsInterceptorComponent>(comms);
            RaiseDoAfter(interceptor, FindMachine<CommunicationsConsoleComponent>(), new CommsInterceptorDoAfterEvent());
            Assert.That(Progress(comms), Is.EqualTo(1f));
        });

        // nothing works without power, so the test powers the machine itself
        EntityUid FindMachine<T>() where T : IComponent
        {
            var query = entMan.EntityQueryEnumerator<T, ApcPowerReceiverComponent>();
            Assert.That(query.MoveNext(out var uid, out _, out var receiver));
            server.System<PowerReceiverSystem>().SetNeedsPower(uid, false, receiver);
            receiver!.Powered = true;
            return uid;
        }

        // own organs don't count
        await server.WaitAssertion(() =>
        {
            Assert.That(bodies.EnumerateOrgans<OrganComponent>(traitor).Any());
            Assert.That(Progress(Create("OrganCollectionObjective")), Is.Zero);
        });

        // scanning needs all places, one after another
        EntityUid mapping = default;
        EntityUid scanner = default;
        await server.WaitAssertion(() =>
        {
            mapping = Create("MapStationObjective");
            scanner = FindItem<MappingScannerComponent>(mapping);
        });
        var places = entMan.GetComponent<PlantDeviceConditionComponent>(mapping).Places.Count;
        for (var i = 0; i < places; i++)
        {
            await server.WaitAssertion(() =>
            {
                var place = entMan.GetComponent<PlantDeviceConditionComponent>(mapping).Places.First(p => !p.Done);
                Assert.That(Progress(mapping), Is.LessThan(1f));
                transform.SetCoordinates(traitor, place.Coordinates);
                Take(scanner);
                Plant(scanner);
                var working = entMan.GetComponent<WorkingObjectiveDeviceComponent>(scanner);
                Assert.That(entMan.GetComponent<TransformComponent>(scanner).Anchored);
#pragma warning disable RA0002
                working.EndTime = server.Timing.CurTime;
#pragma warning restore RA0002
            });
            await pair.RunTicksSync(3);
        }

        void Plant(EntityUid device)
        {
            var ev = new ObjectiveDevicePlantDoAfterEvent();
            RaiseDoAfter(device, device, ev);
        }

        void RaiseDoAfter<T>(EntityUid tool, EntityUid target, T ev) where T : Content.Shared.DoAfter.DoAfterEvent
        {
            var args = new Content.Shared.DoAfter.DoAfterArgs(entMan, traitor, TimeSpan.Zero, ev, tool, target: target, used: tool);
            ev.DoAfter = new Content.Shared.DoAfter.DoAfter(0, args, server.Timing.CurTime);
            entMan.EventBus.RaiseLocalEvent(tool, (object) ev);
        }

        await server.WaitAssertion(() =>
        {
            Assert.That(Progress(mapping), Is.EqualTo(1f));
            Assert.That(entMan.Deleted(scanner));
        });

        // a bug counts only while it is planted
        await server.WaitAssertion(() =>
        {
            var objective = Create("PlantBugObjective");
            var bug = FindItem<ObjectiveDeviceComponent>(objective);
            Take(bug);
            transform.SetCoordinates(traitor, entMan.GetComponent<PlantDeviceConditionComponent>(objective).Places[0].Coordinates);
            Plant(bug);
            Assert.That(Progress(objective), Is.EqualTo(1f));
            RaiseDoAfter(bug, bug, new ObjectiveDeviceRemoveDoAfterEvent());
            Assert.That(Progress(objective), Is.Zero);
            Assert.That(entMan.GetComponent<TransformComponent>(bug).Anchored, Is.False);
        });

        // it doesn't matter what set the bomb off
        await server.WaitAssertion(() =>
        {
            var objective = Create("BombDepartmentObjective");
            var bomb = entMan.SpawnAtPosition("PoloniumObjectiveBomb", entMan.GetComponent<PlantDeviceConditionComponent>(objective).Places[0].Coordinates);
            items.Link(bomb, objective);
            Assert.That(Progress(objective), Is.Zero);
            entMan.EventBus.RaiseLocalEvent(bomb, new BombDetonatedEvent(bomb));
            Assert.That(Progress(objective), Is.EqualTo(1f));
            entMan.DeleteEntity(bomb);
        });

        // things around the marker count
        await server.WaitAssertion(() =>
        {
            var objective = Create("InsulatedGlovesHoardObjective");
            var marker = FindItem<StealAreaComponent>(objective);
            Take(marker);
            Plant(marker);
            var coords = entMan.GetComponent<TransformComponent>(marker).Coordinates;
            for (var i = 0; i < 9; i++)
            {
                entMan.SpawnAtPosition("ClothingHandsGlovesColorYellow", coords);
            }

            Assert.That(Progress(objective), Is.EqualTo(1f));
        });

        // only tiles that had air at the start count
        await server.WaitAssertion(() =>
        {
            var objective = Create("AirSabotageObjective");
            var comp = entMan.GetComponent<AirSabotageConditionComponent>(objective);
            var atmosphere = server.System<AtmosphereSystem>();
            foreach (var tile in comp.Tiles.Take(comp.Tiles.Count / 4 + 1))
            {
                atmosphere.GetTileMixture(comp.Grid!.Value, null, tile, true)!.Clear();
            }

#pragma warning disable RA0002
            comp.NextCheck = TimeSpan.Zero;
#pragma warning restore RA0002
            Assert.That(Progress(objective), Is.EqualTo(1f));
        });

        // the poison hits bare hands only, once
        EntityUid washed = default;
        await server.WaitAssertion(() =>
        {
            var objective = Create("PoisonItemsObjective");
            var comp = entMan.GetComponent<PoisonItemsConditionComponent>(objective);
            var paper = FindItem<PoisonPaperComponent>(objective);
            var group = comp.Targets[0];
            EntityUid item = default;
            var query = entMan.AllEntityQueryEnumerator<StealTargetComponent>();
            while (query.MoveNext(out var uid, out var steal))
            {
                if (steal.StealGroup.Contains(group))
                    item = uid;
            }

            Take(paper);
            RaiseDoAfter(paper, item, new PoisonPaperDoAfterEvent());
            Assert.That(comp.Poisoned, Has.Count.EqualTo(1));
            Assert.That(entMan.HasComponent<ContactPoisonComponent>(item));
            Assert.That(entMan.GetComponent<PoisonPaperComponent>(paper).Used);

            // soap refuses items without evidence, so the paper has to leave some
            var clean = entMan.SpawnAtPosition("FireAxe", entMan.GetComponent<TransformComponent>(traitor).Coordinates);
            entMan.RemoveComponent<ForensicsComponent>(clean);
            RaiseDoAfter(SpawnPaper(objective), clean, new PoisonPaperDoAfterEvent());
            var soap = entMan.SpawnAtPosition("Soap", entMan.GetComponent<TransformComponent>(traitor).Coordinates);
            var forensics = server.System<ForensicsSystem>();
            Assert.That(forensics.TryStartCleaning((soap, entMan.GetComponent<CleansForensicsComponent>(soap)), traitor, clean));
            entMan.EnsureComponent<ForensicsComponent>(soap);
            RaiseDoAfter(soap, clean, new CleanForensicsDoAfterEvent());
            washed = clean;

            // the belt must not try to store the paper
#pragma warning disable RA0002
            comp.Targets = ["ChiefEngineerToolBelt"];
#pragma warning restore RA0002
            var coords = entMan.GetComponent<TransformComponent>(traitor).Coordinates;
            var belt = entMan.SpawnAtPosition("ClothingBeltChiefEngineer", coords);
            var beltPaper = SpawnPaper(objective);
            Take(beltPaper);
            server.System<SharedInteractionSystem>().InteractUsing(traitor, beltPaper, belt, coords);
            Assert.That(entMan.GetComponent<DoAfterComponent>(traitor).DoAfters.Values.Any(d => d.Args.Event is PoisonPaperDoAfterEvent && d.Args.Target == belt));
        });

        EntityUid SpawnPaper(EntityUid objective)
        {
            var paper = entMan.SpawnAtPosition("PoloniumPoisonPaper", entMan.GetComponent<TransformComponent>(traitor).Coordinates);
            items.Link(paper, objective);
            return paper;
        }

        await pair.RunTicksSync(2);
        await server.WaitAssertion(() => Assert.That(entMan.HasComponent<ContactPoisonComponent>(washed), Is.False));

        // one black box per station, stealing the core disables the nuke
        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.Count<TelecomServerComponent>(), Is.GreaterThan(0));
            var holder = entMan.AllComponentsList<BlackBoxHolderComponent>().Single();
            var box = holder.Component.Slot.ContainedEntity;
            Assert.That(box, Is.Not.Null);
            entMan.EventBus.RaiseLocalEvent(holder.Uid, new MachineDeconstructedEvent());
            Assert.That(holder.Component.Slot.ContainedEntity, Is.Null);
            Assert.That(entMan.Deleted(box), Is.False);

            var (nukeUid, core) = entMan.AllComponentsList<NukeCoreComponent>().First();
            foreach (var tool in new[] { "Screwdriver", "Crowbar", "Welder", "Crowbar" })
            {
                Assert.That(core.Removed, Is.False);
                var used = entMan.SpawnAtPosition(tool, entMan.GetComponent<TransformComponent>(traitor).Coordinates);
                var ev = new NukeCoreStepDoAfterEvent();
                var args = new Content.Shared.DoAfter.DoAfterArgs(entMan, traitor, TimeSpan.Zero, ev, nukeUid, target: nukeUid, used: used);
                ev.DoAfter = new Content.Shared.DoAfter.DoAfter(0, args, server.Timing.CurTime);
                entMan.EventBus.RaiseLocalEvent(nukeUid, (object) ev);
            }

            Assert.That(core.Removed);
            var nuke = entMan.GetComponent<NukeComponent>(nukeUid);
            server.System<NukeSystem>().ArmBomb(nukeUid, nuke);
            Assert.That(nuke.Status, Is.Not.EqualTo(Content.Shared.Nuke.NukeStatus.ARMED));
        });

        // machines can be gone, a forged person can be added
        await server.WaitAssertion(() =>
        {
            var objective = Create("DestroyMachinesObjective");
            var machine = entMan.GetComponent<DestroyMachinesConditionComponent>(objective).Machine!;
            var type = server.ResolveDependency<IComponentFactory>().GetRegistration(machine.Component).Type;
            var toDelete = new List<EntityUid>();
            var query = entMan.AllEntityQueryEnumerator(type);
            while (query.MoveNext(out var uid, out _))
            {
                toDelete.Add(uid);
            }

            Assert.That(toDelete, Is.Not.Empty);
            toDelete.ForEach(uid => transform.Unanchor(uid));
            Assert.That(Progress(objective), Is.Zero, "Unwrenching is not destroying");
            toDelete.ForEach(uid => entMan.DeleteEntity(uid));
            Assert.That(Progress(objective), Is.EqualTo(1f));
        });

        await pair.RunTicksSync(5);
    }

    private static IEnumerable<string> GetPortedObjectives(IPrototypeManager proto)
    {
        var assembly = typeof(ObjectiveItemSystem).Namespace!;
        foreach (var group in new[] { "TraitorObjectiveGroups", "TraitorGimmickGroups" })
        {
            foreach (var sub in proto.Index<WeightedRandomPrototype>(group).Weights.Keys)
            {
                foreach (var objective in proto.Index<WeightedRandomPrototype>(sub).Weights.Keys)
                {
                    var ent = proto.Index<EntityPrototype>(objective);
                    if (ent.Components.Values.Any(c => c.Component.GetType().Namespace == assembly)
                        || MayBeUnavailable.Contains(objective))
                        yield return objective;
                }
            }
        }
    }
}
