#nullable enable
#pragma warning disable RA0002
using System.Collections.Generic;
using System.Linq;
using Content.Client.DamageState;
using Content.Server._Polonium.Replicator.Components;
using Content.Shared._Impstation.Replicator;
using Content.Shared._Polonium.Replicator;
using Content.Shared._Polonium.Replicator.Components;
using Content.Shared.Damage;
using Content.Shared.Emp;
using Content.Shared.Hands.Components;
using Content.Shared.Inventory;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Components;
using Content.Shared.Physics;
using Content.Shared.Projectiles;
using Content.Shared.Prying.Components;
using Content.Shared.Silicons.Laws.Components;
using Content.Shared.Stunnable;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Client.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Replicator;

[TestOf(typeof(ReplicatorModulesComponent))]
public sealed class ReplicatorModuleTest : ReplicatorTestBase
{
    private const string Rookie = "MobReplicatorTest";

    private static readonly Vector2i Site = new(10, 10);
    private static readonly Vector2i Side = Site + new Vector2i(1, 0);
    private static readonly ProtoId<ReplicatorModulePrototype> Plating = "Plating";
    private static readonly ProtoId<ReplicatorModulePrototype> Ram = "Ram";
    private static readonly ProtoId<ReplicatorModulePrototype> Emitter = "Emitter";

    private IEnumerable<ReplicatorModuleStage> Grown(ReplicatorPresetComponent preset, bool all)
    {
        foreach (var (id, count) in preset.Stages)
        {
            var stages = SProtoMan.Index(id).Stages;
            for (var i = all ? 0 : count - 1; i < count; i++)
            {
                yield return stages[i];
            }
        }
    }

    /// <summary>
    /// Every ready-made replicator is what its class and modules say it is.
    /// </summary>
    [Test]
    public async Task ClassesAndModulesAddUp()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var rookie = Replicator(Site);
            var baseSpeed = SComp<MovementSpeedModifierComponent>(rookie).CurrentSprintSpeed;
            var baseHands = SComp<HandsComponent>(rookie).Hands.Count;
            var baseActions = SComp<Content.Shared.Actions.Components.ActionsComponent>(rookie).Actions.Count;
            var baseGun = GunOf(rookie);

