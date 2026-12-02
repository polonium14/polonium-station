using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._Polonium.Abductors;
using Content.Server._Shitmed.Medical.Surgery;
using Content.Server.Cargo.Systems;
using Content.Server.Chat.Systems;
using Content.Server.StationEvents;
using Content.Server.StationEvents.Components;
using Content.Shared._Polonium.Abductors;
using Content.Server._Polonium.Objectives;
using Content.Shared._EinsteinEngines.StepTrigger;
using Content.Shared._Shitmed.Body;
using Content.Shared.Bed.Sleep;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Buckle;
using Content.Shared.CCVar;
using Content.Shared.Chat;
using Content.Shared.Cuffs;
using Content.Shared.Cuffs.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Dataset;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Content.Shared.GameTicking;
using Content.Shared.Antag;
using Content.Shared.Antag.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Follower;
using Content.Shared.Follower.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Mind;
using Content.Shared.Movement.Events;
using Content.Shared.Objectives.Systems;
using Content.Shared.Research.Components;
using Content.Shared.Roles;
using Content.Shared.Roles.Components;
using Content.Shared.Roles.Jobs;
using Content.Shared.Shuttles.Components;
using Content.Shared.Sprite;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stealth.Components;
using Content.Shared.Store;
using Content.Shared.Store.Components;
using Content.Shared.Stunnable;
using Content.Shared.Trigger.Systems;
using Content.Shared.UserInterface;
using Content.Shared.Verbs;
using Content.Shared.Weapons.Melee.Events;
using NUnit.Framework;
using Robust.Shared.Configuration;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.UnitTesting.Pool;

namespace Content.IntegrationTests.Tests._Polonium.Abductors;

[TestFixture]
[TestOf(typeof(AbductorShipSystem))]
public sealed class AbductorLoopTest : GameTest
{
    private const string MobAbductor = "MobAbductor";
    private const string MobHuman = "MobHuman";
    private const string Telepad = "AbductorAlienPad";
    private const string Chamber = "AbductorExperimentator";
    private const string ObservationConsole = "AbductorHumanObservationConsole";
    private const string Baton = "Wonderprod";
    private const string HeartCategory = "Heart";
    private const string OperatingTable = "AbductorOperatingTable";
    private const string Gland = "OrganAbductorGlandEgg";
    private const string PassiveGland = "OrganAbductorGlandStep";
    private const string FastGland = "TestAbductorGlandFast";
    private const string StealthGland = "OrganAbductorGlandStealth";
    private const string OutburstAlwaysGland = "TestAbductorGlandOutburstAlways";
    private const string OutburstNeverGland = "TestAbductorGlandOutburstNever";
    private const string ArcsTrigger = "TestAbductorArcs";
    private const string LightningRod = "TestAbductorLightningRod";
    private const string Wall = "WallSolid";
    private const string StatusConsole = "AbductorConsole";
    private const string Credit = "AbductorCredit";
    private const string LoneObjective = "AbductorExperimentsObjectiveLone";
    private const string RotationRule = "AbductorSpawn";
    private const string ShrinkEffect = "StatusEffectAbductorShrink";
    private const string Observer = "MobObserver";
    private const string Camera = "TestAbductorCamera";
    private const string ResearchServer = "ResearchAndDevelopmentServer";
    private const string DriveConsole = "AbductorDriveConsole";
    private const string StarvingDriveConsole = "TestAbductorDriveStarving";
    private const string QuickDriveConsole = "TestAbductorDriveQuick";
    private const string ResonantDriveConsole = "TestAbductorDriveResonant";
    private const string StationTile = "Plating";
    private const string LoneRule = "AbductorLoneSpawn";
    private const string LoneAntag = "AbductorLone";
    private const string AlienScalpel = "EnergyScalpelAbductor";
    private const string AlienPinches = "MechanicalPinchesAbductor";
    private const string AlienCautery = "SearingToolAbductor";
    private const string AlienBoneTool = "BoneManipulatorAbductor";

    private static readonly (string Surgery, string Step, string Tool)[] HeartSwap =
    [
        ("SurgeryOpenIncision", "SurgeryStepOpenIncisionScalpel", AlienScalpel),
        ("SurgeryOpenIncision", "SurgeryStepClampIncision", AlienPinches),
        ("SurgeryOpenIncision", "SurgeryStepRetractSkin", AlienPinches),
        ("SurgeryOpenRibcage", "SurgeryStepSawBones", AlienScalpel),
        ("SurgeryOpenRibcage", "SurgeryStepPriseOpenBones", AlienPinches),
        ("SurgeryRemoveHeart", "SurgeryStepOpenIncisionScalpel", AlienScalpel),
        ("SurgeryRemoveHeart", "SurgeryStepClampBleeders", AlienPinches),
        ("SurgeryRemoveHeart", "SurgeryStepRemoveOrgan", AlienPinches),
        ("SurgeryInsertHeart", "SurgeryStepSawBones", AlienScalpel),
        ("SurgeryInsertHeart", "SurgeryStepInsertHeart", Gland),
        ("SurgeryInsertHeart", "SurgeryStepSealOrganWound", AlienCautery),
        ("SurgeryCloseIncisionChest", "SurgeryStepCloseBones", AlienPinches),
        ("SurgeryCloseIncisionChest", "SurgeryStepSealRibcage", AlienBoneTool),
        ("SurgeryCloseIncisionChest", "SurgeryStepCloseIncision", AlienCautery),
    ];

    [TestPrototypes]
    private const string Prototypes = @"
- type: entity
  parent: BaseOrganAbductorGland
  id: TestAbductorGlandFast
  components:
  - type: AbductorGland
    report: AbductorCuratorGlandEgg
    minInterval: 0.1
    maxInterval: 0.2
    uses: 2
  - type: SpawnOnTrigger
    targetUser: true
    proto: FoodEgg

- type: entity
  parent: BaseOrganAbductorGland
  id: TestAbductorGlandOutburstAlways
  components:
  - type: AbductorGland
    report: AbductorCuratorGlandOutburst
    uses: 0
    bodyComponents:
    - type: AbductorSpeechSwap
      lines: AbductorGlandOutbursts
      minInterval: 1
      maxInterval: 1
      chance: 1

- type: entity
  parent: BaseOrganAbductorGland
  id: TestAbductorGlandOutburstNever
  components:
  - type: AbductorGland
    report: AbductorCuratorGlandOutburst
    uses: 0
    bodyComponents:
    - type: AbductorSpeechSwap
      lines: AbductorGlandOutbursts
      minInterval: 1
      maxInterval: 1
      chance: 0

- type: entity
  id: TestAbductorCamera
  components:
  - type: StationAiVision

- type: entity
  parent: AbductorDriveConsole
  id: TestAbductorDriveStarving
  components:
  - type: AbductorDrive
    charge: 2
    minCloakDrain: 12
    maxCloakDrain: 12
    lowCharge: 0
    announceDelay: 5

- type: entity
  parent: AbductorDriveConsole
  id: TestAbductorDriveQuick
  components:
  - type: AbductorDrive
    charge: 100
    jumpStartupTime: 1
    jumpTravelTime: 8
    jumpCooldown: 120

- type: entity
  parent: AbductorDriveConsole
  id: TestAbductorDriveResonant
  components:
  - type: AbductorDrive
    charge: 100
    resonanceCost: 60
    resonanceDuration: 6
    resonanceInterval: 2

- type: entity
  id: TestAbductorArcs
  components:
  - type: AbductorArcsOnTrigger
    targetUser: true
    bolts: 8

- type: entity
  id: TestAbductorLightningRod
  components:
  - type: Damageable
  - type: Destructible
    thresholds:
    - trigger:
        !type:DamageTrigger
        damage: 1
      behaviors:
      - !type:DoActsBehavior
        acts: [ Destruction ]
  - type: LightningTarget
    lightningExplode: false
    damageFromLightning: 5
";

    public override PoolSettings PoolSettings => new() { Connected = true, Dirty = true };

    [Test]
    public async Task MarkedSpecimenIsPulledOntoTheTelepad()
    {
        var (map, ship, abductor, specimen) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var shipSystem = entMan.System<AbductorShipSystem>();
        var transform = entMan.System<SharedTransformSystem>();
        var delay = TimeSpan.FromSeconds(0.5);
        EntityUid telepad = default;

        await server.WaitPost(() => telepad = entMan.SpawnAtPosition(Telepad, map.GridCoords));

        await server.WaitAssertion(() =>
        {
            var marked = new AbductorSpecimenMarkedEvent(specimen);
            entMan.EventBus.RaiseLocalEvent(abductor, ref marked);
            Assert.That(ship.Comp.Marked, Is.EqualTo(specimen));
            Assert.That(shipSystem.TryRetrieve(ship, abductor, delay), Is.False, "A specimen on its feet cannot be pulled up.");

            entMan.System<SharedStunSystem>().TryUpdateParalyzeDuration(specimen, TimeSpan.FromSeconds(30));
            Assert.That(shipSystem.TryRetrieve(ship, abductor, delay), Is.True);
            Assert.That(ship.Comp.Marked, Is.Null);
        });

        await Pair.RunSeconds(1f);

        await server.WaitAssertion(() =>
        {
            var position = transform.GetWorldPosition(specimen);
            Assert.That(Vector2.Distance(position, transform.GetWorldPosition(telepad)), Is.LessThan(0.1f));
            Assert.That(entMan.HasComponent<AbductorSpecimenComponent>(specimen), Is.True);
        });
    }

    [Test]
    public async Task ChamberRefusesSpecimenWithoutGlandAndPaysForCleanWork()
    {
        var (map, ship, abductor, specimen) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var containers = entMan.System<SharedContainerSystem>();
        var interaction = entMan.System<SharedInteractionSystem>();
        var transform = entMan.System<SharedTransformSystem>();
        var releasePoint = map.GridCoords.Offset(new Vector2(1.5f, 0.5f));
        EntityUid chamber = default;
        AbductorChamberComponent chamberComp = default!;

        await server.WaitPost(() =>
        {
            chamber = entMan.SpawnAtPosition(Chamber, map.GridCoords);
            chamberComp = entMan.GetComponent<AbductorChamberComponent>(chamber);
            entMan.System<SharedMapSystem>().SetTile(map.Grid, releasePoint, map.Tile.Tile);
            entMan.System<AbductorShipSystem>().SetReleasePoint(ship, releasePoint);
            entMan.System<SharedMindSystem>().ControlMob(ServerSession!.UserId, specimen);
        });
        await Pair.RunTicksSync(5);

        var duration = (float) chamberComp.ExperimentDuration.TotalSeconds + 0.5f;

        await server.WaitAssertion(() =>
        {
            var container = containers.GetContainer(chamber, chamberComp.ContainerId);
            Assert.That(containers.Insert(specimen, container), Is.True);
            Assert.That(interaction.InteractionActivate(abductor, chamber), Is.True);
        });
        await Pair.RunSeconds(duration);

        await server.WaitAssertion(() =>
        {
            Assert.That(Balance(), Is.Zero, "No gland, no credits.");
            Assert.That(containers.IsEntityInContainer(specimen), Is.False, "A refused specimen is let out.");

            SwapHeartFor(specimen, Gland);

            var container = containers.GetContainer(chamber, chamberComp.ContainerId);
            Assert.That(containers.Insert(specimen, container), Is.True);
            Assert.That(interaction.InteractionActivate(abductor, chamber), Is.True);
        });
        await Pair.RunSeconds(duration);

        await server.WaitAssertion(() =>
        {
            Assert.That(ship.Comp.Experiments, Is.EqualTo(1));
            Assert.That(Balance(), Is.EqualTo(chamberComp.Credits + chamberComp.CleanWorkBonus));
            Assert.That(containers.IsEntityInContainer(specimen), Is.False);
            var position = transform.GetWorldPosition(specimen);
            Assert.That(Vector2.Distance(position, transform.ToWorldPosition(releasePoint)), Is.LessThan(0.1f));
        });
    }

