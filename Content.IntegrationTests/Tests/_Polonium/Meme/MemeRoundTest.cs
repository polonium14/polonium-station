#nullable enable
#pragma warning disable RA0002
using System.Collections.Generic;
using System.Linq;
using Content.Server._Polonium.Meme;
using Content.Server.Bed.Cryostorage;
using Content.Server.GameTicking;
using Content.Server.Ghost;
using Content.Server.Ghost.Roles;
using Content.Server.Ghost.Roles.Components;
using Content.Server.Objectives;
using Content.Server.Objectives.Components;
using Content.Server.Objectives.Systems;
using Content.Server.Polymorph.Systems;
using Content.Server.Revolutionary.Components;
using Content.Server.Shuttles.Systems;
using Content.Server.Singularity.EntitySystems;
using Content.Server.Station.Systems;
using Content.Shared._Polonium.Meme;
using Content.Shared.ActionBlocker;
using Content.Shared.Antag.Components;
using Content.Shared.Bed.Cryostorage;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Follower;
using Content.Shared.GameTicking;
using Content.Shared.GameTicking.Components;
using Content.Shared.GameTicking.Prototypes;
using Content.Shared.Ghost.Components;
using Content.Shared.Gibbing;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Objectives.Systems;
using Content.Shared.Roles;
using Content.Shared.Station;
using Content.Shared.Shuttles.Components;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.StatusEffectNew;
using Content.Shared.Warps;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Meme;

/// <summary>
/// The life of the anomaly in a round: how it comes, what it wants, how it loses its hosts and how it ends.
/// </summary>
[TestOf(typeof(MemeSystem))]
public sealed class MemeRoundTest : MemeTestBase
{
    private static readonly EntProtoId Rule = "MemeSpawn";
    private static readonly EntProtoId RoundstartRule = "Meme";

    private EntityUid MemeMind => Comp.Mind!.Value;

    private void MakeStation()
    {
        SEntMan.System<ServerStationSystem>().InitializeNewStation(new StationConfig
        {
            StationPrototype = "StandardNanotrasenStation",
            StationComponentOverrides = new ComponentRegistry(),
        }, new[] { Grid });
    }

    private void Kill(EntityUid person)
    {
        SEntMan.System<MobStateSystem>().ChangeMobState(person, MobState.Dead);
    }

    private EntityUid Give(EntProtoId objective)
    {
        var mind = SComp<MindComponent>(MemeMind);
        Assert.That(Minds.TryAddObjective(MemeMind, mind, objective), Is.True, $"{objective} can't be given");
        return mind.Objectives.Last();
    }

    private float Progress(EntityUid objective)
    {
        return SEntMan.System<SharedObjectivesSystem>().GetProgress(objective, (MemeMind, SComp<MindComponent>(MemeMind))) ?? -1f;
    }

    private EntityUid MindOf(EntityUid person)
    {
        Assert.That(Minds.TryGetMind(person, out var mind, out _), Is.True);
        return mind;
    }

    private async Task Disconnect(ICommonSession session)
    {
        await Server.WaitPost(() => Server.PlayerMan.SetAttachedEntity(session, null));
        await Server.RemoveDummySession(session);
    }

    #region Losing the host

    [Test]
    public async Task WithoutAHeadToGoToItDiesAndEveryoneFeelsIt()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            System.Grow(Anomaly, Comp.LightThreshold);
            System.Move(Anomaly, Target);
            Kill(Target);