            foreach (var proto in SProtoMan.EnumeratePrototypes<EntityPrototype>())
            {
                if (!proto.TryComp<ReplicatorPresetComponent>(out var preset, SEntMan.ComponentFactory) || preset.Class is not { } classId)
                    continue;

                var uid = Replicator(Side, proto.ID);
                var body = SProtoMan.Index(classId);
                var form = body.Forms.Last(form => form.Stages <= preset.Stages.Values.Sum());
                var current = Grown(preset, false).ToList();
                var grown = Grown(preset, true).ToList();
                var gun = GunOf(uid);

                Assert.Multiple(() =>
                {
                    var thresholds = SComp<MobThresholdsComponent>(uid).Thresholds;
                    Assert.That(thresholds.Single(pair => pair.Value == MobState.Dead).Key, Is.EqualTo(form.Health!.Value), proto.ID);
                    Assert.That(SComp<MovementSpeedModifierComponent>(uid).CurrentSprintSpeed,
                        Is.EqualTo(baseSpeed * body.SpeedMultiplier * Product(current, stage => stage.Modifiers.SpeedMultiplier)).Within(0.001f),
                        proto.ID);
                    Assert.That(SComp<HandsComponent>(uid).Hands,
                        Has.Count.EqualTo(baseHands + grown.Sum(stage => stage.Items.Count + stage.SheetHands)),
                        proto.ID);
                    Assert.That(SComp<Content.Shared.Actions.Components.ActionsComponent>(uid).Actions,
                        Has.Count.EqualTo(baseActions + grown.Sum(stage => stage.Actions.Count)),
                        proto.ID);
                    Assert.That(gun.FireRate,
                        Is.EqualTo(baseGun.FireRate * Product(current, stage => stage.Modifiers.FireRateMultiplier)).Within(0.001f),
                        proto.ID);
                    Assert.That(gun.Capacity, Is.EqualTo(baseGun.Capacity + current.Sum(stage => stage.Modifiers.GunCapacityBonus)), proto.ID);
                    Assert.That(gun.Cooldown,
                        Is.EqualTo(baseGun.Cooldown * Product(current, stage => stage.Modifiers.GunRechargeMultiplier)).Within(0.001f),
                        proto.ID);
                    foreach (var name in body.Components.Keys.Concat(grown.SelectMany(stage => stage.Components.Keys)))
                    {
                        Assert.That(SEntMan.HasComponent(uid, SEntMan.ComponentFactory.GetRegistration(name).Type), $"{proto.ID}: {name}");
                    }
                });
                SDeleteNow(uid);
            }
        });
    }

    private static float Product(IEnumerable<ReplicatorModuleStage> stages, Func<ReplicatorModuleStage, float> value)
    {
        return stages.Aggregate(1f, (result, stage) => result * value(stage));
    }

    private (float FireRate, int Capacity, float Cooldown) GunOf(EntityUid uid)
    {
        Assert.That(Hands.TryGetHeldItem(uid, SComp<ReplicatorComponent>(uid).StunRayHandId, out var gun), Is.True);
        var ammo = SComp<BasicEntityAmmoProviderComponent>(gun!.Value);
        Assert.That(ammo.Count, Is.EqualTo(ammo.Capacity));
        return (SComp<GunComponent>(gun.Value).FireRateModified, ammo.Capacity!.Value, SComp<RechargeBasicEntityAmmoComponent>(gun.Value).RechargeCooldown);
    }

    [Test]
    public async Task ModulesChangeHowItFightsAndPries()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var rookie = Replicator(Site);
            var defender = Replicator(Side, "MobReplicatorTestDefender3");
            var fighter = Replicator(Side, "MobReplicatorTestFighter3");

            Hurt(rookie, 20);
            Hurt(defender, 20);
            Assert.That(Damage.GetTotalDamage(defender), Is.EqualTo(Damage.GetTotalDamage(rookie)), "Hurt goes past every resistance");

            var hit = new DamageSpecifier();
            hit.DamageDict["Blunt"] = 20;
            hit.DamageDict["Caustic"] = -1;
            var rookieHit = Damage.ChangeDamage(rookie, hit).DamageDict;
            var defenderHit = Damage.ChangeDamage(defender, hit).DamageDict;
            var plating = SProtoMan.Index(Plating).Stages[^1].Modifiers.DamageCoefficient;
            Assert.That(defenderHit["Blunt"].Float(), Is.EqualTo(rookieHit["Blunt"].Float() * plating).Within(0.1f));
            Assert.That(defenderHit["Caustic"], Is.EqualTo(rookieHit["Caustic"]), "Plating does not get in the way of healing");

            var melee = SEntMan.System<SharedMeleeWeaponSystem>();
            var ram = SProtoMan.Index(Ram).Stages[^1].Modifiers.MeleeBonus.GetTotal();
            Assert.That(melee.GetDamage(fighter, fighter).GetTotal() - melee.GetDamage(rookie, rookie).GetTotal(), Is.EqualTo(ram));

            var pry = new GetPryTimeModifierEvent(fighter);
            SEntMan.EventBus.RaiseLocalEvent(fighter, ref pry);
            Assert.That(pry.PryTimeModifier, Is.EqualTo(MathF.Pow(SComp<ReplicatorModulesComponent>(fighter).PryTimePerStage, 6)).Within(0.001f));
        });
    }

    [Test]
    public async Task ChamberRebuildsAndGrows()
    {
        await Setup();
        EntityUid chamber = default;
        EntityUid replicator = default;
        ReplicatorModulesComponent modules = default!;

        void Ask(BoundUserInterfaceMessage message)
        {
            message.Actor = replicator;
            SEntMan.EventBus.RaiseLocalEvent(chamber, (object) message, true);
        }

        async Task Wait()
        {
            await RunSeconds((float) SComp<ReplicatorEvolutionChamberComponent>(chamber).InstallTime.TotalSeconds + 1);
        }

        await Server.WaitPost(() =>
        {
            replicator = Replicator(Site);
            chamber = Spawn("ReplicatorEvolutionChamber", Side);
            modules = SComp<ReplicatorModulesComponent>(replicator);
            Ask(new ReplicatorEvolutionGrowMessage(Emitter));
        });
        await Wait();
        await Server.WaitAssertion(() =>
        {
            Assert.That(modules.Stages, Is.Empty, "It has no class to grow a branch of");
            Ask(new ReplicatorEvolutionSpecializeMessage("Fighter"));
        });
        await Wait();
        await Server.WaitAssertion(() =>
        {
            Assert.That(modules.Class?.Id, Is.EqualTo("Fighter"));
            Ask(new ReplicatorEvolutionSpecializeMessage("Scout"));
        });
        await Wait();
        await Server.WaitAssertion(() =>
        {
            Assert.That(modules.Class?.Id, Is.EqualTo("Fighter"), "The choice is final");
            Ask(new ReplicatorEvolutionGrowMessage(Emitter));
        });
        await Wait();
        await Server.WaitAssertion(() =>
        {
            Assert.That(modules.Stages, Is.Empty, "The nest has nothing to pay with");
            Stock = 10000;
            Ask(new ReplicatorEvolutionGrowMessage("Cloak"));
        });
        await Wait();

        var stages = SProtoMan.Index(Emitter).Stages;
        await Server.WaitAssertion(() =>
        {
            Assert.That(modules.Stages, Is.Empty, "Fighters have no cloak");
            Ask(new ReplicatorEvolutionGrowMessage(Emitter));
        });
        await Wait();
        await Server.WaitAssertion(() =>
        {
            Assert.That(modules.Stages[Emitter], Is.EqualTo(1));
            Assert.That(Stock, Is.EqualTo(10000 - stages[0].Cost));
            Ask(new ReplicatorEvolutionGrowMessage(Emitter));
        });
        await Wait();
        await Server.WaitAssertion(() =>
        {
            Assert.That(modules.Stages[Emitter], Is.EqualTo(1), "The nest is too small");
            NestComp.CurrentLevel = 3;
            modules.MaxStages = 1;
            Ask(new ReplicatorEvolutionGrowMessage(Emitter));
        });
        await Wait();
        await Server.WaitAssertion(() =>
        {
            Assert.That(modules.Stages[Emitter], Is.EqualTo(1), "The shell is full");
            modules.MaxStages = 5;
            Ask(new ReplicatorEvolutionGrowMessage(Emitter));
        });
        await Wait();
        await Server.WaitAssertion(() =>
        {
            Assert.That(modules.Stages[Emitter], Is.EqualTo(2));
            Assert.That(Stock, Is.EqualTo(10000 - stages[0].Cost - stages[1].Cost));
            var state = (ReplicatorEvolutionState) SComp<UserInterfaceComponent>(chamber).States[ReplicatorEvolutionUiKey.Key];
            Assert.That((state.Budget, state.NestLevel), Is.EqualTo((Stock, NestComp.CurrentLevel)));
        });
    }

    [Test]
    public async Task ChamberWindowUpdatesNextToOtherWindows()
    {
        await Setup();
        EntityUid replicator = default;
        EntityUid chamber = default;
        await Server.WaitPost(() =>
        {
            replicator = Replicator(Site);
            chamber = Spawn("ReplicatorEvolutionChamber", Side);
            GiveMind(replicator, "replicator", ServerSession);
        });
        await RunTicksSync(10);
        await Server.WaitAssertion(() =>
        {
            var ui = SEntMan.System<SharedUserInterfaceSystem>();
            Assert.That(ui.TryOpenUi(replicator, SiliconLawsUiKey.Key, replicator), Is.True);
            Assert.That(ui.TryOpenUi(chamber, ReplicatorEvolutionUiKey.Key, replicator), Is.True);
        });
        await RunTicksSync(10);
        await Client.WaitAssertion(() =>
        {
            var ui = CEntMan.System<SharedUserInterfaceSystem>();
            Assert.That(ui.IsUiOpen(ToClientUid(replicator), SiliconLawsUiKey.Key), Is.True);
            Assert.That(ui.IsUiOpen(ToClientUid(chamber), ReplicatorEvolutionUiKey.Key), Is.True);
        });
        await Server.WaitPost(() =>
        {
            SEntMan.EventBus.RaiseLocalEvent(chamber, new ReplicatorEvolutionSpecializeMessage("Fighter") { Actor = replicator });
        });
        await RunSeconds((float) SComp<ReplicatorEvolutionChamberComponent>(chamber).InstallTime.TotalSeconds + 1);
        await Client.WaitAssertion(() =>
        {
            Assert.That(CComp<ReplicatorModulesComponent>(ToClientUid(replicator)).Class?.Id, Is.EqualTo("Fighter"));
            Assert.That(CEntMan.System<SharedUserInterfaceSystem>().IsUiOpen(ToClientUid(chamber), ReplicatorEvolutionUiKey.Key), Is.True);
        });
    }

    [Test]
    public async Task FiresAFanOfRays()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var fighter = Replicator(Site, "MobReplicatorTestFighter3");
            Assert.That(UseAt(fighter, "ActionReplicatorVolley", Site + new Vector2i(4, 0)), Is.True);
            Assert.That(SEntMan.EntityQuery<ProjectileComponent>().Count(shot => shot.Shooter == fighter),
                Is.EqualTo(ActionEvent<ReplicatorVolleyActionEvent>(fighter, "ActionReplicatorVolley").Count));
        });
    }

    [Test]
    public async Task DashesTheWayItFaces()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var scout = Replicator(Site, "MobReplicatorTestScout3");
            Assert.That(Use(scout, "ActionReplicatorDash"), Is.True);
            Assert.That(SComp<PhysicsComponent>(scout).LinearVelocity.Length(),
                Is.EqualTo(ActionEvent<ReplicatorDashActionEvent>(scout, "ActionReplicatorDash").Speed).Within(0.01f));
        });
    }

    [Test]
    public async Task MendsOtherReplicatorsUntilTheyAreWhole()
    {
        await Setup();
        EntityUid defender = default;
        EntityUid wall = default;
        await Server.WaitAssertion(() =>
        {
            defender = Replicator(Site, "MobReplicatorTestDefender3");
            wall = Spawn("WallReplicator", Side);
            Assert.That(Use(defender, "ActionReplicatorRepair", wall), Is.False, "It is whole");
            Hurt(wall, 40);
            Assert.That(Use(defender, "ActionReplicatorRepair", wall), Is.True);
        });

        var mend = ActionEvent<ReplicatorRepairActionEvent>(defender, "ActionReplicatorRepair");
        await RunSeconds((float) mend.Delay.TotalSeconds + 1);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Damage.GetTotalDamage(wall).Float(), Is.EqualTo(40 - mend.Heal).Within(0.1f));
            Assert.That(SEntMan.HasComponent<JointVisualsComponent>(defender), Is.True);
        });
        await RunSeconds((float) mend.Delay.TotalSeconds);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Damage.GetTotalDamage(wall).Float(), Is.Zero);
            Assert.That(SEntMan.HasComponent<JointVisualsComponent>(defender), Is.False);
        });
    }

    [Test]
    public async Task SendsWhatItCarriesToTheNest()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var builder = Replicator(Site, "MobReplicatorTestBuilder3");
            Assert.That(Use(builder, "ActionReplicatorSendCargo"), Is.False);
            var hands = SComp<HandsComponent>(builder).Hands.Count;
            var sheets = GiveSheets(builder, 7);
            Assert.That(Use(builder, "ActionReplicatorSendCargo"), Is.True);
            Assert.That(Stock, Is.EqualTo(700));
            Assert.That(SEntMan.IsQueuedForDeletion(sheets), Is.True);
            Assert.That(SComp<HandsComponent>(builder).Hands, Has.Count.EqualTo(hands));
        });
    }

    [Test]
    public async Task HunterMarksAndTracksTheCrew()
    {
        await Setup();
        EntityUid hunter = default;
        EntityUid near = default;
        EntityUid far = default;
        await Server.WaitAssertion(() =>
        {
            hunter = Replicator(new Vector2i(1, 10), "MobReplicatorTestHunter3");
            near = Person(new Vector2i(5, 10));
            far = Person(new Vector2i(20, 10));
            Assert.That(Use(hunter, "ActionReplicatorScan"), Is.True);
            Assert.That(SEntMan.HasComponent<ReplicatorMarkedComponent>(near), Is.True);
            Assert.That(SEntMan.HasComponent<ReplicatorMarkedComponent>(far), Is.False);
            Assert.That(Use(hunter, "ActionReplicatorMark", near), Is.True);
        });
        await RunSeconds((float) ActionEvent<ReplicatorScanActionEvent>(hunter, "ActionReplicatorScan").Duration.TotalSeconds + 1);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<ReplicatorMarkedComponent>(near), Is.True, "The mark outlasts the scan");
            Assert.That(DistanceTo(near, new Vector2i(5, 10)), Is.LessThan(1));
            var target = SComp<ReplicatorTrackerComponent>(hunter).Target;
            Assert.That((target.Position - SEntMan.System<SharedTransformSystem>().GetWorldPosition(near)).Length(), Is.LessThan(0.5f));
            SComp<ReplicatorMarkedComponent>(near).EndTime = SGameTiming.CurTime;
        });
        await RunTicksSync(5);
        await Server.WaitAssertion(() => Assert.That(SEntMan.HasComponent<ReplicatorMarkedComponent>(near), Is.False));
    }

    [Test]
    public async Task EmpStunsIt()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var replicator = Replicator(Site);
            var pulse = new EmpPulseEvent(100, false, false, TimeSpan.FromSeconds(1), null);
            SEntMan.EventBus.RaiseLocalEvent(replicator, ref pulse);
            Assert.That(pulse.Affected, Is.True);
            Assert.That(SEntMan.HasComponent<StunnedComponent>(replicator), Is.True);
        });
    }

    [Test]
    public async Task RecallsStunnedPreyOnce([Values] bool warded)
    {
        await Setup();
        EntityUid hunter = default;
        EntityUid prey = default;
        var start = Site + new Vector2i(0, 1);
        await Server.WaitAssertion(() =>
        {
            hunter = Replicator(Site, "MobReplicatorTestHunter3");
            prey = Person(start);
            if (warded)
                Assert.That(SEntMan.System<InventorySystem>().TryEquip(prey, Spawn("ClothingOuterArmorNaniteWard", start), "outerClothing", true, true), Is.True);

            Assert.That(Use(hunter, "ActionReplicatorTeleportPrey", prey), Is.False, "It can still run");
            Assert.That(SEntMan.System<SharedStunSystem>().TryAddParalyzeDuration(prey, TimeSpan.FromSeconds(10)), Is.True);
            Assert.That(Use(hunter, "ActionReplicatorTeleportPrey", prey), Is.Not.EqualTo(warded));
        });
        await RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(DistanceTo(prey, start), warded ? Is.LessThan(1f) : Is.GreaterThan(1.5f));
            Assert.That(SEntMan.HasComponent<ReplicatorRecallImmuneComponent>(prey), Is.Not.EqualTo(warded));
            if (warded)
                return;

            Assert.That(DistanceTo(prey, NestTile), Is.GreaterThan(5));
            var immune = SComp<ReplicatorRecallImmuneComponent>(prey);
            Assert.That((immune.EndTime - SGameTiming.CurTime).TotalSeconds, Is.GreaterThan(13).And.LessThan(15));
            SEntMan.System<SharedTransformSystem>().SetCoordinates(prey, At(start));
            Assert.That(Use(hunter, "ActionReplicatorTeleportPrey", prey), Is.False);
            immune.EndTime = SGameTiming.CurTime;
        });
        await RunTicksSync(5);
        await Server.WaitAssertion(() => Assert.That(SEntMan.HasComponent<ReplicatorRecallImmuneComponent>(prey), Is.False));
    }

    [TestCase("MobReplicatorTestFighter1", false)]
    [TestCase("MobReplicatorTestDefender3", false)]
    [TestCase("MobReplicatorTestScout2", true)]
    public async Task ClientSeesItsForm(string proto, bool dead)
    {
        await Setup();
        EntityUid uid = default;
        string state = default!;
        await Server.WaitPost(() =>
        {
            uid = Replicator(Site, proto);
            var modules = SComp<ReplicatorModulesComponent>(uid);
            var form = SProtoMan.Index(modules.Class!.Value).Forms.Last(form => form.Stages <= modules.Stages.Values.Sum());
            state = dead ? $"{form.State}_dead" : form.State;
            if (dead)
                MobStates.ChangeMobState(uid, MobState.Dead);
        });
        await RunTicksSync(10);
        await Client.WaitAssertion(() =>
        {
            var client = ToClientUid(uid);
            var sprites = CEntMan.System<SpriteSystem>();
            var sprite = (client, CComp<SpriteComponent>(client));
            var body = sprites.LayerMapGet(sprite, DamageStateVisualLayers.Base);
            var thrust = sprites.LayerMapGet(sprite, ReplicatorVisuals.Thrust);
            Assert.That(sprites.LayerGetRsiState(sprite, body).Name, Is.EqualTo(state));
            Assert.That(sprite.Item2[thrust].Visible, Is.Not.EqualTo(dead));
        });
    }
}