    [Test]
    public async Task BleedingSpecimenEarnsNoBonus()
    {
        var (map, ship, abductor, specimen) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var containers = entMan.System<SharedContainerSystem>();
        EntityUid chamber = default;
        AbductorChamberComponent chamberComp = default!;

        await server.WaitPost(() =>
        {
            chamber = entMan.SpawnAtPosition(Chamber, map.GridCoords);
            chamberComp = entMan.GetComponent<AbductorChamberComponent>(chamber);
            entMan.System<SharedMindSystem>().ControlMob(ServerSession!.UserId, specimen);

            SwapHeartFor(specimen, Gland);
            entMan.System<BloodstreamSystem>().TryModifyBleedAmount(specimen, 5f);
        });
        await Pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            var container = containers.GetContainer(chamber, chamberComp.ContainerId);
            Assert.That(containers.Insert(specimen, container), Is.True);
            Assert.That(entMan.System<SharedInteractionSystem>().InteractionActivate(abductor, chamber), Is.True);
        });
        await Pair.RunSeconds((float) chamberComp.ExperimentDuration.TotalSeconds + 0.5f);

        await server.WaitAssertion(() =>
        {
            Assert.That(ship.Comp.Experiments, Is.EqualTo(1));
            Assert.That(Balance(), Is.EqualTo(chamberComp.Credits));
        });
    }

    [Test]
    public async Task ObservationEndsWhenTheUserLeavesTheConsole()
    {
        var (map, ship, abductor, _) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        EntityUid eye = default;

        await server.WaitAssertion(() =>
        {
            entMan.System<AbductorShipSystem>().SetStationGrid(ship, map.Grid);
            var console = entMan.SpawnAtPosition(ObservationConsole, map.GridCoords);
            Assert.That(entMan.System<SharedInteractionSystem>().InteractionActivate(abductor, console), Is.True);

            var observer = entMan.GetComponent<AbductorObserverComponent>(abductor);
            eye = observer.Eye;
            Assert.That(entMan.GetComponent<EyeComponent>(abductor).Target, Is.EqualTo(eye));
            Assert.That(entMan.GetComponent<AbductorObservationConsoleComponent>(console).ActionEntities, Is.Not.Empty);

            entMan.System<SharedTransformSystem>().SetCoordinates(abductor, map.GridCoords.Offset(new Vector2(20f, 0f)));
        });

        await Pair.RunSeconds(1f);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.HasComponent<AbductorObserverComponent>(abductor), Is.False);
            Assert.That(entMan.Deleted(eye), Is.True);
            Assert.That(entMan.GetComponent<EyeComponent>(abductor).Target, Is.Null);
        });
    }

    [Test]
    public async Task BatonCyclesItsModesOnlyForAbductors()
    {
        var (map, _, abductor, stranger) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;

        await server.WaitAssertion(() =>
        {
            var baton = entMan.SpawnAtPosition(Baton, map.GridCoords);
            var comp = entMan.GetComponent<AbductorBatonComponent>(baton);

            entMan.EventBus.RaiseLocalEvent(baton, new UseInHandEvent(stranger));
            Assert.That(comp.Mode, Is.EqualTo(AbductorBatonMode.Stun));

            foreach (var expected in new[] { AbductorBatonMode.Sleep, AbductorBatonMode.Cuff, AbductorBatonMode.Mark, AbductorBatonMode.Stun })
            {
                entMan.EventBus.RaiseLocalEvent(baton, new UseInHandEvent(abductor));
                Assert.That(comp.Mode, Is.EqualTo(expected));
            }
        });
    }

    [Test]
    public async Task AlienToolsSwapTheHeartForAGlandAndEarnTheCleanBonus()
    {
        var (map, ship, abductor, specimen) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var surgery = entMan.System<SurgerySystem>();
        var hands = entMan.System<SharedHandsSystem>();
        var buckle = entMan.System<SharedBuckleSystem>();
        var containers = entMan.System<SharedContainerSystem>();
        var tools = new Dictionary<string, EntityUid>();
        EntityUid torso = default;
        EntityUid chamber = default;
        AbductorChamberComponent chamberComp = default!;

        await server.WaitAssertion(() =>
        {
            var table = entMan.SpawnAtPosition(OperatingTable, map.GridCoords);
            chamber = entMan.SpawnAtPosition(Chamber, map.GridCoords);
            chamberComp = entMan.GetComponent<AbductorChamberComponent>(chamber);
            entMan.System<SharedTransformSystem>().SetCoordinates(specimen, map.GridCoords);
            entMan.System<SharedMindSystem>().ControlMob(ServerSession!.UserId, specimen);
            Assert.That(buckle.TryBuckle(specimen, abductor, table), Is.True);
            Assert.That(LimbTargetMap.TryGetOrganByCategory(entMan, entMan.GetComponent<BodyComponent>(specimen), "Torso", out torso), Is.True);

            foreach (var (_, _, tool) in HeartSwap)
            {
                if (!tools.ContainsKey(tool))
                    tools[tool] = entMan.SpawnAtPosition(tool, map.GridCoords);
            }
        });
        await Pair.RunTicksSync(5);

        var total = TimeSpan.Zero;
        foreach (var (procedure, step, tool) in HeartSwap)
        {
            var delay = TimeSpan.Zero;
            await server.WaitAssertion(() =>
            {
                var procedureEnt = surgery.GetSingleton(procedure);
                Assert.That(procedureEnt, Is.Not.Null, procedure);
                if (surgery.IsStepComplete(specimen, torso, step, procedureEnt!.Value))
                    return;

                if (hands.GetActiveItem(abductor) is { } held && held != tools[tool])
                    Assert.That(hands.TryDrop(abductor, held, checkActionBlocker: false), Is.True);

                if (hands.GetActiveItem(abductor) == null)
                    Assert.That(hands.TryPickupAnyHand(abductor, tools[tool], checkActionBlocker: false), Is.True, tool);

                Assert.That(surgery.TryDoSurgeryStep(specimen, torso, abductor, procedure, step, out var error), Is.True, $"{procedure}/{step}: {error}");
                delay = entMan.GetComponent<DoAfterComponent>(abductor).DoAfters.Values.Single(doAfter => !doAfter.Completed && !doAfter.Cancelled).Args.Delay;
            });

            if (delay <= TimeSpan.Zero)
                continue;

            total += delay;
            await Pair.RunSeconds((float) delay.TotalSeconds + 0.2f);

            await server.WaitAssertion(() =>
            {
                Assert.That(surgery.IsStepComplete(specimen, torso, step, surgery.GetSingleton(procedure)!.Value), Is.True, $"{procedure}/{step} did not finish.");
            });
        }

        await server.WaitAssertion(() =>
        {
            Assert.That(total.TotalSeconds, Is.InRange(18d, 23d));

            var body = entMan.GetComponent<BodyComponent>(specimen);
            var hearts = body.Organs!.ContainedEntities.Where(organ => entMan.GetComponent<OrganComponent>(organ).Category == HeartCategory).ToArray();
            Assert.That(hearts, Has.Length.EqualTo(1));
            Assert.That(entMan.HasComponent<AbductorGlandComponent>(hearts[0]), Is.True);

            Assert.That(buckle.TryUnbuckle(specimen, abductor), Is.True);
            Assert.That(hands.TryDrop(abductor, checkActionBlocker: false), Is.True);
            Assert.That(containers.Insert(specimen, containers.GetContainer(chamber, chamberComp.ContainerId)), Is.True);
            Assert.That(entMan.System<SharedInteractionSystem>().InteractionActivate(abductor, chamber), Is.True);
        });
        await Pair.RunSeconds((float) chamberComp.ExperimentDuration.TotalSeconds + 0.5f);

        await server.WaitAssertion(() =>
        {
            Assert.That(ship.Comp.Experiments, Is.EqualTo(1));
            Assert.That(Balance(), Is.EqualTo(chamberComp.Credits + chamberComp.CleanWorkBonus));
        });
    }

    [Test]
    public async Task BatonSubduesSleepsCuffsAndMarksASpecimen()
    {
        var (map, ship, abductor, specimen) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var batonSystem = entMan.System<AbductorBatonSystem>();
        EntityUid baton = default;
        AbductorBatonComponent batonComp = default!;

        void Hit()
        {
            var hit = new MeleeHitEvent(new HashSet<EntityUid> { specimen }, abductor, baton, new DamageSpecifier(), null);
            entMan.EventBus.RaiseLocalEvent(baton, hit);
        }

        await server.WaitAssertion(() =>
        {
            entMan.System<SharedTransformSystem>().SetCoordinates(specimen, map.GridCoords);
            baton = entMan.SpawnAtPosition(Baton, map.GridCoords);
            batonComp = entMan.GetComponent<AbductorBatonComponent>(baton);
            Assert.That(entMan.System<SharedHandsSystem>().TryPickupAnyHand(abductor, baton, checkActionBlocker: false), Is.True);

            entMan.EventBus.RaiseLocalEvent(baton, new UseInHandEvent(abductor));
            Assert.That(batonComp.Mode, Is.EqualTo(AbductorBatonMode.Sleep));
            Hit();
            Assert.That(entMan.HasComponent<SleepingComponent>(specimen), Is.False, "A specimen on its feet cannot be put to sleep.");

            entMan.EventBus.RaiseLocalEvent(baton, new UseInHandEvent(abductor));
            entMan.EventBus.RaiseLocalEvent(baton, new UseInHandEvent(abductor));
            Assert.That(batonComp.Mode, Is.EqualTo(AbductorBatonMode.Mark));
            Hit();
            entMan.EventBus.RaiseLocalEvent(baton, new UseInHandEvent(abductor));
            Assert.That(batonComp.Mode, Is.EqualTo(AbductorBatonMode.Stun));
            for (var i = 1; i < batonComp.StunHits; i++)
            {
                Hit();
            }
        });
        await Pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            Assert.That(ship.Comp.Marked, Is.Null, "A specimen on its feet cannot be marked.");
            Assert.That(batonSystem.IsSubdued(specimen), Is.False, "The specimen stays up until the last of the stun hits.");
            Hit();
        });
        await Pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            Assert.That(batonSystem.IsSubdued(specimen), Is.True);

            entMan.EventBus.RaiseLocalEvent(baton, new UseInHandEvent(abductor));
            Assert.That(batonComp.Mode, Is.EqualTo(AbductorBatonMode.Sleep));
            for (var i = 1; i < batonComp.SleepHits; i++)
            {
                Hit();
            }

            Assert.That(entMan.HasComponent<SleepingComponent>(specimen), Is.False, "The specimen stays awake until the last of the sleep hits.");
            Hit();
        });
        await Pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.HasComponent<SleepingComponent>(specimen), Is.True);
            entMan.EventBus.RaiseLocalEvent(baton, new UseInHandEvent(abductor));
            Assert.That(batonComp.Mode, Is.EqualTo(AbductorBatonMode.Cuff));
            Hit();
        });
        await Pair.RunSeconds((float) batonComp.CuffDelay.TotalSeconds + 0.5f);

        await server.WaitAssertion(() =>
        {
            var cuffable = entMan.GetComponent<CuffableComponent>(specimen);
            Assert.That(entMan.System<SharedCuffableSystem>().IsCuffed((specimen, cuffable)), Is.True);
            entMan.EventBus.RaiseLocalEvent(baton, new UseInHandEvent(abductor));
            Assert.That(batonComp.Mode, Is.EqualTo(AbductorBatonMode.Mark));
            Hit();
        });
        await Pair.RunSeconds((float) batonComp.MarkDelay.TotalSeconds + 0.5f);

        await server.WaitAssertion(() => Assert.That(ship.Comp.Marked, Is.EqualTo(specimen)));
    }

    [Test]
    public async Task OneShotGlandStopsAfterItsUses()
    {
        var (_, _, _, specimen) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;

        await server.WaitAssertion(() =>
        {
            SwapHeartFor(specimen, FastGland);
            entMan.System<AbductorGlandSystem>().WakeAll(specimen);
        });
        await Pair.RunSeconds(5f);

        await server.WaitAssertion(() =>
        {
            Assert.That(CountEggs(), Is.EqualTo(2));
        });
    }

    [Test]
    public async Task PassiveGlandWorksOnlyWhileInTheBody()
    {
        var (_, _, _, specimen) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var containers = entMan.System<SharedContainerSystem>();

        await server.WaitAssertion(() =>
        {
            var gland = SwapHeartFor(specimen, PassiveGland);
            Assert.That(entMan.HasComponent<StepTriggerImmuneComponent>(specimen), Is.False, "A sleeping gland does nothing.");

            entMan.System<AbductorGlandSystem>().WakeAll(specimen);
            Assert.That(entMan.HasComponent<StepTriggerImmuneComponent>(specimen), Is.True);

            Assert.That(containers.Remove(gland, entMan.GetComponent<BodyComponent>(specimen).Organs!), Is.True);
            Assert.That(entMan.HasComponent<StepTriggerImmuneComponent>(specimen), Is.False);
        });
    }

    [Test]
    public async Task OutburstGlandSwapsOneTypedMessagePerInterval()
    {
        var (_, _, _, specimen) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var chat = entMan.System<ChatSystem>();
        var glands = entMan.System<AbductorGlandSystem>();
        var loc = server.ResolveDependency<ILocalizationManager>();
        const string said = "Dzień dobry.";
        var lines = new List<object>();

        await server.WaitAssertion(() =>
        {
            SwapHeartFor(specimen, OutburstAlwaysGland);
            Assert.That(chat.TransformSpeech(specimen, said, typed: true), Is.EqualTo(said), "A sleeping gland does nothing.");

            glands.WakeAll(specimen);
            Assert.That(chat.TransformSpeech(specimen, said, typed: true), Is.EqualTo(said), "The first interval has not passed yet.");

            var dataset = entMan.GetComponent<AbductorSpeechSwapComponent>(specimen).Lines;
            foreach (var key in server.ProtoMan.Index<LocalizedDatasetPrototype>(dataset).Values)
            {
                Assert.That(loc.TryGetString(key, out var line, ("speaker", specimen)), Is.True, key);
                lines.Add(line!);
            }
        });

        await Pair.RunSeconds(1.5f);

        await server.WaitAssertion(() =>
        {
            Assert.That(chat.TransformSpeech(specimen, said), Is.EqualTo(said), "Scripted speech is left alone.");
            Assert.That(chat.TransformSpeech(specimen, said, typed: true), Is.AnyOf(lines.ToArray()), "Scripted speech keeps the roll.");
            Assert.That(chat.TransformSpeech(specimen, said, typed: true), Is.EqualTo(said), "Only one message per interval.");
        });

        await Pair.RunSeconds(1.5f);

        await server.WaitAssertion(() =>
        {
            var swap = entMan.GetComponent<AbductorSpeechSwapComponent>(specimen);
            var nextRoll = swap.NextRoll;
            chat.TrySendInGameICMessage(specimen, said, InGameICChatType.Speak, false);
            Assert.That(swap.NextRoll, Is.EqualTo(nextRoll), "A message without a player is not typed.");

            entMan.System<SharedMindSystem>().ControlMob(ServerSession!.UserId, specimen);
            chat.TrySendInGameICMessage(specimen, said, InGameICChatType.Speak, ChatTransmitRange.Normal, player: ServerSession);
            Assert.That(swap.NextRoll, Is.GreaterThan(nextRoll), "A message from the player's session is typed.");

            SwapHeartFor(specimen, OutburstNeverGland);
            glands.WakeAll(specimen);
            Assert.That(entMan.HasComponent<AbductorSpeechSwapComponent>(specimen), Is.True);
        });

        await Pair.RunSeconds(1.5f);

        await server.WaitAssertion(() =>
        {
            Assert.That(chat.TransformSpeech(specimen, said, typed: true), Is.EqualTo(said), "A lost roll keeps the message.");
        });
    }

    [Test]
    public async Task ExperimentAdvancesTheObjectiveAndLeavesAnObsession()
    {
        var (map, ship, abductor, specimen) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var containers = entMan.System<SharedContainerSystem>();
        var minds = entMan.System<SharedMindSystem>();
        var objectives = entMan.System<SharedObjectivesSystem>();
        EntityUid chamber = default;
        AbductorChamberComponent chamberComp = default!;
        EntityUid objective = default;
        Entity<MindComponent> abductorMind = default;

        await server.WaitPost(() =>
        {
            chamber = entMan.SpawnAtPosition(Chamber, map.GridCoords);
            chamberComp = entMan.GetComponent<AbductorChamberComponent>(chamber);
            minds.ControlMob(ServerSession!.UserId, specimen);
            SwapHeartFor(specimen, Gland);

            Assert.That(minds.TryGetMind(abductor, out var mindId, out var mind), Is.True);
            abductorMind = (mindId, mind!);
            Assert.That(objectives.TryCreateObjective(abductorMind, LoneObjective, out var created), Is.True);
            objective = created!.Value;
        });
        await Pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            Assert.That(objectives.GetProgress(objective, abductorMind), Is.Zero);
            Assert.That(containers.Insert(specimen, containers.GetContainer(chamber, chamberComp.ContainerId)), Is.True);
            Assert.That(entMan.System<SharedInteractionSystem>().InteractionActivate(abductor, chamber), Is.True);
        });
        await Pair.RunSeconds((float) chamberComp.ExperimentDuration.TotalSeconds + 0.5f);

        await server.WaitAssertion(() =>
        {
            Assert.That(ship.Comp.Experiments, Is.EqualTo(1));
            Assert.That(objectives.GetProgress(objective, abductorMind), Is.EqualTo(1f / 3f).Within(0.001f));

            var gland = entMan.GetComponent<BodyComponent>(specimen).Organs!.ContainedEntities
                .First(entMan.HasComponent<AbductorGlandComponent>);
            Assert.That(entMan.GetComponent<AbductorGlandComponent>(gland).Awake, Is.True);

            Assert.That(minds.TryGetMind(specimen, out _, out var specimenMind), Is.True);
            Assert.That(specimenMind!.Objectives.Any(entMan.HasComponent<CustomObjectiveConditionComponent>), Is.True);
            Assert.That(specimenMind.MindRoleContainer.ContainedEntities
                .Any(role => entMan.GetComponent<MindRoleComponent>(role).Subtype == "role-subtype-abductee"), Is.True);
        });
    }

    [Test]
    public async Task MothershipOrderPaysItsBonusWhenTheOrganIsReplaced()
    {
        var (map, ship, abductor, specimen) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var containers = entMan.System<SharedContainerSystem>();
        var prototypes = server.ProtoMan;
        EntityUid chamber = default;
        AbductorChamberComponent chamberComp = default!;

        await server.WaitPost(() =>
        {
            chamber = entMan.SpawnAtPosition(Chamber, map.GridCoords);
            chamberComp = entMan.GetComponent<AbductorChamberComponent>(chamber);
            entMan.System<SharedMindSystem>().ControlMob(ServerSession!.UserId, specimen);
            SwapHeartFor(specimen, Gland);
        });
        await Pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            entMan.System<AbductorOrderSystem>().Issue(ship, specimen);
            var order = prototypes.Index(entMan.GetComponent<AbductorOrderComponent>(specimen).Order);
            Assert.That(order.FromDonor, Is.False, "With one specimen aboard there is no donor to take from.");

            var body = entMan.GetComponent<BodyComponent>(specimen);
            Assert.That(LimbTargetMap.TryGetOrganByCategory(entMan, body, order.Category, out var organ), Is.True);
            var replacement = entMan.SpawnAtPosition(entMan.GetComponent<MetaDataComponent>(organ).EntityPrototype!.ID, map.GridCoords);
            Assert.That(containers.Remove(organ, body.Organs!), Is.True);
            entMan.DeleteEntity(organ);
            Assert.That(containers.Insert(replacement, body.Organs!), Is.True);

            Assert.That(containers.Insert(specimen, containers.GetContainer(chamber, chamberComp.ContainerId)), Is.True);
            Assert.That(entMan.System<SharedInteractionSystem>().InteractionActivate(abductor, chamber), Is.True);
        });
        await Pair.RunSeconds((float) chamberComp.ExperimentDuration.TotalSeconds + 0.5f);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.HasComponent<AbductorOrderComponent>(specimen), Is.False);
            Assert.That(Balance(), Is.EqualTo(chamberComp.Credits + chamberComp.CleanWorkBonus + chamberComp.OrderBonus));
        });
    }

    [Test]
    public async Task ConsoleServesOnlyAbductorsAndTheCowArrivesOnTheTelepad()
    {
        var (map, _, abductor, specimen) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        await Pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            var telepad = entMan.SpawnAtPosition(Telepad, map.GridCoords);
            var query = entMan.EntityQueryEnumerator<AbductorStatusConsoleComponent>();
            Assert.That(query.MoveNext(out var console, out _), Is.True);

            var denied = new ActivatableUIOpenAttemptEvent(specimen, true);
            entMan.EventBus.RaiseLocalEvent(console, denied);
            Assert.That(denied.Cancelled, Is.True);

            var allowed = new ActivatableUIOpenAttemptEvent(abductor, true);
            entMan.EventBus.RaiseLocalEvent(console, allowed);
            Assert.That(allowed.Cancelled, Is.False);

            entMan.EventBus.RaiseLocalEvent(abductor, new AbductorCowDeliveryEvent());
            var transform = entMan.System<SharedTransformSystem>();
            var padPosition = transform.GetWorldPosition(telepad);
            var cows = 0;
            var metas = entMan.EntityQueryEnumerator<MetaDataComponent, TransformComponent>();
            while (metas.MoveNext(out _, out var meta, out var xform))
            {
                if (meta.EntityPrototype?.ID == "MobCow" && Vector2.Distance(transform.GetWorldPosition(xform), padPosition) < 0.1f)
                    cows++;
            }

            Assert.That(cows, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task CreditsBuyEquipmentFromTheConsole()
    {
        var (_, _, abductor, _) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;

        await server.WaitAssertion(() =>
        {
            var query = entMan.EntityQueryEnumerator<AbductorStatusConsoleComponent, StoreComponent>();
            Assert.That(query.MoveNext(out var console, out _, out var store), Is.True);
            Assert.That(store!.FullListingsCatalog.Count(listing => listing.Categories.Contains("AbductorEquipment")), Is.EqualTo(8));

            var hands = entMan.System<SharedHandsSystem>();
            Assert.That(hands.TryDrop(abductor, checkActionBlocker: false) || hands.GetActiveItem(abductor) == null, Is.True);

            entMan.EventBus.RaiseLocalEvent(console, new StoreBuyListingMessage("AbductorStoreHelmet", null) { Actor = abductor });
            Assert.That(hands.GetActiveItem(abductor), Is.Null, "With no credits nothing is bought.");

            entMan.System<SharedStoreSystem>().TryAddCurrency(new Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2> { [Credit] = 1 }, console, store);
            entMan.EventBus.RaiseLocalEvent(console, new StoreBuyListingMessage("AbductorStoreHelmet", null) { Actor = abductor });
            Assert.That(hands.GetActiveItem(abductor), Is.Not.Null);
            Assert.That(Balance(), Is.Zero);
        });
    }

    [Test]
    public async Task ShrinkRayEffectHalvesTheTargetForItsDuration()
    {
        var (_, _, _, specimen) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var scale = entMan.System<SharedScaleVisualsSystem>();

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.System<StatusEffectsSystem>().TrySetStatusEffectDuration(specimen, ShrinkEffect, TimeSpan.FromSeconds(1)), Is.True);
            Assert.That(scale.GetSpriteScale(specimen), Is.EqualTo(new Vector2(0.5f, 0.5f)));
        });
        await Pair.RunSeconds(2f);

        await server.WaitAssertion(() =>
        {
            Assert.That(scale.GetSpriteScale(specimen), Is.EqualTo(Vector2.One));
            Assert.That(entMan.HasComponent<ScaleVisualsComponent>(specimen), Is.False);
        });
    }

    [Test]
    public async Task EventRotationSkipsTheRuleUntilItsCVarIsOn()
    {
        await Pair.CreateTestMap();
        var server = Pair.Server;
        var events = server.EntMan.System<EventManagerSystem>();
        var config = server.ResolveDependency<IConfigurationManager>();
        var prototype = server.ProtoMan.Index<EntityPrototype>(RotationRule);
        Assert.That(prototype.TryComp<StationEventComponent>(out var stationEvent, server.EntMan.ComponentFactory), Is.True);

        await server.WaitAssertion(() =>
        {
            Assert.That(config.GetCVar(CCVars.AbductorsEnabled), Is.False);
            Assert.That(events.CanRun(prototype, stationEvent!, 100, TimeSpan.FromHours(1)), Is.False);

            config.SetCVar(CCVars.AbductorsEnabled, true);
            Assert.That(events.CanRun(prototype, stationEvent!, 100, TimeSpan.FromHours(1)), Is.True);
            config.SetCVar(CCVars.AbductorsEnabled, false);
        });
    }

    [Test]
    public async Task OnlyAnAwakeSpecimenCanWalkOutOfTheChamber()
    {
        var (map, _, _, specimen) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var containers = entMan.System<SharedContainerSystem>();

        await server.WaitAssertion(() =>
        {
            var chamber = entMan.SpawnAtPosition(Chamber, map.GridCoords);
            var container = containers.GetContainer(chamber, entMan.GetComponent<AbductorChamberComponent>(chamber).ContainerId);
            var move = new ContainerRelayMovementEntityEvent(specimen);

            Assert.That(containers.Insert(specimen, container), Is.True);
            entMan.EventBus.RaiseLocalEvent(chamber, ref move);
            Assert.That(containers.IsEntityInContainer(specimen), Is.False, "An awake specimen walks out.");

            entMan.System<SharedStunSystem>().TryUpdateParalyzeDuration(specimen, TimeSpan.FromSeconds(30));
            Assert.That(containers.Insert(specimen, container), Is.True);
            entMan.EventBus.RaiseLocalEvent(chamber, ref move);
            Assert.That(containers.IsEntityInContainer(specimen), Is.True, "A subdued specimen stays inside.");
        });
    }

    [Test]
    public async Task BatonCuffsCanBeTakenOff()
    {
        var (map, _, abductor, specimen) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;

        await server.WaitAssertion(() =>
        {
            var cuffSystem = entMan.System<SharedCuffableSystem>();
            var cuffable = entMan.GetComponent<CuffableComponent>(specimen);
            var baton = entMan.SpawnAtPosition(Baton, map.GridCoords);
            var coordinates = entMan.GetComponent<TransformComponent>(specimen).Coordinates;
            var cuffs = entMan.SpawnAtPosition(entMan.GetComponent<AbductorBatonComponent>(baton).Cuffs, coordinates);

            Assert.That(cuffSystem.TryAddNewCuffs(specimen, abductor, cuffs, cuffable), Is.True);
            Assert.That(cuffSystem.IsCuffed((specimen, cuffable)), Is.True);

            cuffSystem.Uncuff((specimen, cuffable), abductor, cuffs);
            Assert.That(cuffSystem.IsCuffed((specimen, cuffable)), Is.False);
        });
    }

    [Test]
    public async Task GlandArcsDoNotBlowUpWhatTheyHit()
    {
        var (map, _, _, specimen) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        EntityUid rod = default;

        await server.WaitAssertion(() =>
        {
            rod = entMan.SpawnAtPosition(LightningRod, map.GridCoords.Offset(new Vector2(2f, 0f)));
            var arcs = entMan.SpawnAtPosition(ArcsTrigger, map.GridCoords);
            Assert.That(entMan.System<TriggerSystem>().Trigger(arcs, specimen), Is.True);
        });
        await Pair.RunTicksSync(5);

        await server.WaitAssertion(() => Assert.That(entMan.Deleted(rod), Is.False));
    }

    [Test]
    public async Task TelepadLeavesMobsInContainersBehind()
    {
        var (map, _, abductor, specimen) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var containers = entMan.System<SharedContainerSystem>();
        var transform = entMan.System<SharedTransformSystem>();
        var landing = map.GridCoords.Offset(new Vector2(1.5f, 0.5f));

        await server.WaitAssertion(() =>
        {
            entMan.System<SharedMapSystem>().SetTile(map.Grid, landing, map.Tile.Tile);
            var telepad = entMan.SpawnAtPosition(Telepad, map.GridCoords);
            var chamber = entMan.SpawnAtPosition(Chamber, map.GridCoords);
            var container = containers.GetContainer(chamber, entMan.GetComponent<AbductorChamberComponent>(chamber).ContainerId);
            Assert.That(containers.Insert(specimen, container), Is.True);

            transform.SetCoordinates(abductor, entMan.GetComponent<TransformComponent>(telepad).Coordinates);
            entMan.System<AbductorShipSystem>().BeginWarp(landing, landing, TimeSpan.FromSeconds(0.1), telepad: telepad);
        });
        await Pair.RunSeconds(0.5f);

        await server.WaitAssertion(() =>
        {
            Assert.That(containers.IsEntityInContainer(specimen), Is.True);
            Assert.That(Vector2.Distance(transform.GetWorldPosition(abductor), transform.ToWorldPosition(landing)), Is.LessThan(0.1f));
        });
    }

    [Test]
    public async Task FailedRetrievalKeepsTheMark()
    {
        var (map, ship, abductor, specimen) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var containers = entMan.System<SharedContainerSystem>();

        await server.WaitAssertion(() =>
        {
            entMan.SpawnAtPosition(Telepad, map.GridCoords);
            var chamber = entMan.SpawnAtPosition(Chamber, map.GridCoords);
            var marked = new AbductorSpecimenMarkedEvent(specimen);
            entMan.EventBus.RaiseLocalEvent(abductor, ref marked);
            entMan.System<SharedStunSystem>().TryUpdateParalyzeDuration(specimen, TimeSpan.FromSeconds(30));
            Assert.That(entMan.System<AbductorShipSystem>().TryRetrieve(ship, abductor, TimeSpan.FromSeconds(0.1)), Is.True);
            Assert.That(ship.Comp.Marked, Is.Null);

            var container = containers.GetContainer(chamber, entMan.GetComponent<AbductorChamberComponent>(chamber).ContainerId);
            Assert.That(containers.Insert(specimen, container), Is.True);
        });
        await Pair.RunSeconds(0.5f);

        await server.WaitAssertion(() =>
        {
            Assert.That(ship.Comp.Marked, Is.EqualTo(specimen));
            Assert.That(entMan.HasComponent<AbductorSpecimenComponent>(specimen), Is.False);
        });
    }

    [Test]
    public async Task ReturnPointSkipsTilesNobodyCanLandOn()
    {
        var (map, ship, _, specimen) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var shipSystem = entMan.System<AbductorShipSystem>();
        var point = map.GridCoords.Offset(new Vector2(1.5f, 0.5f));

        await server.WaitAssertion(() =>
        {
            shipSystem.SetReleasePoint(ship, point);
            Assert.That(shipSystem.GetReturnPoint(ship, specimen), Is.Null, "There is no floor there.");

            entMan.System<SharedMapSystem>().SetTile(map.Grid, point, map.Tile.Tile);
            Assert.That(shipSystem.GetReturnPoint(ship, specimen), Is.EqualTo(point));

            entMan.SpawnAtPosition(Wall, point);
            Assert.That(shipSystem.GetReturnPoint(ship, specimen), Is.Null, "A wall stands there.");
        });
    }

    [Test]
    public async Task CrawlingIsNotBeingSubdued()
    {
        var (_, _, _, specimen) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;

        await server.WaitAssertion(() =>
        {
            var baton = entMan.System<AbductorBatonSystem>();
            Assert.That(baton.IsSubdued(specimen), Is.False);

            Assert.That(entMan.System<SharedStunSystem>().TryKnockdown(specimen, TimeSpan.FromSeconds(5), true, autoStand: false, drop: false, force: true), Is.True);
            Assert.That(entMan.HasComponent<KnockedDownComponent>(specimen), Is.True);
            Assert.That(baton.IsSubdued(specimen), Is.False);
        });
    }

    [Test]
    public async Task WideSwingSharesItsStaminaDamage()
    {
        var (map, _, abductor, specimen) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;

        await server.WaitAssertion(() =>
        {
            var second = entMan.SpawnAtPosition(MobHuman, map.GridCoords.Offset(new Vector2(1f, 0f)));
            var baton = entMan.SpawnAtPosition(Baton, map.GridCoords);
            var stun = entMan.System<AbductorBatonSystem>().GetStunDamage(
                entMan.GetComponent<AbductorBatonComponent>(baton),
                entMan.GetComponent<StaminaComponent>(specimen));
            var hit = new MeleeHitEvent(new HashSet<EntityUid> { specimen, second }, abductor, baton, new DamageSpecifier(), null);
            entMan.EventBus.RaiseLocalEvent(baton, hit);

            Assert.That(entMan.GetComponent<StaminaComponent>(specimen).StaminaDamage, Is.EqualTo(stun / 2f).Within(0.01f));
            Assert.That(entMan.GetComponent<StaminaComponent>(second).StaminaDamage, Is.EqualTo(stun / 2f).Within(0.01f));
        });
    }

    [Test]
    public async Task ExperimentCountOutlivesTheShip()
    {
        var (_, ship, abductor, specimen) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var shipSystem = entMan.System<AbductorShipSystem>();

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.System<SharedMindSystem>().TryGetMind(abductor, out var mindId, out _), Is.True);
            shipSystem.RecordExperiment(ship, specimen, true, 0, [], null);
            Assert.That(shipSystem.GetExperiments(mindId), Is.EqualTo(1));

            entMan.RemoveComponent<AbductorShipComponent>(ship);
            Assert.That(shipSystem.GetExperiments(mindId), Is.EqualTo(1));
        });
    }

    [Test]
    public async Task GlandComponentsAddedAtRuntimeReachTheClient()
    {
        var (map, _, _, specimen) = await SetUpCrew();
        var server = Pair.Server;
        var client = Pair.Client;
        var entMan = server.EntMan;
        EntityUid neighbour = default;

        await server.WaitPost(() =>
        {
            entMan.System<SharedMindSystem>().ControlMob(ServerSession!.UserId, specimen);
            neighbour = entMan.SpawnAtPosition(MobHuman, map.GridCoords.Offset(new Vector2(1f, 1f)));
            SwapHeartFor(specimen, StealthGland);
            SwapHeartFor(neighbour, PassiveGland);
            entMan.System<AbductorGlandSystem>().WakeAll(specimen);
            entMan.System<AbductorGlandSystem>().WakeAll(neighbour);
        });
        await Pair.RunTicksSync(10);

        float minVisibility = default, passiveRate = default, movementRate = default;
        string[] whitelist = default;
        await server.WaitAssertion(() =>
        {
            minVisibility = entMan.GetComponent<StealthComponent>(specimen).MinVisibility;
            var onMove = entMan.GetComponent<StealthOnMoveComponent>(specimen);
            passiveRate = onMove.PassiveVisibilityRate;
            movementRate = onMove.MovementVisibilityRate;
            whitelist = entMan.GetComponent<StepTriggerImmuneComponent>(neighbour).Whitelist.Components;
        });

        var clientSpecimen = Pair.ToClientUid(specimen);
        var clientNeighbour = Pair.ToClientUid(neighbour);
        await client.WaitAssertion(() =>
        {
            Assert.That(client.EntMan.GetComponent<StealthComponent>(clientSpecimen).MinVisibility, Is.EqualTo(minVisibility));
            var onMove = client.EntMan.GetComponent<StealthOnMoveComponent>(clientSpecimen);
            Assert.That(onMove.PassiveVisibilityRate, Is.EqualTo(passiveRate));
            Assert.That(onMove.MovementVisibilityRate, Is.EqualTo(movementRate));
            Assert.That(client.EntMan.GetComponent<StepTriggerImmuneComponent>(clientNeighbour).Whitelist.Components, Is.EquivalentTo(whitelist));
        });
    }

    [Test]
    public async Task OnlyAGlandThatHasWorkedIsWorthAnything()
    {
        var (map, _, abductor, specimen) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var pricing = entMan.System<PricingSystem>();
        var containers = entMan.System<SharedContainerSystem>();
        EntityUid gland = default;
        EntityUid research = default;
        var points = 0;
        var dormantPrice = 0.0;

        await server.WaitAssertion(() =>
        {
            research = entMan.SpawnAtPosition(ResearchServer, map.GridCoords);
            gland = SwapHeartFor(specimen, Gland);
            points = entMan.GetComponent<ResearchServerComponent>(research).Points;

            Assert.That(containers.Remove(gland, entMan.GetComponent<BodyComponent>(specimen).Organs!), Is.True);
            dormantPrice = pricing.GetPrice(gland);
            var dormant = new AfterInteractEvent(abductor, gland, research, map.GridCoords, true);
            entMan.EventBus.RaiseLocalEvent(gland, dormant);
        });
        await Pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.EntityExists(gland), Is.True, "The server does not take a gland nobody carried.");
            Assert.That(entMan.GetComponent<ResearchServerComponent>(research).Points, Is.EqualTo(points), "A gland nobody carried holds no data.");

            var organs = entMan.GetComponent<BodyComponent>(specimen).Organs!;
            Assert.That(containers.Insert(gland, organs), Is.True);
            entMan.System<AbductorGlandSystem>().WakeAll(specimen);
            Assert.That(containers.Remove(gland, organs), Is.True);

            var comp = entMan.GetComponent<AbductorGlandComponent>(gland);
            Assert.That(pricing.GetPrice(gland), Is.EqualTo(dormantPrice + comp.TrophyPrice));

            var used = new AfterInteractEvent(abductor, gland, research, map.GridCoords, true);
            entMan.EventBus.RaiseLocalEvent(gland, used);
            Assert.That(entMan.GetComponent<ResearchServerComponent>(research).Points, Is.EqualTo(points + comp.TrophyPoints));
        });
        await Pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.EntityExists(gland), Is.False, "The server uses the gland up.");
        });
    }

    [Test]
    public async Task PulseFiresAnAwakeGlandAndThenLetsItRest()
    {
        var (_, _, _, specimen) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var glands = entMan.System<AbductorGlandSystem>();
        EntityUid gland = default;

        await server.WaitAssertion(() =>
        {
            gland = SwapHeartFor(specimen, Gland);
            Assert.That(glands.Pulse(specimen), Is.EqualTo(AbductorPulseResult.NoGland), "A gland the chamber has not woken ignores pulses.");

            glands.WakeAll(specimen);
            Assert.That(glands.HasAwakeGland(specimen), Is.True);
            Assert.That(glands.Pulse(specimen), Is.EqualTo(AbductorPulseResult.Fired));
            Assert.That(glands.Pulse(specimen), Is.EqualTo(AbductorPulseResult.Recharging));
        });

        await Pair.RunSeconds((float) entMan.GetComponent<AbductorGlandComponent>(gland).PulseCooldown.TotalSeconds + 1f);

        await server.WaitAssertion(() =>
        {
            Assert.That(glands.Pulse(specimen), Is.EqualTo(AbductorPulseResult.Fired));

            entMan.DeleteEntity(gland);
            SwapHeartlessFor(specimen, PassiveGland);
            glands.WakeAll(specimen);
            Assert.That(glands.Pulse(specimen), Is.EqualTo(AbductorPulseResult.Passive));
        });
    }

    [Test]
    public async Task MindSwapRunsOutAndPutsBothMindsBack()
    {
        var (map, ship, _, first) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var minds = entMan.System<SharedMindSystem>();
        var swaps = entMan.System<AbductorMindSwapSystem>();
        var duration = TimeSpan.FromSeconds(2);
        EntityUid second = default;
        EntityUid firstMind = default;
        EntityUid secondMind = default;

        await server.WaitAssertion(() =>
        {
            second = entMan.SpawnAtPosition(MobHuman, map.GridCoords.Offset(new Vector2(1f, 1f)));
            firstMind = minds.CreateMind(null, "first");
            secondMind = minds.CreateMind(null, "second");
            minds.TransferTo(firstMind, first);
            minds.TransferTo(secondMind, second);

            Assert.That(swaps.Swap(ship, first, second, duration), Is.True);
            Assert.That(entMan.GetComponent<MindComponent>(firstMind).OwnedEntity, Is.EqualTo(second));
            Assert.That(entMan.GetComponent<MindComponent>(secondMind).OwnedEntity, Is.EqualTo(first));
            Assert.That(swaps.Swap(ship, first, second, duration), Is.False, "Swapped specimens cannot be swapped again.");
        });

        await Pair.RunSeconds((float) duration.TotalSeconds + 2f);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.GetComponent<MindComponent>(firstMind).OwnedEntity, Is.EqualTo(first));
            Assert.That(entMan.GetComponent<MindComponent>(secondMind).OwnedEntity, Is.EqualTo(second));
            Assert.That(entMan.HasComponent<AbductorMindSwapComponent>(first), Is.False);
            Assert.That(entMan.HasComponent<AbductorMindSwapComponent>(second), Is.False);
        });
    }

    [Test]
    public async Task MindSwapLeavesAMindWhoseBodyIsGone()
    {
        var (map, ship, _, first) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var minds = entMan.System<SharedMindSystem>();
        var duration = TimeSpan.FromSeconds(2);
        EntityUid second = default;
        EntityUid firstMind = default;
        EntityUid secondMind = default;

        await server.WaitAssertion(() =>
        {
            second = entMan.SpawnAtPosition(MobHuman, map.GridCoords.Offset(new Vector2(1f, 1f)));
            firstMind = minds.CreateMind(null, "first");
            secondMind = minds.CreateMind(null, "second");
            minds.TransferTo(firstMind, first);
            minds.TransferTo(secondMind, second);
            Assert.That(entMan.System<AbductorMindSwapSystem>().Swap(ship, first, second, duration), Is.True);
        });

        await Pair.RunTicksSync(5);
        await server.WaitPost(() => entMan.DeleteEntity(first));
        await Pair.RunSeconds((float) duration.TotalSeconds + 2f);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.GetComponent<MindComponent>(secondMind).OwnedEntity, Is.EqualTo(second), "The mind whose body survived goes home.");
            Assert.That(entMan.GetComponent<MindComponent>(firstMind).OwnedEntity, Is.Not.EqualTo(second));
            Assert.That(entMan.HasComponent<AbductorMindSwapComponent>(second), Is.False);
        });
    }

    [Test]
    public async Task ChamberSwapsMindsOnlyUnderAMindSwapHypothesis()
    {
        var (map, ship, abductor, first) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var containers = entMan.System<SharedContainerSystem>();
        var minds = entMan.System<SharedMindSystem>();
        var hypotheses = entMan.System<AbductorHypothesisSystem>();
        var shipSystem = entMan.System<AbductorShipSystem>();
        var verbs = entMan.System<SharedVerbSystem>();
        var far = map.GridCoords.Offset(new Vector2(60f, 0f));
        var dummies = await server.AddDummySessions(1);
        await Pair.RunTicksSync(5);
        EntityUid chamber = default;
        EntityUid second = default;
        EntityUid firstMind = default;
        EntityUid secondMind = default;
        AbductorChamberComponent chamberComp = default!;
        AbductorResearchProgramComponent program = default!;
        Entity<MindComponent> abductorMind = default;

        await server.WaitAssertion(() =>
        {
            chamber = entMan.SpawnAtPosition(Chamber, map.GridCoords);
            chamberComp = entMan.GetComponent<AbductorChamberComponent>(chamber);
            second = entMan.SpawnAtPosition(MobHuman, map.GridCoords);
            entMan.EnsureComponent<AbductorSpecimenComponent>(second);
            minds.ControlMob(ServerSession!.UserId, first);
            minds.ControlMob(dummies[0].UserId, second);
            Assert.That(minds.TryGetMind(first, out firstMind, out _), Is.True);
            Assert.That(minds.TryGetMind(second, out secondMind, out _), Is.True);
            Assert.That(minds.TryGetMind(abductor, out var mindId, out var mindComp), Is.True);
            abductorMind = (mindId, mindComp!);

            // The test map has no air and the hypotheses take minutes to come round.
            var godmode = entMan.System<SharedGodmodeSystem>();
            godmode.EnableGodmode(abductor);
            godmode.EnableGodmode(first);
            godmode.EnableGodmode(second);

            var glands = entMan.System<AbductorGlandSystem>();
            SwapHeartFor(first, PassiveGland);
            SwapHeartFor(second, PassiveGland);
            glands.WakeAll(first);
            glands.WakeAll(second);

            Assert.That(entMan.System<AbductorMindSwapSystem>().CanSwap(first), Is.True);
            Assert.That(entMan.System<AbductorMindSwapSystem>().CanSwap(second), Is.True);
            Assert.That(hypotheses.IsSwapAuthorised(ship, first, second, out _), Is.False, "Without a hypothesis that asks for it the chamber does not swap minds.");
            Assert.That(containers.Insert(first, containers.GetContainer(chamber, chamberComp.ContainerId)), Is.True);
            verbs.GetLocalVerbs(chamber, abductor, typeof(Verb)).Single(verb => verb.Text == Loc.GetString("abductor-swap-verb")).Act!.Invoke();

            program = entMan.EnsureComponent<AbductorResearchProgramComponent>(ship);
            for (var i = 0; i < program.FallbackQuota; i++)
            {
                shipSystem.RecordExperiment(ship, entMan.SpawnAtPosition(MobHuman, far), true, 0, new(), null);
            }
        });

        await Pair.RunSeconds((float) program.FirstDelay.TotalSeconds + 2f);

        await server.WaitAssertion(() =>
        {
            Assert.That(program.FirstDelay, Is.GreaterThan(chamberComp.ExperimentDuration));
            Assert.That(entMan.GetComponent<MindComponent>(firstMind).OwnedEntity, Is.EqualTo(first), "Without a hypothesis the chamber leaves the minds alone.");
            Assert.That(entMan.GetComponent<MindComponent>(secondMind).OwnedEntity, Is.EqualTo(second));
            Assert.That(containers.IsEntityInContainer(first), Is.True);
        });

        // Hypotheses come in a random order, so the others are confirmed until one asks for a mind swap.
        for (var round = 0; ; round++)
        {
            var found = false;
            await server.WaitAssertion(() =>
            {
                Assert.That(program.Current, Is.Not.Null);
                var objective = abductorMind.Comp.Objectives.Last();
                found = entMan.HasComponent<AbductorMindSwapConditionComponent>(objective);
                if (!found)
                    Confirm(ship, abductor, objective, far.Offset(new Vector2(0f, 20f * (round + 1))));
            });

            if (found)
                break;

            await Pair.RunSeconds((float) program.NextDelay.TotalSeconds + 2f);
        }

        await server.WaitAssertion(() =>
        {
            Assert.That(hypotheses.IsSwapAuthorised(ship, first, second, out _), Is.True);
            var swap = verbs.GetLocalVerbs(chamber, abductor, typeof(Verb)).Single(verb => verb.Text == Loc.GetString("abductor-swap-verb"));
            swap.Act!.Invoke();
        });

        await Pair.RunSeconds((float) chamberComp.ExperimentDuration.TotalSeconds + 0.5f);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.GetComponent<MindComponent>(firstMind).OwnedEntity, Is.EqualTo(second));
            Assert.That(entMan.GetComponent<MindComponent>(secondMind).OwnedEntity, Is.EqualTo(first));
            Assert.That(entMan.GetComponent<ActorComponent>(second).PlayerSession, Is.EqualTo(ServerSession));
            Assert.That(containers.IsEntityInContainer(first), Is.False);
            Assert.That(program.Current, Is.Null, "The swap confirms the hypothesis.");
            Assert.That(hypotheses.IsSwapAuthorised(ship, first, second, out _), Is.False, "One hypothesis pays for one swap.");
        });
    }

    [Test]
    public async Task CuratorWritesTheVerdictFromWhatHappened()
    {
        var (map, ship, abductor, _) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var shipSystem = entMan.System<AbductorShipSystem>();

        await server.WaitAssertion(() =>
        {
            var rule = entMan.Spawn(LoneRule);
            var loaded = new RuleLoadedGridsEvent(map.MapId, new[] { map.Grid.Owner });
            entMan.EventBus.RaiseLocalEvent(rule, ref loaded);

            var before = new RoundEndTextAppendEvent();
            entMan.EventBus.RaiseEvent(EventSource.Local, ref before);
            Assert.That(before.Text, Does.Not.Contain(Loc.GetString("abductor-verdict-title")), "A ship nobody flew gets no verdict.");

            entMan.System<SharedMindSystem>().ControlMob(ServerSession!.UserId, abductor);
            var selected = new AfterAntagEntitySelectedEvent(
                ServerSession,
                abductor,
                (rule, entMan.GetComponent<AntagSelectionComponent>(rule)),
                server.ResolveDependency<IPrototypeManager>().Index<AntagSpecifierPrototype>(LoneAntag));
            entMan.EventBus.RaiseLocalEvent(rule, ref selected);

            shipSystem.RecordExperiment(ship, entMan.SpawnAtPosition(MobHuman, map.GridCoords), true, 0, new(), null);
            shipSystem.RecordExperiment(ship, entMan.SpawnAtPosition(MobHuman, map.GridCoords), false, 0, new(), null);

            var alive = new RoundEndTextAppendEvent();
            entMan.EventBus.RaiseEvent(EventSource.Local, ref alive);
            Assert.That(alive.Text, Does.Contain(Loc.GetString("abductor-verdict-title")));
            Assert.That(alive.Text, Does.Contain(Loc.GetString("abductor-verdict-register", ("experiments", 2), ("clean", 1))));
            Assert.That(alive.Text, Does.Contain(Loc.GetString("abductor-verdict-undisturbed")));
            Assert.That(alive.Text, Does.Contain(Loc.GetString("abductor-verdict-recommend-continue")));

            entMan.System<MobStateSystem>().ChangeMobState(abductor, MobState.Dead);
            var dead = new RoundEndTextAppendEvent();
            entMan.EventBus.RaiseEvent(EventSource.Local, ref dead);
            Assert.That(dead.Text, Does.Contain(Loc.GetString("abductor-verdict-crew-lost")));
            Assert.That(dead.Text, Does.Contain(Loc.GetString("abductor-verdict-recommend-distance")));
        });
    }

    [Test]
    public async Task ConsolePulseReachesOnlyASpecimenTheCamerasSee()
    {
        var (map, ship, abductor, specimen) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var maps = entMan.System<SharedMapSystem>();
        var transform = entMan.System<SharedTransformSystem>();
        var glands = entMan.System<AbductorGlandSystem>();
        EntityUid console = default;
        EntityUid eye = default;
        EntityCoordinates watched = default;

        await server.WaitAssertion(() =>
        {
            var station = maps.CreateGridEntity(map.MapId);
            transform.SetWorldPosition(station, new Vector2(40f, 40f));
            maps.SetTile(station, Vector2i.Zero, map.Tile.Tile);
            watched = new EntityCoordinates(station, new Vector2(0.5f, 0.5f));
            entMan.System<AbductorShipSystem>().SetStationGrid(ship, station);

            transform.SetCoordinates(specimen, watched);
            SwapHeartFor(specimen, Gland);
            glands.WakeAll(specimen);

            console = entMan.SpawnAtPosition(ObservationConsole, map.GridCoords);
            Assert.That(entMan.System<SharedInteractionSystem>().InteractionActivate(abductor, console), Is.True);
            eye = entMan.GetComponent<AbductorObserverComponent>(abductor).Eye;
            transform.SetCoordinates(eye, watched);

            var blind = new AbductorPulseGlandActionEvent { Performer = abductor };
            entMan.EventBus.RaiseLocalEvent(console, blind);
            Assert.That(blind.Handled, Is.False, "A spot no camera covers is out of reach.");

            entMan.SpawnAtPosition(Camera, watched);
        });

        await Pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            var pulse = new AbductorPulseGlandActionEvent { Performer = abductor };
            entMan.EventBus.RaiseLocalEvent(console, pulse);
            Assert.That(pulse.Handled, Is.True);

            var again = new AbductorPulseGlandActionEvent { Performer = abductor };
            entMan.EventBus.RaiseLocalEvent(console, again);
            Assert.That(again.Handled, Is.False, "The gland has to rest before the next pulse.");
        });
    }

    [Test]
    public async Task SecondAbductorWatchesTheCamerasReadOnly()
    {
        var (map, ship, abductor, _) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var interaction = entMan.System<SharedInteractionSystem>();
        var maps = entMan.System<SharedMapSystem>();
        var transform = entMan.System<SharedTransformSystem>();
        EntityUid reader = default;
        EntityUid console = default;
        EntityUid readerEye = default;
        AbductorObservationConsoleComponent consoleComp = default!;

        await server.WaitAssertion(() =>
        {
            var station = maps.CreateGridEntity(map.MapId);
            transform.SetWorldPosition(station, new Vector2(40f, 40f));
            maps.SetTile(station, Vector2i.Zero, map.Tile.Tile);
            var watched = new EntityCoordinates(station, new Vector2(0.5f, 0.5f));
            entMan.SpawnAtPosition(Camera, watched);
            entMan.System<AbductorShipSystem>().SetStationGrid(ship, station);

            reader = entMan.SpawnAtPosition(MobAbductor, map.GridCoords);
            entMan.System<AbductorShipSystem>().AddCrew(ship, (reader, entMan.EnsureComponent<AbductorComponent>(reader)));

            console = entMan.SpawnAtPosition(ObservationConsole, map.GridCoords);
            consoleComp = entMan.GetComponent<AbductorObservationConsoleComponent>(console);
            Assert.That(interaction.InteractionActivate(abductor, console), Is.True);
            Assert.That(interaction.InteractionActivate(reader, console), Is.True);
            Assert.That(consoleComp.User, Is.EqualTo(abductor));

            var operatorEye = entMan.GetComponent<AbductorObserverComponent>(abductor).Eye;
            readerEye = entMan.GetComponent<AbductorObserverComponent>(reader).Eye;
            Assert.That(readerEye, Is.Not.EqualTo(operatorEye));
            Assert.That(entMan.GetComponent<EyeComponent>(reader).Target, Is.EqualTo(readerEye));
            Assert.That(entMan.GetComponent<MetaDataComponent>(operatorEye).EntityPrototype?.ID, Is.EqualTo(consoleComp.EyePrototype.Id));
            Assert.That(entMan.GetComponent<MetaDataComponent>(readerEye).EntityPrototype?.ID, Is.EqualTo(consoleComp.ReaderEyePrototype.Id));
            Assert.That(entMan.GetComponent<TransformComponent>(readerEye).Coordinates, Is.EqualTo(entMan.GetComponent<TransformComponent>(operatorEye).Coordinates), "A reader starts where the operator is looking.");
            Assert.That(consoleComp.ReaderActionEntities[reader], Has.Count.EqualTo(consoleComp.ReaderActions.Count));

            transform.SetCoordinates(operatorEye, watched);
            transform.SetCoordinates(readerEye, watched);
        });

        await Pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            var release = new AbductorSetReleaseActionEvent { Performer = reader };
            entMan.EventBus.RaiseLocalEvent(console, release);
            Assert.That(release.Handled, Is.False, "A reader cannot act.");

            release = new AbductorSetReleaseActionEvent { Performer = abductor };
            entMan.EventBus.RaiseLocalEvent(console, release);
            Assert.That(release.Handled, Is.True);
            Assert.That(entMan.GetComponent<AbductorObserverComponent>(reader).ReleasePoint, Is.EqualTo(entMan.GetComponent<AbductorObserverComponent>(abductor).ReleasePoint), "The reader sees the release point the operator sets.");

            entMan.RemoveComponent<AbductorObserverComponent>(abductor);
            Assert.That(consoleComp.User, Is.Null);
            Assert.That(entMan.HasComponent<AbductorObserverComponent>(reader), Is.True, "The reader keeps watching and stays a reader.");
            Assert.That(consoleComp.ReaderActionEntities, Has.Count.EqualTo(1));

            entMan.RemoveComponent<AbductorObserverComponent>(reader);
            Assert.That(consoleComp.ReaderActionEntities, Is.Empty);
        });

        await Pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.Deleted(readerEye), Is.True);
            Assert.That(entMan.GetComponent<EyeComponent>(reader).Target, Is.Null);

            Assert.That(interaction.InteractionActivate(reader, console), Is.True);
            Assert.That(consoleComp.User, Is.EqualTo(reader), "Whoever sits down at a free console operates it.");
        });
    }

    [Test]
    public async Task GhostsFollowTheObservationEye()
    {
        var (map, ship, abductor, _) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var followers = entMan.System<FollowerSystem>();
        EntityUid early = default;
        EntityUid late = default;
        EntityUid eye = default;

        await server.WaitAssertion(() =>
        {
            entMan.System<AbductorShipSystem>().SetStationGrid(ship, map.Grid);
            var console = entMan.SpawnAtPosition(ObservationConsole, map.GridCoords);
            early = entMan.SpawnAtPosition(Observer, map.GridCoords);
            late = entMan.SpawnAtPosition(Observer, map.GridCoords);
            followers.StartFollowingEntity(early, abductor);

            Assert.That(entMan.System<SharedInteractionSystem>().InteractionActivate(abductor, console), Is.True);
            eye = entMan.GetComponent<AbductorObserverComponent>(abductor).Eye;
            Assert.That(entMan.GetComponent<FollowerComponent>(early).Following, Is.EqualTo(eye));
            Assert.That(entMan.GetComponent<MetaDataComponent>(eye).EntityName, Is.EqualTo(entMan.GetComponent<MetaDataComponent>(abductor).EntityName));

            followers.StartFollowingEntity(late, abductor);
        });

        await Pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.GetComponent<FollowerComponent>(late).Following, Is.EqualTo(eye), "A ghost that comes later is sent on to the eye as well.");
            entMan.RemoveComponent<AbductorObserverComponent>(abductor);
        });

        await Pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.GetComponent<FollowerComponent>(early).Following, Is.EqualTo(abductor));
            Assert.That(entMan.GetComponent<FollowerComponent>(late).Following, Is.EqualTo(abductor));
        });
    }

    [Test]
    public async Task EveryHypothesisCanBeConfirmedOnceTheRegisterIsFull()
    {
        var (map, ship, abductor, _) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var minds = entMan.System<SharedMindSystem>();
        var objectives = entMan.System<SharedObjectivesSystem>();
        var prototypes = server.ResolveDependency<IPrototypeManager>();
        var shipSystem = entMan.System<AbductorShipSystem>();
        var far = map.GridCoords.Offset(new Vector2(60f, 0f));
        var players = await server.AddDummySessions(4);
        await Pair.RunTicksSync(5);
        var total = prototypes.EnumeratePrototypes<EntityPrototype>()
            .Count(proto => !proto.Abstract && proto.TryComp<AbductorHypothesisComponent>(out _, entMan.ComponentFactory));
        var seen = new HashSet<string>();
        AbductorResearchProgramComponent program = default!;
        Entity<MindComponent> mind = default;

        Assert.That(total, Is.GreaterThan(1));

        await server.WaitAssertion(() =>
        {
            Assert.That(minds.TryGetMind(abductor, out var mindId, out var mindComp), Is.True);
            mind = (mindId, mindComp!);
            Assert.That(entMan.System<AbductorHypothesisSystem>().GetStatus(ship), Is.Null);

            Populate(map.GridCoords.Offset(new Vector2(-60f, 0f)), players);
            program = entMan.EnsureComponent<AbductorResearchProgramComponent>(ship);
            for (var i = 0; i < program.FallbackQuota; i++)
            {
                Assert.That(program.Started, Is.False);
                shipSystem.RecordExperiment(ship, entMan.SpawnAtPosition(MobHuman, far), true, 0, new(), null);
            }

            Assert.That(program.Started, Is.True);
            Assert.That(program.Current, Is.Null);
        });

        await Pair.RunSeconds((float) program.FirstDelay.TotalSeconds + 2f);

        for (var round = 0; round < total; round++)
        {
            var balance = 0;
            EntityUid objective = default;
            AbductorHypothesisComponent hypothesis = default!;

            await server.WaitAssertion(() =>
            {
                Assert.That(program.Current, Is.Not.Null);
                Assert.That(seen.Add(program.Current!.Value), Is.True, "A hypothesis comes back only after all the others have had their turn.");
                Assert.That(entMan.System<AbductorHypothesisSystem>().GetStatus(ship), Is.Not.Null);

                objective = mind.Comp.Objectives.Last();
                hypothesis = entMan.GetComponent<AbductorHypothesisComponent>(objective);
                Assert.That(program.Objectives, Does.Contain(objective));
                Assert.That(objectives.GetProgress(objective, mind), Is.Zero);

                balance = Balance();
                Confirm(ship, abductor, objective, far.Offset(new Vector2(0f, 20f * (round + 1))));

                Assert.That(objectives.GetProgress(objective, mind), Is.EqualTo(1f));
                Assert.That(program.Current, Is.Null);
                Assert.That(program.Confirmed, Is.EqualTo(round + 1));
                Assert.That(Balance(), Is.EqualTo(balance + hypothesis.Credits));
            });

            await Pair.RunSeconds((float) program.NextDelay.TotalSeconds + 2f);
        }

        await server.WaitAssertion(() =>
        {
            Assert.That(seen, Has.Count.EqualTo(total));
            Assert.That(program.Current, Is.Not.Null, "The hypotheses never run out.");
            Assert.That(mind.Comp.Objectives.Count(entMan.HasComponent<AbductorHypothesisComponent>), Is.EqualTo(total + 1));
        });
    }

    [Test]
    public async Task DriveLivesOnGlandCarriersAndResults()
    {
        var (map, ship, abductor, specimen) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var drives = entMan.System<AbductorDriveSystem>();
        var shipSystem = entMan.System<AbductorShipSystem>();
        Entity<AbductorDriveComponent> drive = default;
        var charge = 0f;
        const float half = 0.5f;
        const double tolerance = 0.15;

        await server.WaitAssertion(() =>
        {
            var console = entMan.SpawnAtPosition(DriveConsole, map.GridCoords);
            entMan.System<SharedPhysicsSystem>().SetCanCollide(console, false);
            drive = (console, entMan.GetComponent<AbductorDriveComponent>(console));

            var denied = new ActivatableUIOpenAttemptEvent(specimen, true);
            entMan.EventBus.RaiseLocalEvent(console, denied);
            Assert.That(denied.Cancelled, Is.True);

            Assert.That(drive.Comp.Cloaked, Is.True);
            Assert.That((entMan.GetComponent<IFFComponent>(ship).Flags & IFFFlags.Hide) != 0, Is.True);
            entMan.System<SharedGodmodeSystem>().EnableGodmode(specimen);
            charge = drive.Comp.Charge;
        });

        await Pair.RunSeconds(60f * half);

        await server.WaitAssertion(() =>
        {
            Assert.That(drive.Comp.Charge, Is.EqualTo(charge - drives.GetCloakDrain(drive) * half).Within(tolerance), "With no gland carriers the cloak only spends.");
            charge = drive.Comp.Charge;

            SwapHeartFor(specimen, PassiveGland);
            entMan.System<AbductorGlandSystem>().WakeAll(specimen);
        });

        await Pair.RunSeconds(60f * half);

        await server.WaitAssertion(() =>
        {
            Assert.That(drive.Comp.Charge, Is.EqualTo(charge + (drive.Comp.CarrierIncome - drives.GetCloakDrain(drive)) * half).Within(tolerance));
            charge = drive.Comp.Charge;

            shipSystem.RecordExperiment(ship, specimen, true, 1, new(), null);
            Assert.That(drive.Comp.Charge, Is.EqualTo(charge + drive.Comp.ExperimentCharge));
            charge = drive.Comp.Charge;

            var confirmed = new AbductorHypothesisConfirmedEvent(ship);
            entMan.EventBus.RaiseLocalEvent(ship, ref confirmed, true);
            Assert.That(drive.Comp.Charge, Is.EqualTo(charge + drive.Comp.HypothesisCharge));
            charge = drive.Comp.Charge;

            var balance = Balance();
            Assert.That(balance, Is.GreaterThan(0));
            Assert.That(drives.TryBurnCredit(drive, abductor), Is.True);
            Assert.That(Balance(), Is.EqualTo(balance - 1));
            Assert.That(drive.Comp.Charge, Is.EqualTo(charge + drive.Comp.ChargePerCredit));

            Assert.That(drives.TrySetCloak(drive, false, abductor), Is.True);
            Assert.That((entMan.GetComponent<IFFComponent>(ship).Flags & IFFFlags.Hide) != 0, Is.False);
            charge = drive.Comp.Charge;
        });

        await Pair.RunSeconds(60f * half);

        await server.WaitAssertion(() =>
        {
            Assert.That(drive.Comp.Charge, Is.EqualTo(charge + drive.Comp.CarrierIncome * half).Within(tolerance), "A cloak that is off costs nothing.");
        });
    }

    [Test]
    public async Task CloakFailsWithoutChargeAndTheStationHearsAboutItLater()
    {
        var (map, ship, abductor, specimen) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var drives = entMan.System<AbductorDriveSystem>();
        Entity<AbductorDriveComponent> drive = default;

        await server.WaitAssertion(() =>
        {
            var mapSystem = entMan.System<SharedMapSystem>();
            var station = mapSystem.CreateGridEntity(map.MapId);
            mapSystem.SetTile(station, Vector2i.Zero, map.Tile.Tile);
            entMan.System<SharedTransformSystem>().SetWorldPosition(station, new Vector2(0f, 300f));
            entMan.System<AbductorShipSystem>().SetStationGrid(ship, station);

            var console = entMan.SpawnAtPosition(StarvingDriveConsole, map.GridCoords);
            entMan.System<SharedPhysicsSystem>().SetCanCollide(console, false);
            drive = (console, entMan.GetComponent<AbductorDriveComponent>(console));
            Assert.That(drive.Comp.AnnounceAt, Is.Null);
        });

        await Pair.RunSeconds(drive.Comp.Charge / drive.Comp.MinCloakDrain * 60f + 2f);

        await server.WaitAssertion(() =>
        {
            Assert.That(drive.Comp.Charge, Is.Zero);
            Assert.That(drive.Comp.Cloaked, Is.False);
            Assert.That((entMan.GetComponent<IFFComponent>(ship).Flags & IFFFlags.Hide) != 0, Is.False);
            Assert.That(drive.Comp.AnnounceAt, Is.Not.Null, "The station hears about the ship only after a delay.");
            Assert.That(drives.TrySetCloak(drive, true, abductor), Is.False);
            Assert.That(drives.TryJump(drive, abductor), Is.False, "Without charge the drive does not jump.");
        });

        await Pair.RunSeconds((float) drive.Comp.AnnounceDelay.TotalSeconds + 2f);

        await server.WaitAssertion(() =>
        {
            Assert.That(drive.Comp.AnnounceAt, Is.Null, "The announcement has gone out.");

            var shipSystem = entMan.System<AbductorShipSystem>();
            shipSystem.RecordExperiment(ship, specimen, true, 0, new(), null);
            Assert.That(drives.TrySetCloak(drive, true, abductor), Is.True);
            Assert.That((entMan.GetComponent<IFFComponent>(ship).Flags & IFFFlags.Hide) != 0, Is.True);

            shipSystem.Pay(ship, (int) MathF.Ceiling((drive.Comp.JumpCost - drive.Comp.Charge) / drive.Comp.ChargePerCredit));
            while (drive.Comp.Charge < drive.Comp.JumpCost)
            {
                Assert.That(drives.TryBurnCredit(drive, abductor), Is.True);
            }

            Assert.That(drives.TryJump(drive, abductor), Is.True, "With charge the same drive jumps.");
        });
    }

    [Test]
    public async Task DriveJumpsTheShipToAFreeSpotAroundTheStation()
    {
        var (map, ship, abductor, _) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var drives = entMan.System<AbductorDriveSystem>();
        var shipSystem = entMan.System<AbductorShipSystem>();
        var transform = entMan.System<SharedTransformSystem>();
        var mapSystem = entMan.System<SharedMapSystem>();
        var stationCentre = new Vector2(0.5f, 300.5f);
        Entity<AbductorDriveComponent> drive = default;
        EntityUid station = default;
        var charge = 0f;

        await server.WaitAssertion(() =>
        {
            var grid = mapSystem.CreateGridEntity(map.MapId);
            station = grid;
            mapSystem.SetTile(grid, Vector2i.Zero, new Tile(server.ResolveDependency<ITileDefinitionManager>()[StationTile].TileId));
            transform.SetWorldPosition(station, stationCentre - new Vector2(0.5f, 0.5f));
            shipSystem.SetStationGrid(ship, station);
            entMan.System<SharedGodmodeSystem>().EnableGodmode(abductor);

            var console = entMan.SpawnAtPosition(QuickDriveConsole, map.GridCoords);
            entMan.System<SharedPhysicsSystem>().SetCanCollide(console, false);
            drive = (console, entMan.GetComponent<AbductorDriveComponent>(console));
            charge = drive.Comp.Charge;
            Assert.That(drives.GetCloakDrain(drive), Is.EqualTo(drive.Comp.MaxCloakDrain), "Far from the station the cloak costs the most.");

            Assert.That(drives.TryJump(drive, abductor), Is.True);
            Assert.That(shipSystem.IsInFlight(ship), Is.True);
            Assert.That(drive.Comp.Charge, Is.EqualTo(charge - drive.Comp.JumpCost));
            Assert.That(drives.TryJump(drive, abductor), Is.False, "A ship in flight does not jump again.");
        });

        await Pair.RunSeconds(drive.Comp.JumpStartupTime + drive.Comp.JumpTravelTime + 3f);

        await server.WaitAssertion(() =>
        {
            Assert.That(shipSystem.IsInFlight(ship), Is.False);
            Assert.That(entMan.GetComponent<TransformComponent>(ship).MapID, Is.EqualTo(map.MapId));
            Assert.That(entMan.GetComponent<TransformComponent>(abductor).GridUid, Is.EqualTo(ship.Owner), "The crew travels with the ship.");

            var distance = (transform.GetWorldPosition(ship) - stationCentre).Length();
            Assert.That(distance, Is.GreaterThanOrEqualTo(drive.Comp.MinJumpDistance));
            Assert.That(distance, Is.LessThanOrEqualTo(drive.Comp.MaxJumpDistance + 4f));
            Assert.That(drives.GetCloakDrain(drive), Is.InRange(drive.Comp.MinCloakDrain, drive.Comp.MaxCloakDrain));
        });

        var timing = server.ResolveDependency<IGameTiming>();
        await Pair.RunSeconds(server.ResolveDependency<IConfigurationManager>().GetCVar(CCVars.FTLCooldown) + 2f);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.HasComponent<FTLComponent>(ship), Is.False, "The shuttle's own FTL cooldown is over.");
            Assert.That(timing.CurTime, Is.LessThan(drive.Comp.NextJump));
            Assert.That(drive.Comp.Charge, Is.GreaterThanOrEqualTo(drive.Comp.JumpCost));
            Assert.That(drives.TryJump(drive, abductor), Is.False, "The drive cools down between jumps.");
        });

        await Pair.RunSeconds((float) (drive.Comp.NextJump - timing.CurTime).TotalSeconds + 1f);

        await server.WaitAssertion(() =>
        {
            Assert.That(drive.Comp.Charge, Is.GreaterThanOrEqualTo(drive.Comp.JumpCost));
            Assert.That(drives.TryJump(drive, abductor), Is.True, "A cooled drive jumps again.");

            transform.SetWorldPosition(ship, stationCentre + new Vector2(drive.Comp.MinJumpDistance / 2f, 0f));
            Assert.That(drives.GetCloakDrain(drive), Is.EqualTo(drive.Comp.MinCloakDrain), "Close to the station the cloak costs the least.");
        });
    }

    [TestCase("WallShuttle", "WallAbductor")]
    [TestCase("WallShuttleDiagonal", "WallAbductorDiagonal")]
    public async Task ShipHullTakesTwoThirdsOfAShuttleWallsDamage(string shuttleWall, string hullWall)
    {
        var (map, _, _, _) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var damageable = entMan.System<DamageableSystem>();

        await server.WaitAssertion(() =>
        {
            var hit = new DamageSpecifier();
            hit.DamageDict.Add("Blunt", 45);
            hit.DamageDict.Add("Piercing", 45);

            var shuttle = entMan.SpawnAtPosition(shuttleWall, map.GridCoords.Offset(new Vector2(3f, 0f)));
            var hull = entMan.SpawnAtPosition(hullWall, map.GridCoords.Offset(new Vector2(5f, 0f)));
            var shuttleDamage = damageable.ChangeDamage(shuttle, hit).DamageDict;
            var hullDamage = damageable.ChangeDamage(hull, hit).DamageDict;
            foreach (var type in hit.DamageDict.Keys)
            {
                Assert.That(shuttleDamage[type].Float(), Is.GreaterThan(0f));
                Assert.That(hullDamage[type].Float(), Is.EqualTo(shuttleDamage[type].Float() * 2f / 3f).Within(0.05f), $"{type} damage");
            }
        });
    }

    [Test]
    public async Task CuratorSendsOnlyHypothesesTheStationCanServe()
    {
        var (_, ship, abductor, specimen) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var program = await FillRegister(ship, abductor, specimen);
        Entity<MindComponent> mind = default;
        string first = default;

        await Pair.RunSeconds((float) program.FirstDelay.TotalSeconds + 2f);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.System<SharedMindSystem>().TryGetMind(abductor, out var mindId, out var mindComp), Is.True);
            mind = (mindId, mindComp!);
            Assert.That(program.Current, Is.Null, "Without a single gland carrier or crew member there is nothing to check.");

            SwapHeartFor(specimen, PassiveGland);
            entMan.System<AbductorGlandSystem>().WakeAll(specimen);
        });

        await Pair.RunSeconds((float) program.NextDelay.TotalSeconds + 2f);

        await server.WaitAssertion(() =>
        {
            Assert.That(program.Current, Is.Not.Null);
            first = program.Current!.Value;

            var objective = mind.Comp.Objectives.Last();
            var pulse = entMan.GetComponent<AbductorPulseConditionComponent>(objective);
            Assert.That(pulse.MinWitnesses, Is.Zero, "A lone carrier can only serve a hypothesis that needs no witnesses.");
            Assert.That(pulse.Specimens, Is.LessThanOrEqualTo(1));

            var pulsed = new AbductorGlandPulsedEvent(ship, specimen, abductor, entMan.GetComponent<TransformComponent>(specimen).Coordinates);
            entMan.EventBus.RaiseLocalEvent(ship, ref pulsed, true);
            Assert.That(program.Current, Is.Null);
        });

        await Pair.RunSeconds((float) program.NextDelay.TotalSeconds + 2f);

        await server.WaitAssertion(() =>
        {
            Assert.That(program.Current?.Id, Is.EqualTo(first), "The only hypothesis that can be checked comes back rather than nothing.");
        });
    }

    [Test]
    public async Task RoundEndTakesTheOpenHypothesisOffTheList()
    {
        var (_, ship, abductor, specimen) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var program = await FillRegister(ship, abductor, specimen);
        Entity<MindComponent> mind = default;

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.System<SharedMindSystem>().TryGetMind(abductor, out var mindId, out var mindComp), Is.True);
            mind = (mindId, mindComp!);
            SwapHeartFor(specimen, PassiveGland);
            entMan.System<AbductorGlandSystem>().WakeAll(specimen);
        });

        await Pair.RunSeconds((float) program.FirstDelay.TotalSeconds + 2f);

        await server.WaitAssertion(() =>
        {
            var pulsed = new AbductorGlandPulsedEvent(ship, specimen, abductor, entMan.GetComponent<TransformComponent>(specimen).Coordinates);
            entMan.EventBus.RaiseLocalEvent(ship, ref pulsed, true);
            Assert.That(program.Confirmed, Is.EqualTo(1));
        });

        await Pair.RunSeconds((float) program.NextDelay.TotalSeconds + 2f);

        await server.WaitAssertion(() =>
        {
            Assert.That(program.Current, Is.Not.Null);
            Assert.That(mind.Comp.Objectives.Count(entMan.HasComponent<AbductorHypothesisComponent>), Is.EqualTo(2));

            entMan.EventBus.RaiseEvent(EventSource.Local, new GameRunLevelChangedEvent(GameRunLevel.InRound, GameRunLevel.PostRound));

            Assert.That(program.Current, Is.Null);
            var left = mind.Comp.Objectives.Where(entMan.HasComponent<AbductorHypothesisComponent>).ToList();
            Assert.That(left, Has.Count.EqualTo(1), "The confirmed hypothesis stays, the open one does not hang as a failure.");
            Assert.That(entMan.GetComponent<AbductorHypothesisComponent>(left[0]).Progress, Is.EqualTo(1f));
        });

        await Pair.RunSeconds((float) program.NextDelay.TotalSeconds + 2f);

        await server.WaitAssertion(() =>
        {
            Assert.That(program.Current, Is.Null, "No hypotheses come after the round has ended.");
        });
    }

    [Test]
    public async Task ResonanceFiresEveryGlandInWavesUntilItEnds()
    {
        var (map, ship, abductor, specimen) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var drives = entMan.System<AbductorDriveSystem>();
        var hypotheses = entMan.System<AbductorHypothesisSystem>();
        Entity<AbductorDriveComponent> drive = default;
        EntityUid objective = default;
        var eggs = 0;

        var gland = await OpenResonance(ship, abductor, specimen, FastGland, () =>
        {
            var carriers = new HashSet<EntityUid>();
            entMan.System<AbductorGlandSystem>().GetCarriers(carriers);
            Assert.That(carriers, Does.Contain(specimen));

            var early = SpawnDrive(map, ResonantDriveConsole);
            Assert.That(early.Comp.Charge, Is.GreaterThanOrEqualTo(early.Comp.ResonanceCost));
            Assert.That(drives.TryStartResonance(early, abductor), Is.False, "The Curator has not asked for the resonance yet.");
            entMan.DeleteEntity(early);
        });

        await server.WaitAssertion(() =>
        {
            Assert.That(hypotheses.IsResonanceOpen(ship), Is.True);
            Assert.That(entMan.System<SharedMindSystem>().TryGetMind(abductor, out _, out var mind), Is.True);
            objective = mind!.Objectives.Single(entMan.HasComponent<AbductorResonanceConditionComponent>);
            Assert.That(entMan.GetComponent<AbductorResonanceConditionComponent>(objective).Done, Is.False);
            Assert.That(entMan.GetComponent<AbductorGlandComponent>(gland).Uses, Is.EqualTo(0), "The gland has spent its own uses.");
            eggs = CountEggs();

            drive = SpawnDrive(map, ResonantDriveConsole);
            Assert.That(drive.Comp.Charge, Is.GreaterThan(drive.Comp.ResonanceCost));
            Assert.That(drives.TryStartResonance(drive, abductor), Is.True);
            Assert.That(drive.Comp.Charge, Is.Zero, "The resonance burns all of the charge.");
            Assert.That(drive.Comp.Cloaked, Is.False);
            Assert.That((entMan.GetComponent<IFFComponent>(ship).Flags & IFFFlags.Hide) != 0, Is.False);
            Assert.That(drives.TrySetCloak(drive, true, abductor), Is.False, "The cloak stays down while the resonance runs.");
            Assert.That(drives.TryStartResonance(drive, abductor), Is.False);
            Assert.That(CountEggs(), Is.EqualTo(eggs), "The first wave comes after a pause.");
        });

        await Pair.RunSeconds((float) drive.Comp.ResonanceInterval.TotalSeconds + 1.5f);

        await server.WaitAssertion(() =>
        {
            Assert.That(CountEggs(), Is.EqualTo(eggs + 1), "A gland that has run dry answers the wave all the same.");
            Assert.That(drive.Comp.ResonanceEnd, Is.Not.Null);
        });

        await Pair.RunSeconds((float) (drive.Comp.ResonanceDuration - drive.Comp.ResonanceInterval).TotalSeconds + 1f);

        await server.WaitAssertion(() =>
        {
            var waves = (int) (drive.Comp.ResonanceDuration / drive.Comp.ResonanceInterval);
            Assert.That(CountEggs(), Is.EqualTo(eggs + waves));
            Assert.That(entMan.GetComponent<AbductorGlandComponent>(gland).Uses, Is.EqualTo(0));
            Assert.That(drive.Comp.ResonanceEnd, Is.Null);
            Assert.That(entMan.GetComponent<AbductorResonanceConditionComponent>(objective).Done, Is.True);
            Assert.That(hypotheses.IsResonanceOpen(ship), Is.False);
            Assert.That(drives.TryStartResonance(drive, abductor), Is.False, "The resonance counts once.");
        });
    }

    [Test]
    public async Task ResonanceBreaksWithTheConsoleAndFadesWithoutGlands()
    {
        var (map, ship, abductor, specimen) = await SetUpCrew();
        var server = Pair.Server;
        var entMan = server.EntMan;
        var drives = entMan.System<AbductorDriveSystem>();
        var hypotheses = entMan.System<AbductorHypothesisSystem>();
        Entity<AbductorDriveComponent> drive = default;

        var gland = await OpenResonance(ship, abductor, specimen, PassiveGland);

        await server.WaitAssertion(() =>
        {
            var broken = SpawnDrive(map, ResonantDriveConsole);
            Assert.That(drives.TryStartResonance(broken, abductor), Is.True);
            entMan.DeleteEntity(broken);
            Assert.That(hypotheses.IsResonanceOpen(ship), Is.True, "A resonance cut short does not count.");

            drive = SpawnDrive(map, ResonantDriveConsole);
            Assert.That(drives.TryStartResonance(drive, abductor), Is.True, "It can be tried again on a full charge.");

            var organs = entMan.GetComponent<BodyComponent>(specimen).Organs!;
            Assert.That(entMan.System<SharedContainerSystem>().Remove(gland, organs), Is.True);
        });

        await Pair.RunSeconds((float) drive.Comp.ResonanceInterval.TotalSeconds + 1.5f);

        await server.WaitAssertion(() =>
        {
            Assert.That(drive.Comp.ResonanceEnd, Is.Null, "With no gland carrier left the resonance dies out.");
            Assert.That(hypotheses.IsResonanceOpen(ship), Is.True);
            Assert.That(drives.TryStartResonance(drive, abductor), Is.False);
        });
    }

    private Entity<AbductorDriveComponent> SpawnDrive(TestMapData map, string prototype)
    {
        var entMan = Pair.Server.EntMan;
        var console = entMan.SpawnAtPosition(prototype, map.GridCoords);
        entMan.System<SharedPhysicsSystem>().SetCanCollide(console, false);
        return (console, entMan.GetComponent<AbductorDriveComponent>(console));
    }

    private int CountEggs()
    {
        var eggs = 0;
        var query = Pair.Server.EntMan.EntityQueryEnumerator<MetaDataComponent>();
        while (query.MoveNext(out var meta))
        {
            if (meta.EntityPrototype?.ID == "FoodEgg")
                eggs++;
        }

        return eggs;
    }

    /// <summary>
    /// Gives the specimen a woken gland and confirms hypotheses with it until the Curator asks for the resonance.
    /// Returns the gland.
    /// </summary>
    private async Task<EntityUid> OpenResonance(Entity<AbductorShipComponent> ship, EntityUid abductor, EntityUid specimen, string gland, Action beforeFinal = null)
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var program = await FillRegister(ship, abductor, specimen);
        EntityUid organ = default;

        await server.WaitAssertion(() =>
        {
            organ = SwapHeartFor(specimen, gland);
            entMan.System<AbductorGlandSystem>().WakeAll(specimen);
        });

        await Pair.RunSeconds((float) program.FirstDelay.TotalSeconds + 2f);

        for (var i = 1; i <= program.FinalAfter; i++)
        {
            var confirmed = i;
            await server.WaitAssertion(() =>
            {
                Assert.That(program.Current, Is.Not.Null);
                Assert.That(program.FinalIssued, Is.False);
                if (confirmed == program.FinalAfter)
                    beforeFinal?.Invoke();

                var pulsed = new AbductorGlandPulsedEvent(ship, specimen, abductor, entMan.GetComponent<TransformComponent>(specimen).Coordinates);
                entMan.EventBus.RaiseLocalEvent(ship, ref pulsed, true);
                Assert.That(program.Confirmed, Is.EqualTo(confirmed));
            });

            await Pair.RunSeconds((float) program.NextDelay.TotalSeconds + 2f);
        }

        return organ;
    }

    /// <summary>
    /// Fills the register with nameless specimens, which opens the hypotheses, and keeps the crew alive on the airless map.
    /// </summary>
    private async Task<AbductorResearchProgramComponent> FillRegister(Entity<AbductorShipComponent> ship, EntityUid abductor, EntityUid specimen)
    {
        var entMan = Pair.Server.EntMan;
        AbductorResearchProgramComponent program = default!;
        await Pair.Server.WaitAssertion(() =>
        {
            var godmode = entMan.System<SharedGodmodeSystem>();
            godmode.EnableGodmode(abductor);
            godmode.EnableGodmode(specimen);

            var far = entMan.GetComponent<TransformComponent>(specimen).Coordinates.Offset(new Vector2(60f, 0f));
            program = entMan.EnsureComponent<AbductorResearchProgramComponent>(ship);
            for (var i = 0; i < program.FallbackQuota; i++)
            {
                entMan.System<AbductorShipSystem>().RecordExperiment(ship, entMan.SpawnAtPosition(MobHuman, far), true, 0, new(), null);
            }

            Assert.That(program.Started, Is.True);
        });

        return program;
    }

    /// <summary>
    /// Puts a crew on the map that every hypothesis can be checked on: three gland carriers, two of them played and
    /// from different departments, two more players nobody has examined, and a member of each department a hypothesis asks for.
    /// </summary>
    private void Populate(EntityCoordinates spot, ICommonSession[] players)
    {
        var entMan = Pair.Server.EntMan;
        var prototypes = Pair.Server.ResolveDependency<IPrototypeManager>();
        var minds = entMan.System<SharedMindSystem>();
        var roles = entMan.System<SharedRoleSystem>();
        var jobs = entMan.System<SharedJobSystem>();
        var glands = entMan.System<AbductorGlandSystem>();
        var godmode = entMan.System<SharedGodmodeSystem>();

        EntityUid Spawn()
        {
            var mob = entMan.SpawnAtPosition(MobHuman, spot);
            godmode.EnableGodmode(mob);
            return mob;
        }

        var carrierJobs = new List<ProtoId<JobPrototype>>();
        var seen = new HashSet<string>();
        foreach (var department in prototypes.EnumeratePrototypes<DepartmentPrototype>())
        {
            foreach (var job in department.Roles)
            {
                if (jobs.TryGetPrimaryDepartment(job, out var primary) && seen.Add(primary.ID))
                    carrierJobs.Add(job);
            }
        }

        Assert.That(carrierJobs, Has.Count.GreaterThanOrEqualTo(2));

        for (var i = 0; i < 3; i++)
        {
            var carrier = Spawn();
            SwapHeartFor(carrier, PassiveGland);
            glands.WakeAll(carrier);
            if (i >= 2)
                continue;

            minds.ControlMob(players[i].UserId, carrier);
            Assert.That(minds.TryGetMind(carrier, out var mindId, out _), Is.True);
            roles.MindAddJobRole(mindId, jobPrototype: carrierJobs[i]);
        }

        for (var i = 2; i < 4; i++)
        {
            minds.ControlMob(players[i].UserId, Spawn());
        }

        foreach (var proto in prototypes.EnumeratePrototypes<EntityPrototype>())
        {
            if (proto.Abstract
                || !proto.TryComp<AbductorPulseConditionComponent>(out var pulse, entMan.ComponentFactory)
                || pulse.WitnessDepartment is not { } department)
            {
                continue;
            }

            var mindId = minds.CreateMind(null, "witness");
            minds.TransferTo(mindId, Spawn());
            roles.MindAddJobRole(mindId, jobPrototype: prototypes.Index(department).Roles[0]);
        }
    }

    /// <summary>
    /// Stages whatever the hypothesis asks for and reports it to the ship the way the consoles would.
    /// </summary>
    private void Confirm(Entity<AbductorShipComponent> ship, EntityUid abductor, EntityUid objective, EntityCoordinates spot)
    {
        var entMan = Pair.Server.EntMan;
        var minds = entMan.System<SharedMindSystem>();

        if (entMan.TryGetComponent<AbductorCatalogueConditionComponent>(objective, out var catalogue))
        {
            for (var i = 0; i < catalogue.Specimens; i++)
            {
                entMan.System<AbductorShipSystem>().RecordExperiment(ship, entMan.SpawnAtPosition(MobHuman, spot), true, 0, new(), null);
            }

            return;
        }

        if (entMan.HasComponent<AbductorMindSwapConditionComponent>(objective))
        {
            var swapped = new AbductorMindsSwappedEvent(ship, entMan.SpawnAtPosition(MobHuman, spot), entMan.SpawnAtPosition(MobHuman, spot));
            entMan.EventBus.RaiseLocalEvent(ship, ref swapped, true);
            return;
        }

        var pulse = entMan.GetComponent<AbductorPulseConditionComponent>(objective);
        for (var i = 0; i < pulse.Specimens; i++)
        {
            var specimen = entMan.SpawnAtPosition(MobHuman, spot);
            if (pulse.MinWitnesses > 0)
            {
                var lonely = new AbductorGlandPulsedEvent(ship, specimen, abductor, entMan.GetComponent<TransformComponent>(specimen).Coordinates);
                entMan.EventBus.RaiseLocalEvent(ship, ref lonely, true);
                Assert.That(entMan.GetComponent<AbductorHypothesisComponent>(objective).Progress, Is.Zero, "A pulse without the witnesses the hypothesis asks for does not count.");
            }

            for (var witness = 0; witness < pulse.MinWitnesses; witness++)
            {
                var mob = entMan.SpawnAtPosition(MobHuman, spot);
                var mindId = minds.CreateMind(null, "witness");
                minds.TransferTo(mindId, mob);
                if (pulse.WitnessDepartment is { } department)
                {
                    var job = Pair.Server.ResolveDependency<IPrototypeManager>().Index(department).Roles[0];
                    entMan.System<SharedRoleSystem>().MindAddJobRole(mindId, jobPrototype: job);
                }
            }

            var pulsed = new AbductorGlandPulsedEvent(ship, specimen, abductor, entMan.GetComponent<TransformComponent>(specimen).Coordinates);
            entMan.EventBus.RaiseLocalEvent(ship, ref pulsed, true);
        }
    }

    private EntityUid SwapHeartlessFor(EntityUid specimen, string gland)
    {
        var entMan = Pair.Server.EntMan;
        var organs = entMan.GetComponent<BodyComponent>(specimen).Organs!;
        var replacement = entMan.SpawnAtPosition(gland, entMan.GetComponent<TransformComponent>(specimen).Coordinates);
        Assert.That(entMan.System<SharedContainerSystem>().Insert(replacement, organs), Is.True);
        return replacement;
    }

    private EntityUid SwapHeartFor(EntityUid specimen, string gland)
    {
        var entMan = Pair.Server.EntMan;
        var containers = entMan.System<SharedContainerSystem>();
        var organs = entMan.GetComponent<BodyComponent>(specimen).Organs!;
        var heart = organs.ContainedEntities.First(organ => entMan.GetComponent<OrganComponent>(organ).Category == HeartCategory);
        Assert.That(containers.Remove(heart, organs), Is.True);
        entMan.DeleteEntity(heart);

        var replacement = entMan.SpawnAtPosition(gland, entMan.GetComponent<TransformComponent>(specimen).Coordinates);
        Assert.That(containers.Insert(replacement, organs), Is.True);
        return replacement;
    }

    private int Balance()
    {
        var query = Pair.Server.EntMan.EntityQueryEnumerator<AbductorStatusConsoleComponent, StoreComponent>();
        Assert.That(query.MoveNext(out _, out var store), Is.True);
        return store!.Balance.GetValueOrDefault(Credit).Int();
    }

    private async Task<(TestMapData Map, Entity<AbductorShipComponent> Ship, EntityUid Abductor, EntityUid Specimen)> SetUpCrew()
    {
        var map = await Pair.CreateTestMap();
        var server = Pair.Server;
        var entMan = server.EntMan;
        Entity<AbductorShipComponent> ship = default;
        EntityUid abductor = default;
        EntityUid specimen = default;

        await server.WaitPost(() =>
        {
            ship = (map.Grid.Owner, entMan.EnsureComponent<AbductorShipComponent>(map.Grid.Owner));
            entMan.System<SharedPhysicsSystem>().SetCanCollide(entMan.SpawnAtPosition(StatusConsole, map.GridCoords), false);
            abductor = entMan.SpawnAtPosition(MobAbductor, map.GridCoords);
            var minds = entMan.System<SharedMindSystem>();
            minds.TransferTo(minds.CreateMind(null, "abductor"), abductor);
            var comp = entMan.EnsureComponent<AbductorComponent>(abductor);
            comp.ArrivalLine = "AbductorCuratorArrivalLone";
            entMan.System<AbductorShipSystem>().AddCrew(ship, (abductor, comp));
            specimen = entMan.SpawnAtPosition(MobHuman, map.GridCoords.Offset(new Vector2(0f, 1f)));
        });

        return (map, ship, abductor, specimen);
    }
}