            var status = SEntMan.System<StatusEffectsSystem>();
            Assert.That(SEntMan.IsQueuedForDeletion(Node), Is.True, "It outlived its last host");
            Assert.That(status.HasStatusEffect(Host, "StatusEffectStunned"), Is.True, "People with a trace didn't fall");
            Assert.That(status.HasStatusEffect(Witness, "StatusEffectStunned"), Is.False, "Untouched people fell");
        });
        await RunTicksSync(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(Node), Is.False);
            Assert.That(SEntMan.HasComponent<MemeTraceComponent>(Host), Is.False);
        });
    }

    [Test]
    public async Task ADeepTraceIsARefuge([Values] bool deleted)
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            System.Grow(Anomaly, Comp.DeepThreshold);
            System.Move(Anomaly, Target);
            if (deleted)
                SEntMan.DeleteEntity(Target);
            else
                Kill(Target);

            Assert.That(Comp.Host, Is.EqualTo(Host));
            Assert.That(Comp.Attention, Is.Zero, "It kept its attention");
        });
    }

    [Test]
    public async Task ItPicksOneOfItsRefuges([Values] bool inTime)
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            System.Grow(Anomaly, Comp.DeepThreshold);
            System.Move(Anomaly, Target);
            System.Grow(Anomaly, Comp.DeepThreshold);
            System.Move(Anomaly, Witness);
            System.Expel(Anomaly);

            Assert.That(Comp.Host, Is.Null);
            Assert.That(Comp.Choices, Is.EquivalentTo(new[] { Host, Target }));
            Assert.That(System.TryChoose(Anomaly, Witness), Is.False);
            if (inTime)
                Assert.That(System.TryChoose(Anomaly, Target), Is.True);
            else
                Comp.ChoiceEnd = SGameTiming.CurTime;
        });
        await RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Comp.Host, inTime ? Is.EqualTo(Target) : Is.AnyOf(Host, Target));
        });
    }

    [Test]
    public async Task CryosleepDoesntKillIt()
    {
        await Setup();
        await SpawnAtPosition("CryogenicSleepUnit", new EntityCoordinates(Grid, new System.Numerics.Vector2(10.5f, 0.5f)));
        await Server.WaitAssertion(() =>
        {
            MakeStation();
            var pods = SEntMan.EntityQueryEnumerator<CryostorageComponent>();
            Assert.That(pods.MoveNext(out var pod, out _), Is.True);
            var contained = SEntMan.EnsureComponent<CryostorageContainedComponent>(Host);
            contained.Cryostorage = pod;
            SEntMan.System<CryostorageSystem>().HandleEnterCryostorage((Host, contained), null);

            Assert.That(Comp.Host, Is.AnyOf(Target, Witness));
            Assert.That(Comp.Attention, Is.EqualTo(Comp.MaxAttention));
        });
    }

    [Test]
    public async Task AShuttleHasHeadsToo()
    {
        await Setup();
        ICommonSession? session = null;
        await Server.WaitPost(() => Assert.That(Server.PlayerMan.TryGetSessionByEntity(Host, out session), Is.True));
        await Disconnect(session!);
        await RunSeconds(2);
        await Server.WaitPost(() => SComp<MemeHostComponent>(Host).AbsentSince = SGameTiming.CurTime - Comp.HostAbsenceTime);
        await RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(Node), Is.True, "It died among people because they aren't on a station");
            Assert.That(Comp.Host, Is.AnyOf(Target, Witness));
        });
    }

    [Test]
    public async Task ARefugeOutlivesEverythingAroundTheHost([Values("grid", "map", "singularity")] string end)
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            System.Grow(Anomaly, Comp.DeepThreshold);
            System.Move(Anomaly, Target);
            var far = SEntMan.System<SharedMapSystem>().CreateMap(out var map);
            var transform = SEntMan.System<SharedTransformSystem>();
            transform.SetCoordinates(Host, new EntityCoordinates(far, default));
            switch (end)
            {
                case "grid":
                    SEntMan.DeleteEntity(Grid);
                    break;
                case "map":
                    SEntMan.DeleteEntity(SComp<TransformComponent>(Grid).MapUid);
                    break;
                default:
                    var hole = SSpawnAtPosition("Singularity", SComp<TransformComponent>(Target).Coordinates);
                    SEntMan.System<EventHorizonSystem>().ConsumeEntitiesInRange(hole, 1f);
                    break;
            }
        });
        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(Target), Is.False);
            Assert.That(SEntMan.EntityExists(Node), Is.True);
            Assert.That(Comp.Host, Is.EqualTo(Host));
        });
    }

    private EntityUid TakeBrain(EntityUid body)
    {
        var brain = SEntMan.System<BodySystem>().EnumerateOrgans<BrainComponent>(body).Single().Owner;
        Assert.That(SEntMan.System<SharedContainerSystem>().TryRemoveFromContainer(brain, true), Is.True);
        return brain;
    }

    private void PutBrain(EntityUid brain, EntityUid body)
    {
        var organs = SEntMan.System<SharedContainerSystem>().GetContainer(body, BodyComponent.ContainerID);
        Assert.That(SEntMan.System<SharedContainerSystem>().Insert(brain, organs), Is.True);
    }

    private bool IsAgent(EntityUid mind)
    {
        return SComp<MindComponent>(mind).MindRoleContainer.ContainedEntities
            .Any(role => SComp<MetaDataComponent>(role).EntityPrototype?.ID == Comp.DeepTraceRole.Id);
    }

    [Test]
    public async Task ABrainIsATrap([Values] bool controlling)
    {
        await Setup();
        EntityUid brain = default, owner = default;
        await Server.WaitAssertion(() =>
        {
            System.Grow(Anomaly, Comp.DeepThreshold);
            System.Move(Anomaly, Target);
            System.Grow(Anomaly, Comp.DeepThreshold);
            owner = MindOf(Target);
            if (controlling)
                Assert.That(System.TakeControl(Anomaly, Target), Is.True);

            brain = TakeBrain(Target);
            Assert.That((Comp.Host, Comp.Trapped, Comp.Controlling), Is.EqualTo(((EntityUid?) brain, true, false)));
            Assert.That((MindOf(brain), MindOf(Node)), Is.EqualTo((owner, MemeMind)));
            Assert.That(SEntMan.System<MobStateSystem>().IsDead(Target), Is.True);
            Assert.That(IsAgent(owner), Is.False, "A brain is a free agent");
            Assert.That(System.GetIncome(Anomaly), Is.EqualTo(Comp.DeepIncome), "A brain gives an income");

            Comp.Attention = Comp.MaxAttention;
            Assert.That(System.TryJump(Anomaly, Host), Is.False, "It got away");
            foreach (var action in new[] { "ActionMemeSpasm", "ActionMemeRoot", "ActionMemeHeal", "ActionMemeTakeControl", "ActionMemeBorrowMouth" })
                Assert.That(Use(Node, action), Is.False, $"{action} works on a brain");

            System.Click(Anomaly, Witness);
            Assert.That(Comp.Order, Is.Null);
            Say(Node, "Słyszysz mnie?");
            Assert.That(SComp<MemeHostComponent>(brain).LastVoice, Is.Not.Null, "The brain can't hear it");
        });

        // It isn't let out by a missing player either.
        await RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Comp.Host, Is.EqualTo(brain));
            PutBrain(brain, Target);
            Assert.That((Comp.Host, Comp.Trapped), Is.EqualTo(((EntityUid?) Target, true)), "A dead body let it out");
            Assert.That(MindOf(Target), Is.EqualTo(owner));
            Assert.That(IsAgent(owner), Is.True, "The trace didn't wake up");
            SEntMan.System<MobStateSystem>().ChangeMobState(Target, MobState.Alive);
            Assert.That((Comp.Host, Comp.Trapped), Is.EqualTo(((EntityUid?) Target, false)));
            Assert.That(System.GetDepth(Anomaly, Target), Is.EqualTo(MemeDepth.Deep));
        });
    }

    [Test]
    public async Task OnlyALivingHostCanBeATrap([Values] bool dead)
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            System.Grow(Anomaly, Comp.DeepThreshold);
            System.Move(Anomaly, Target);
            var brain = SEntMan.System<BodySystem>().EnumerateOrgans<BrainComponent>(Target).Single().Owner;
            if (dead)
            {
                Kill(Target);
                TakeBrain(Target);
            }
            else
                SEntMan.System<GibbingSystem>().Gib(Target);

            Assert.That((Comp.Host, Comp.Trapped), Is.EqualTo(((EntityUid?) (dead ? Host : brain), !dead)));
        });
        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(Node), Is.True);
            Assert.That(Comp.Trapped, Is.EqualTo(!dead));
        });
    }

    [Test]
    public async Task ItDiesWithTheBrain()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            System.Grow(Anomaly, Comp.DeepThreshold);
            System.Move(Anomaly, Target);
            SEntMan.DeleteEntity(TakeBrain(Target));
            Assert.That(SEntMan.IsQueuedForDeletion(Node), Is.True, "It ran away to its refuge");
        });
        await RunTicksSync(2);
        await Server.WaitAssertion(() => Assert.That(SEntMan.EntityExists(Node), Is.False));
    }

    [Test]
    public async Task ACyborgCarriesItInItsBrain()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var owner = MindOf(Host);
            System.Grow(Anomaly, Comp.DeepThreshold);
            var brain = TakeBrain(Host);
            var coordinates = SComp<TransformComponent>(Witness).Coordinates;
            var mmi = SSpawnAtPosition("MMI", coordinates);
            var containers = SEntMan.System<SharedContainerSystem>();
            Assert.That(SEntMan.System<ItemSlotsSystem>().TryInsert(mmi, SComp<MMIComponent>(mmi).BrainSlotId, brain, null), Is.True);
            Assert.That(SComp<MindComponent>(owner).OwnedEntity, Is.EqualTo(mmi));
            Assert.That(System.GetEar(brain), Is.EqualTo(mmi));

            var borg = SSpawnAtPosition("BorgChassisSelectable", coordinates);
            Assert.That(containers.Insert(mmi, SComp<BorgChassisComponent>(borg).BrainContainer), Is.True);
            Assert.That(SComp<MindComponent>(owner).OwnedEntity, Is.EqualTo(borg));
            Assert.That(System.GetEar(brain), Is.EqualTo(borg));

            Assert.That((Comp.Host, Comp.Trapped), Is.EqualTo(((EntityUid?) brain, true)));
            Assert.That(IsAgent(owner), Is.False, "A cyborg is a free agent");
            Assert.That(System.CanEnter(Anomaly, borg, out _), Is.False);
            var transform = SEntMan.System<SharedTransformSystem>();
            Assert.That(transform.GetWorldPosition(Node), Is.EqualTo(transform.GetWorldPosition(borg)));
        });
    }

    [Test]
    public async Task ATraceGoesWithTheBrain()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            System.Grow(Anomaly, Comp.DeepThreshold);
            System.Move(Anomaly, Target);
            var owner = MindOf(Host);
            var brain = TakeBrain(Host);
            Assert.That(System.GetDepth(Anomaly, brain), Is.EqualTo(MemeDepth.Deep));
            Assert.That(SEntMan.HasComponent<MemeTraceComponent>(Host), Is.False);
            Assert.That(System.GetIncome(Anomaly), Is.EqualTo(Comp.HostIncome), "A brain without a body gives an income");
            Assert.That(IsAgent(owner), Is.False);

            // The brain of someone healthy makes room for it in another body.
            var healthy = TakeBrain(Witness);
            Assert.That(SEntMan.HasComponent<MemeTraceComponent>(healthy), Is.False);
            PutBrain(brain, Witness);
            Assert.That(System.GetDepth(Anomaly, Witness), Is.EqualTo(MemeDepth.Deep), "A new body cured them");
            Assert.That((MindOf(Witness), IsAgent(owner)), Is.EqualTo((owner, true)));
        });
    }

    [Test]
    public async Task GhostsCanTakeOverForAWhile([Values] bool taken)
    {
        await Setup();
        EntityUid first = default;
        EntityUid rule = default;
        ICommonSession? session = null;
        await Server.WaitPost(() => Assert.That(Server.PlayerMan.TryGetSessionByEntity(Node, out session), Is.True));
        await Disconnect(session!);
        await RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<GhostTakeoverAvailableComponent>(Node), Is.False, "A lost connection cost the player the role at once");
            Give("MemeEvacuateObjective");
            first = MemeMind;
            rule = SEntMan.Spawn(Rule);
            SComp<AntagSelectionComponent>(rule).AssignedMinds["Meme"] = [(first, "first")];
            Comp.AbsentSince = SGameTiming.CurTime - Comp.PlayerAbsenceTime;
        });
        await RunSeconds(2);
        var heir = await Server.AddDummySession("heir");
        await RunTicksSync(10);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<GhostTakeoverAvailableComponent>(Node), Is.True);
            Assert.That(Comp.Host, Is.EqualTo(Host));
            if (taken)
                GiveMind(Node, "heir", heir);
            else
                Comp.AbandonedUntil = SGameTiming.CurTime;
        });
        await RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(Node), Is.EqualTo(taken));
            if (!taken)
                return;

            Assert.That(SEntMan.HasComponent<GhostTakeoverAvailableComponent>(Node), Is.False);
            Assert.That(SComp<MindComponent>(MemeMind).Objectives, Has.Count.EqualTo(1), "The goals were lost with the player");
            Assert.That(System.HasPlayed(Anomaly, first), Is.True);
            var summary = new ObjectivesTextGetInfoEvent([], string.Empty);
            SEntMan.EventBus.RaiseLocalEvent(rule, ref summary);
            Assert.That(summary.Minds.Select(known => known.Item1), Is.EquivalentTo(new[] { first, MemeMind }), "The summary of the round lost someone");
        });
    }

    [Test]
    public async Task LeavingItIsFinal([Values] bool controlling)
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            // Dummy sessions have no whitelist entry, which every ghost is asked for.
            Minds.SetUserId(MemeMind, ServerSession!.UserId);
            var ghosts = SEntMan.System<GhostSystem>();
            var owner = MindOf(Host);
            if (controlling)
            {
                Assert.That(System.TakeControl(Anomaly, Host), Is.True);
                Assert.That(ghosts.OnGhostAttempt(owner, true, true), Is.False, "The owner left a body that is about to come back");
            }

            Assert.That(ghosts.OnGhostAttempt(MemeMind, true, true), Is.True);
            var mind = SComp<MindComponent>(MemeMind);
            Assert.That(SEntMan.HasComponent<GhostComponent>(mind.OwnedEntity), Is.True, "The ghost can go back to the anomaly");
            Assert.That(mind.VisitingEntity, Is.Null);
            Assert.That(SEntMan.HasComponent<GhostTakeoverAvailableComponent>(Node), Is.True);
            Assert.That((Comp.Host, MindOf(Host)), Is.EqualTo(((EntityUid?) Host, owner)));
        });
    }

    [Test]
    public async Task GhostsCanFollowItFromHeadToHead()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<WarpPointComponent>(Node).Follow, Is.True);
            var ghost = SSpawnAtPosition("MobObserver", new EntityCoordinates(Grid, new System.Numerics.Vector2(10.5f, 0.5f)));
            var mask = SComp<MetaDataComponent>(Node).VisibilityMask;
            Assert.That(SComp<EyeComponent>(ghost).VisibilityMask & mask, Is.EqualTo(mask), "Ghosts can't see it");

            var transform = SEntMan.System<SharedTransformSystem>();
            SEntMan.System<FollowerSystem>().StartFollowingEntity(ghost, Node);
            Assert.That(transform.GetWorldPosition(ghost), Is.EqualTo(transform.GetWorldPosition(Host)));
            System.Move(Anomaly, Target);
            Assert.That(transform.GetWorldPosition(ghost), Is.EqualTo(transform.GetWorldPosition(Target)), "The ghost lost it on the way");
            System.Die(Anomaly);
        });
        await RunTicksSync(2);
        await Server.WaitAssertion(() => Assert.That(SEntMan.EntityQuery<GhostComponent>().Count(), Is.GreaterThan(0), "The ghost died with it"));
    }

    [Test]
    public async Task ItFollowsThePolymorphedMind([Values] bool controlling)
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            MakeStation();
            var owner = MindOf(Host);
            if (controlling)
                Assert.That(System.TakeControl(Anomaly, Host), Is.True);

            var body = SEntMan.System<PolymorphSystem>().PolymorphEntity(Host, "WizardForcedSkeleton");
            Assert.That(body, Is.Not.Null);
            Assert.That((MindOf(body!.Value), MindOf(Node)), Is.EqualTo((owner, MemeMind)));
            Assert.That(Comp.Host, Is.AnyOf(body.Value, Target, Witness));
            Assert.That(SComp<MetaDataComponent>(Node).EntityPaused, Is.False);
        });
    }

    #endregion

    #region Goals

    [Test]
    public async Task InfectedPeopleHaveToLeaveAlive()
    {
        await Setup();
        var evac = SEntMan.System<EmergencyShuttleSystem>();
        var arrived = typeof(EmergencyShuttleSystem).GetProperty(nameof(EmergencyShuttleSystem.EmergencyShuttleArrived))!;
        await Server.WaitAssertion(() =>
        {
            var goal = Give("MemeEvacuateObjective");
            var condition = SComp<MemeEvacuateConditionComponent>(goal);
            Assert.That(condition.Target, Is.EqualTo(condition.PeopleByPlayers[0]));
            Assert.That(Progress(goal), Is.Zero);

            SEntMan.EnsureComponent<EmergencyShuttleComponent>(Grid);
            arrived.SetValue(evac, true);
            Assert.That(Progress(goal), Is.EqualTo(1f / condition.Target), "The host doesn't count");

            System.Grow(Anomaly, Comp.LightThreshold);
            System.Move(Anomaly, Target);
            Assert.That(Progress(goal), Is.EqualTo(2f / condition.Target));
            Kill(Host);
            Assert.That(Progress(goal), Is.EqualTo(1f / condition.Target), "The dead count");
            arrived.SetValue(evac, false);
        });
    }

    [Test]
    public async Task VictimsAreClosedAndHaveToDie()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var goal = Give(Comp.KillObjective!.Value);
            var victim = SComp<TargetObjectiveComponent>(goal).Target!.Value;
            Assert.That(victim, Is.AnyOf(MindOf(Target), MindOf(Witness)), "The game picked the first host");

            var body = SComp<MindComponent>(victim).OwnedEntity!.Value;
            Assert.That(System.CanEnter(Anomaly, body, out var reason), Is.False);
            Assert.That(reason.Id, Is.EqualTo("meme-target-victim"));

            var second = SComp<TargetObjectiveComponent>(Give(Comp.KillObjective!.Value)).Target!.Value;
            Assert.That(second, Is.Not.EqualTo(victim));

            Assert.That(Progress(goal), Is.Zero);
            Kill(body);
            Assert.That(Progress(goal), Is.EqualTo(1f));
        });
    }

    [Test]
    public async Task AHeadOfStaffHasToCarryIt()
    {
        await Setup();
        EntityUid goal = default;
        await Server.WaitAssertion(() =>
        {
            Assert.That(Minds.TryAddObjective(MemeMind, SComp<MindComponent>(MemeMind), "MemeInfectHeadObjective"), Is.False, "There is no head of staff");

            SEntMan.EnsureComponent<CommandStaffComponent>(Target);
            goal = Give("MemeInfectHeadObjective");
            Assert.That(SComp<TargetObjectiveComponent>(goal).Target, Is.EqualTo(MindOf(Target)));
            Assert.That(Progress(goal), Is.Zero);

            System.Move(Anomaly, Target);
            Assert.That(Progress(goal), Is.EqualTo(1f), "It is right inside them");
            System.Move(Anomaly, Host);
            Assert.That(Progress(goal), Is.Zero);

            SEntMan.EnsureComponent<CommandStaffComponent>(Witness);
            SEntMan.DeleteEntity(Target);
        });
        await RunSeconds(11);
        await Server.WaitAssertion(() =>
        {
            goal = SComp<MindComponent>(MemeMind).Objectives.Single();
            Assert.That(SComp<TargetObjectiveComponent>(goal).Target, Is.EqualTo(MindOf(Witness)), "Nobody replaced the lost target");
        });
    }

    [Test]
    public async Task AnyoneInfectedMayCarryTheLoot()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var goal = Give("MemeClipboardStealObjective");
            var hands = SEntMan.System<SharedHandsSystem>();
            var loot = SSpawnAtPosition("BoxFolderQmClipboard", SComp<TransformComponent>(Target).Coordinates);
            Assert.That(hands.TryPickupAnyHand(Target, loot), Is.True);
            Assert.That(Progress(goal), Is.Zero);

            System.Move(Anomaly, Target);
            Assert.That(Progress(goal), Is.EqualTo(1f));
            System.Grow(Anomaly, Comp.LightThreshold);
            System.Move(Anomaly, Host);
            Assert.That(Progress(goal), Is.EqualTo(1f), "Someone with a trace doesn't count");
        });
    }

    [Test]
    public async Task GoalsComeWithTheFirstHost()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            MakeStation();
            SEntMan.EnsureComponent<CommandStaffComponent>(Target);
            Comp.ObjectivesGiven = false;
        });
        await RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            var goals = SComp<MindComponent>(MemeMind).Objectives;
            Assert.That(goals.Count(SEntMan.HasComponent<MemeInfectConditionComponent>), Is.EqualTo(1));
            Assert.That(goals.Count(SEntMan.HasComponent<MemeEvacuateConditionComponent>), Is.EqualTo(1));
            Assert.That(goals.Count(SEntMan.HasComponent<KillPersonConditionComponent>), Is.EqualTo(System.ByPlayers(Comp.KillsByPlayers)));
            Assert.That(goals.All(goal => SEntMan.System<SharedObjectivesSystem>().GetInfo(goal, MemeMind) is { Title.Length: > 0 }), Is.True);
        });
    }

    #endregion

    #region Showing up

    [Test]
    public async Task ItFliesUntilItClicksOnItsFirstHost([Values] bool inTime)
    {
        await Setup();
        await Server.WaitPost(MakeStation);
        var sessions = await Server.AddDummySessions(2);
        EntityUid fresh = default;
        EntityUid trainee = default;
        EntityUid far = default;
        await Server.WaitAssertion(() =>
        {
            trainee = Human(6, "Trainee", sessions[0]);
            far = Human(11, "Far", sessions[1]);
            SEntMan.System<SharedRoleSystem>().MindAddJobRole(MindOf(trainee), jobPrototype: Comp.FirstHostBlacklist.First());

            fresh = SSpawnAtPosition("MobMemeticAnomaly", new EntityCoordinates(Grid, new System.Numerics.Vector2(4.5f, 0.5f)));
            var comp = SComp<MemeComponent>(fresh);
            GiveMind(fresh, "fresh", null);
            Assert.That(comp.Host, Is.Null);
            Assert.That(SEntMan.HasComponent<InputMoverComponent>(fresh), Is.True, "It can't fly");
            if (!inTime)
            {
                comp.ChoiceEnd = SGameTiming.CurTime;
                return;
            }

            void Click(EntityUid person) => System.Click((fresh, comp), person);
            Assert.That(SEntMan.System<ActionBlockerSystem>().CanInteract(fresh, far), Is.False, "It can touch people");
            Click(trainee);
            Assert.That(comp.Host, Is.Null, "A trainee became the first host");
            Click(Host);
            Assert.That(comp.Host, Is.Null, "Two anomalies share a head");
            Click(far);
            Assert.That(comp.Host, Is.EqualTo(far));
            Assert.That(SEntMan.HasComponent<InputMoverComponent>(fresh), Is.False, "It still flies");
            Click(Witness);
            Assert.That(comp.Host, Is.EqualTo(far), "It changed its host with a click");
            Assert.That(comp.Order, Is.Null);
        });
        await RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            var comp = SComp<MemeComponent>(fresh);
            Assert.That(comp.Host, inTime ? Is.EqualTo(far) : Is.AnyOf(Target, Witness, far));
            Assert.That(System.GetDepth((fresh, comp), comp.Host!.Value), Is.EqualTo(MemeDepth.Light), "The first host isn't infected");
        });
    }

    [Test]
    public async Task WhoeverWantsItStartsTheRoundAsTheAnomaly([Values] bool wanted)
    {
        var ticker = SEntMan.System<ServerGameTicker>();
        Assert.That(SProtoMan.Index(RoundstartRule).TryComp<GameRuleComponent>(out var rule, SEntMan.ComponentFactory), Is.True);
        await Server.AddDummySessions(rule!.MinPlayers);
        await RunTicksSync(10);
        await Pair.SetAntagPreference("Meme", wanted);
        await Server.WaitPost(() =>
        {
            ticker.SetGamePreset((GamePresetPrototype?) null);
            ticker.AddGameRule(RoundstartRule);
            ticker.ToggleReadyAll(true);
            ticker.StartRound();
        });
        await RunTicksSync(10);
        await Server.WaitAssertion(() =>
        {
            Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.InRound));
            Assert.That(SEntMan.Count<GhostRoleAntagSpawnerComponent>(), Is.Zero, "Only admins may offer it to ghosts");
            Assert.That(SEntMan.Count<MemeComponent>(), Is.EqualTo(wanted ? 1 : 0));
            if (!wanted)
                return;

            Node = Pair.Player!.AttachedEntity!.Value;
            Assert.That(SEntMan.HasComponent<MemeComponent>(Node), Is.True, "The player got a body");
            Assert.That(SEntMan.System<SharedRoleSystem>().MindHasRole<MemeRoleComponent>(MemeMind), Is.True);
            Assert.That(SComp<TransformComponent>(Node).MapID, Is.EqualTo(ticker.DefaultMap));
        });
    }

    [Test]
    public async Task OnePutOnTheMapWaitsForAGhost()
    {
        await Setup();
        EntityUid fresh = default;
        await Server.WaitPost(() => fresh = SSpawnAtPosition("MobMemeticAnomaly", new EntityCoordinates(Grid, new System.Numerics.Vector2(4.5f, 0.5f))));
        await RunSeconds(2);
        var session = await Server.AddDummySession("ghost");
        await RunTicksSync(10);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<MemeComponent>(fresh).AbsentSince, Is.Null, "It is about to die without a player");
            Assert.That(SEntMan.System<GhostRoleSystem>().Takeover(session, SComp<GhostRoleComponent>(fresh).Identifier), Is.True);
        });
        await RunTicksSync(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(session.AttachedEntity, Is.EqualTo(fresh));
            Assert.That(SEntMan.HasComponent<GhostRoleComponent>(fresh), Is.False, "It is still offered to ghosts");
            Assert.That(SEntMan.System<SharedRoleSystem>().MindHasRole<MemeRoleComponent>(SComp<MemeComponent>(fresh).Mind!.Value), Is.True);
        });
    }

    #endregion
}
