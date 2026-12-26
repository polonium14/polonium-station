#nullable enable
#pragma warning disable RA0002
using System.Linq;
using Content.IntegrationTests.Tests.Helpers;
using Content.Server._Polonium.Body;
using Content.Server._Polonium.Horror;
using Content.Server._Polonium.MindTakeover;
using Content.Server.Ghost.Roles.Components;
using Content.Server.Gravity;
using Content.Server.Resist;
using Content.Shared._Polonium.Horror.Components;
using Content.Shared._Polonium.Weapons.Melee;
using Content.Shared._Shitmed.Body;
using Content.Shared._Shitmed.Medical.Surgery;
using Content.Shared._Shitmed.Medical.Surgery.Conditions;
using Content.Shared._Shitmed.Medical.Surgery.Steps.Parts;
using Content.Shared.ActionBlocker;
using Content.Shared.Actions.Components;
using Content.Shared.Atmos;
using Content.Shared.Bed.Cryostorage;
using Content.Shared.BloodCult;
using Content.Shared.BloodCult.Components;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.CombatMode;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Doors.Components;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.Fluids.Components;
using Content.Shared.Gibbing;
using Content.Shared.Gravity;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Medical.HealthAnalyzer;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Objectives.Systems;
using Content.Shared.Radio;
using Content.Shared.Radio.Components;
using Content.Shared.Roles;
using Content.Shared.Standing;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stunnable;
using Content.Shared.Tools.Systems;
using Content.Shared.Weapons.Melee;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Physics.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Horror;

[TestOf(typeof(EldritchHorrorSystem))]
public sealed class EldritchHorrorTest : PeopleTestBase
{
    private static readonly EntProtoId Sugar = "StatusEffectHorrorSugar";
    private static readonly ProtoId<DamageTypePrototype> Blunt = "Blunt";

    private EntityUid _horror;
    private EntityUid _host;
    private EntityUid _other;

    private EldritchHorrorSystem System => SEntMan.System<EldritchHorrorSystem>();
    private EldritchHorrorComponent Comp => SComp<EldritchHorrorComponent>(_horror);
    private Entity<EldritchHorrorComponent> Horror => (_horror, Comp);

    private sealed class RadioListenerSystem : TestListenerSystem<RadioReceiveEvent>;

    private async Task Setup(bool infested = true)
    {
        var sessions = await SetupRow(8, 3);
        await Server.WaitPost(() =>
        {
            _host = Human(1, "Host Hostowski", sessions[0]);
            _other = Human(3, "Other Otherowski", sessions[1]);
            _horror = Spawn("MobEldritchHorror", 0);
            SEntMan.System<SharedRoleSystem>().MindAddRole(GiveMind(_horror, "horror", sessions[2]), "MindRoleEldritchHorror");
            if (infested)
                Assert.That(System.Infest(Horror, _host), Is.True);
        });
    }

    private EntityUid Spawn(EntProtoId proto, float x)
    {
        return SSpawnAtPosition(proto, Tile(x));
    }

    private void Hurt(EntityUid uid, int amount)
    {
        var damage = new DamageSpecifier(SProtoMan.Index(Blunt), amount);
        SEntMan.System<DamageableSystem>().TryChangeDamage(uid, damage, true);
    }

    private void Sweeten(EntityUid uid)
    {
        Assert.That(SEntMan.System<StatusEffectsSystem>().TryAddStatusEffectDuration(uid, Sugar, TimeSpan.FromMinutes(1)), Is.True);
    }

    private EntityUid? MindOf(EntityUid uid)
    {
        return Minds.GetMind(uid);
    }

    private bool Alive(EntityUid uid)
    {
        return SEntMan.System<MobStateSystem>().IsAlive(uid);
    }

    [Test]
    public async Task CrawlsOnlyIntoAnOpenHead()
    {
        await Setup(false);
        await Server.WaitAssertion(() =>
        {
            var helmet = Spawn("ClothingHeadHelmetEVA", 1);
            Assert.That(SEntMan.System<InventorySystem>().TryEquip(_host, helmet, "head", true, true), Is.True);
            Assert.That(Use(_horror, "ActionHorrorInfest", _host), Is.False, "It got through a sealed helmet");
            SEntMan.DeleteEntity(helmet);

            Sweeten(_host);
            Assert.That(Use(_horror, "ActionHorrorInfest", _host), Is.False, "It got into a head full of sugar");
            SEntMan.System<StatusEffectsSystem>().TryRemoveStatusEffect(_host, Sugar);
        });

        await RunTicksSync(2);
        await Server.WaitAssertion(() => Assert.That(Use(_horror, "ActionHorrorInfest", _host), Is.True));
        await RunSeconds((float) Comp.InfestTime.TotalSeconds + 1);
        await Server.WaitAssertion(() => Assert.That(Comp.Host, Is.EqualTo(_host)));
    }

    [Test]
    public async Task LeapsIntoAHeadFurtherAway([Values] bool getsAway)
    {
        await Setup(false);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Use(_horror, "ActionHorrorInfest", _other), Is.True);
            Assert.That(Comp.Host, Is.Null);
            if (getsAway)
                MoveTo(_other, 7);
        });

        await RunSeconds((float) Comp.InfestTime.TotalSeconds + 1);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Comp.Host, Is.EqualTo(getsAway ? null : (EntityUid?) _other));
            Assert.That(Comp.LeapTarget, Is.Null);
        });
    }

    [Test]
    public async Task HoldsOnToAFaceForAWhile([Values] bool helmet)
    {
        await Setup(false);
        await Server.WaitAssertion(() =>
        {
            if (helmet)
                Assert.That(SEntMan.System<InventorySystem>().TryEquip(_other, Spawn("ClothingHeadHelmetEVA", 3), "head", true, true), Is.True);
            Assert.That(Use(_horror, "ActionHorrorFaceLeap", _other), Is.True);
        });

        await RunSeconds(1);
        await Server.WaitAssertion(() =>
        {
            Assert.That((Comp.Face, SComp<HorrorFaceComponent>(_other).Horror), Is.EqualTo(((EntityUid?) _other, (EntityUid?) _horror)));
            Assert.That(SComp<TransformComponent>(_horror).ParentUid, Is.EqualTo(_other), "It doesn't move with the person");
            Assert.That(SEntMan.System<ActionBlockerSystem>().CanMove(_horror), Is.False);
            Assert.That(SComp<BlindableComponent>(_other).IsBlind, Is.Not.EqualTo(helmet));

            var aim = new MeleeAimEvent();
            SEntMan.EventBus.RaiseLocalEvent(_other, ref aim);
            Assert.That(aim.Miss, Is.Not.EqualTo(helmet));
            Assert.That(SEntMan.System<SharedHandsSystem>().TryPickupAnyHand(_host, _horror), Is.False);
        });
    }

    [Test]
    public async Task LeapsWhileItRuns()
    {
        await Setup(false);
        await Server.WaitPost(() =>
        {
            var gravity = SEntMan.EnsureComponent<GravityComponent>(Grid);
            SEntMan.System<GravitySystem>().EnableGravity(Grid, gravity);
            gravity.Inherent = true;
            MoveTo(_other, 4);
            MoveTo(_horror, 7);
            SComp<InputMoverComponent>(_horror).HeldMoveButtons = MoveButtons.Left;
        });

        await RunTicksSync(5);
        await Server.WaitAssertion(() => Assert.That(Use(_horror, "ActionHorrorFaceLeap", _other), Is.True));
        await RunSeconds(1);
        await Server.WaitAssertion(() => Assert.That(Comp.Face, Is.EqualTo(_other)));
    }

    [TestCase("time")]
    [TestCase("other")]
    [TestCase("person")]
    [TestCase("gib")]
    public async Task GetsOffTheFace(string how)
    {
        await Setup(false);
        await Server.WaitAssertion(() =>
        {
            MoveTo(_horror, 4);
            MoveTo(_host, 2.5f);
            Assert.That(Use(_horror, "ActionHorrorFaceLeap", _other), Is.True);
        });

        await RunSeconds(1);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Comp.Face, Is.EqualTo(_other));
            void Click(EntityUid user) => SEntMan.System<SharedInteractionSystem>().InteractHand(user, _horror);
            switch (how)
            {
                case "other": Click(_host); break;
                case "person": Click(_other); break;
                case "gib": SEntMan.System<GibbingSystem>().Gib(_other); break;
            }
        });

        await RunSeconds(how == "time" ? (float) Comp.FaceTime.TotalSeconds : 2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(_horror), Is.True);
            Assert.That(Comp.Face, how == "person" ? Is.EqualTo(_other) : Is.Null);
            if (how is "person" or "gib")
                return;

            Assert.That(SComp<TransformComponent>(_horror).ParentUid, Is.Not.EqualTo(_other));
            Assert.That(SComp<PhysicsComponent>(_horror).CanCollide, Is.True);
            Assert.That(SComp<BlindableComponent>(_other).IsBlind, Is.False);
            Assert.That(SEntMan.HasComponent<BlurryVisionComponent>(_other), Is.True, "It sees well right away");

            var leap = SComp<ActionsComponent>(_horror).Actions.Single(uid => SComp<MetaDataComponent>(uid).EntityPrototype?.ID == "ActionHorrorFaceLeap");
            Assert.That(SComp<ActionComponent>(leap).Cooldown?.End, Is.GreaterThan(SGameTiming.CurTime), "It can leap again right away");
        });

        if (how is "person" or "gib")
            return;

        await RunSeconds((float) Comp.FaceBlurTime.TotalSeconds);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<HorrorFaceComponent>(_other), Is.False);
            Assert.That(SEntMan.HasComponent<BlurryVisionComponent>(_other), Is.False);
        });
    }

    [TestCase("Airlock", false, true)]
    [TestCase("Airlock", true, false)]
    [TestCase("HospitalCurtains", false, false)]
    public async Task CrawlsSlowlyUnderAClosedDoor(string proto, bool welded, bool slow)
    {
        await Setup(false);
        EntityUid door = default;
        await Server.WaitAssertion(() =>
        {
            var gravity = SEntMan.EnsureComponent<GravityComponent>(Grid);
            SEntMan.System<GravitySystem>().EnableGravity(Grid, gravity);
            gravity.Inherent = true;
            door = Spawn(proto, 5);
            if (welded)
                SEntMan.System<WeldableSystem>().SetWeldedState(door, true);

            MoveTo(_horror, 4);
            SComp<InputMoverComponent>(_horror).HeldMoveButtons = MoveButtons.Right;
        });

        float Position() => SComp<TransformComponent>(_horror).LocalPosition.X;
        await RunSeconds(1);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Position(), welded ? Is.LessThan(5f) : slow ? Is.InRange(5f, 6f) : Is.GreaterThan(6f));
            Assert.That(Comp.UnderDoor, Is.EqualTo(slow));
        });

        await RunSeconds(3);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Position(), welded ? Is.LessThan(5f) : Is.GreaterThan(6f));
            Assert.That(Comp.UnderDoor, Is.False, "It is still slow in the open");
            Assert.That(SComp<DoorComponent>(door).State, Is.Not.EqualTo(DoorState.Open), "The door let it in");
        });
    }

    [Test]
    public async Task EveryoneGetsTheirMindBack([Values] bool hostDies)
    {
        await Setup();
        EntityUid? hostMind = null;
        await Server.WaitAssertion(() =>
        {
            hostMind = MindOf(_host);
            Assert.That(System.TakeControl(Horror), Is.True);
            Assert.That(MindOf(_host), Is.Not.EqualTo(hostMind));
            if (hostDies)
                SEntMan.System<GibbingSystem>().Gib(_host);
            else
                SEntMan.DeleteEntity(_horror);
        });

        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityQuery<CaptiveMindComponent>(), Is.Empty, "Someone is still locked in");
            if (!hostDies)
            {
                Assert.That(MindOf(_host), Is.EqualTo(hostMind));
                return;
            }

            Assert.That(SEntMan.EntityExists(_horror), Is.True);
            Assert.That((Comp.Controlling, Comp.Host), Is.EqualTo((false, (EntityUid?) null)));
            Assert.That(MindOf(_horror), Is.Not.Null, "Its mind is gone with the body");
        });
    }

    [Test]
    public async Task SafeInAHeadUntilItLeaves()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            bool Immune()
            {
                var ev = new RefreshPressureImmunityEvent();
                SEntMan.EventBus.RaiseLocalEvent(_horror, ref ev);
                return ev.IsImmune;
            }

            Assert.That(Immune(), Is.True, "The vacuum outside hurts it in a head");
            Assert.That(SEntMan.HasComponent<CanEscapeInventoryComponent>(_horror), Is.False, "Moving pushes it out of the head");
            Assert.That(SEntMan.HasComponent<HealthAnalyzerComponent>(_horror), Is.True, "It can't scan its host");

            SEntMan.System<SharedContainerSystem>().TryRemoveFromContainer(_horror, true);
            Assert.That(Comp.Host, Is.Null, "It still has a host it isn't in");
            Assert.That(Immune(), Is.False);
            Assert.That(SEntMan.HasComponent<CanEscapeInventoryComponent>(_horror), Is.True);
            Assert.That(SEntMan.HasComponent<HealthAnalyzerComponent>(_horror), Is.False, "Whoever picks it up can scan people with it");
        });

        await RunTicksSync(2);
        await Server.WaitAssertion(() => Assert.That(SEntMan.HasComponent<EldritchHorrorInfestedComponent>(_host), Is.False));
    }

    [Test]
    public async Task MovesTheBodyForAWhile()
    {
        await Setup();
        EntityUid? horror = null, owner = null;
        await Server.WaitAssertion(() =>
        {
            (horror, owner) = (MindOf(_horror), MindOf(_host));

            Hurt(_host, (int) Comp.ControlBreakDamage + 5);
            Assert.That(Use(_horror, "ActionHorrorTakeControl"), Is.True);
            Assert.That(MindOf(_host), Is.EqualTo(horror));
            var captive = SComp<MindTakeoverComponent>(_host).Captive;
            Assert.That(MindOf(captive), Is.EqualTo(owner));
            Assert.That(SComp<EyeComponent>(captive).Target, Is.EqualTo(_host), "The owner of the body sees nothing");
        });

        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Comp.Controlling, Is.True);
            Hurt(_host, (int) Comp.ControlBreakDamage);
        });

        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That((Comp.Controlling, MindOf(_host), MindOf(_horror)), Is.EqualTo((false, owner, horror)), "Pain didn't throw it out");

            var action = SComp<ActionsComponent>(_horror).Actions.Single(uid => SComp<MetaDataComponent>(uid).EntityPrototype?.ID == "ActionHorrorTakeControl");
            Assert.That(SComp<ActionComponent>(action).Cooldown?.End, Is.GreaterThan(SGameTiming.CurTime + Comp.ControlTime), "It can take the body again right away");
        });
    }

    [Test]
    public async Task ControlLeavesRolesAlone()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var owner = MindOf(_host)!.Value;
            var roles = SEntMan.System<SharedRoleSystem>();
            SEntMan.RemoveComponent<BloodstreamComponent>(_host);
            SEntMan.EnsureComponent<BloodCultistComponent>(_host);
            roles.MindAddRole(owner, "MindRoleCultist", silent: true);

            Assert.That(System.TakeControl(Horror), Is.True);
            Assert.That(SComp<GhostRoleComponent>(_horror).Taken, Is.True, "Ghosts can take the horror while it moves the body");

            SEntMan.System<MindTakeoverSystem>().End(_host);
            Assert.That(MindOf(_host), Is.EqualTo(owner));
            Assert.That(roles.MindHasRole<BloodCultRoleComponent>(owner), Is.True, "The host fell out of the cult");
            Assert.That(SEntMan.HasComponent<GhostTakeoverAvailableComponent>(_horror), Is.True, "Ghosts can't take a horror left by its player");

            SEntMan.RemoveComponent<BloodCultistComponent>(_host);
        });
    }

    [Test]
    public async Task MakesRoomForAnotherMind()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var newcomer = MindOf(_other)!.Value;
            var session = SComp<ActorComponent>(_other).PlayerSession;
            Assert.That(System.TakeControl(Horror), Is.True);

            Minds.TransferTo(newcomer, _host);
            Assert.That(MindOf(_host), Is.EqualTo(newcomer));
            Assert.That(session.AttachedEntity, Is.EqualTo(_host), "The new mind has a body its player doesn't see");
            Assert.That(Comp.Controlling, Is.False);
        });
    }

    [Test]
    public async Task OwnerAndSugarTakeTheBodyBack([Values] bool sugar)
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Assert.That(System.TakeControl(Horror), Is.True);
            if (sugar)
            {
                Sweeten(_host);
                return;
            }

            Comp.ResistMin = TimeSpan.FromSeconds(1);
            Comp.ResistMax = TimeSpan.FromSeconds(1.5);
            var captive = SComp<MindTakeoverComponent>(_host).Captive;
            Assert.That(Use(captive, "ActionHorrorResistControl"), Is.True);
            Assert.That(Use(captive, "ActionHorrorResistControl"), Is.False, "Resisting twice helps twice");
        });

        await RunSeconds(2);
        await Server.WaitAssertion(() => Assert.That(Comp.Controlling, Is.False));
    }

    [Test]
    public async Task SugarWorksEatenAndInjected([Values] bool injected)
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Assert.That(System.IsSugared(_host), Is.False);
            var sugar = new Solution("Sugar", 5);
            var stomach = SEntMan.System<BodySystem>().EnumerateOrgans<StomachComponent>(_host).First();
            Assert.That(injected
                ? SEntMan.System<BloodstreamSystem>().TryAddToBloodstream(_host, sugar)
                : SEntMan.System<StomachSystem>().TryTransferSolution(stomach.Owner, sugar), Is.True);
        });

        await RunSeconds(3);
        await Server.WaitAssertion(() => Assert.That(System.IsSugared(_host), Is.True));
    }

    [Test]
    public async Task ShieldKeepsTheBody()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Assert.That(System.TakeControl(Horror), Is.True);
            Shield(_host);
            Assert.That(Comp.Controlling, Is.False, "The shield left it in the body");
            Assert.That(Use(_horror, "ActionHorrorTakeControl"), Is.False);
            Assert.That(Comp.Host, Is.EqualTo(_host), "The shield threw it out of the head");
        });
    }

    [Test]
    public async Task OneEggFromABody()
    {
        await Setup();
        EntityUid egg = default;
        ProtoId<ReagentPrototype> inside = default;
        await Server.WaitAssertion(() =>
        {
            Assert.That(System.TakeControl(Horror), Is.True);
            Comp.Chemicals = Comp.EggCost - 1;
            Assert.That(Use(_host, "ActionHorrorLayEgg"), Is.False, "An egg for free");
            Comp.Chemicals = Comp.MaxChemicals;
            Assert.That(Use(_host, "ActionHorrorLayEgg"), Is.True);
        });

        await RunSeconds((float) Comp.LayTime.TotalSeconds + 1);
        await Server.WaitAssertion(() =>
        {
            var query = SEntMan.EntityQueryEnumerator<HorrorEggComponent>();
            Assert.That(query.MoveNext(out egg, out var comp), Is.True, "There is no egg");
            Assert.That(Comp.Chemicals, Is.InRange(Comp.MaxChemicals - Comp.EggCost, Comp.MaxChemicals - Comp.EggCost + Comp.ChemicalRegen));
            Assert.That(SEntMan.System<SensesSystem>().GetBrainEfficiency(_host), Is.LessThan(0.3f), "The host's brain is fine");

            Comp.Chemicals = Comp.MaxChemicals;
            Assert.That(Use(_host, "ActionHorrorLayEgg"), Is.False, "The same body gave another egg");

            Assert.That(SEntMan.HasComponent<GhostRoleComponent>(egg), Is.False, "It hatches right away");
            comp!.RipensAt = SGameTiming.CurTime;
        });

        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<GhostRoleComponent>(egg), Is.True, "Nobody can hatch from it");
            Assert.That(SEntMan.System<SharedSolutionContainerSystem>().TryGetSolution(egg, "egg", out _, out var solution), Is.True);
            inside = solution!.Contents.Single().Reagent.Prototype;

            MoveTo(egg, 6);
            Hurt(egg, 1);
        });

        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(egg), Is.False, "One hit doesn't break it");

            var spilled = false;
            var solutions = SEntMan.System<SharedSolutionContainerSystem>();
            var puddles = SEntMan.EntityQueryEnumerator<PuddleComponent>();
            while (puddles.MoveNext(out var uid, out var puddle))
            {
                spilled |= solutions.TryGetSolution(uid, puddle.SolutionName, out _, out var solution) && solution.ContainsPrototype(inside);
            }

            Assert.That(spilled, Is.True, "Nothing ran out of it");
        });
    }

    [Test]
    public async Task HostIsTooWeakAfterAnEgg()
    {
        await Setup();
        EntityUid crowbar = default;
        EntityUid egg = default;
        bool CanThrow() => SEntMan.System<ActionBlockerSystem>().CanThrow(_host, crowbar);
        bool Swing()
        {
            MoveTo(egg, 1);
            return SEntMan.System<SharedMeleeWeaponSystem>().AttemptLightAttack(_host, crowbar, SComp<MeleeWeaponComponent>(crowbar), egg);
        }

        await Server.WaitAssertion(() =>
        {
            crowbar = Spawn("Crowbar", 1);
            Assert.That(SEntMan.System<SharedHandsSystem>().TryForcePickupAnyHand(_host, crowbar), Is.True);
            Assert.That(CanThrow(), Is.True);

            Assert.That(System.TakeControl(Horror), Is.True);
            Comp.EggWeakness = TimeSpan.FromSeconds(3);
            System.LayEgg(Horror);
            System.LeaveHost(Horror);
            Assert.That(CanThrow(), Is.False);
            Assert.That(SEntMan.System<ActionBlockerSystem>().CanSpeak(_host), Is.True, "The host can't call for help");

            var query = SEntMan.EntityQueryEnumerator<HorrorEggComponent>();
            Assert.That(query.MoveNext(out egg, out _), Is.True);
            SEntMan.System<SharedCombatModeSystem>().SetInCombatMode(_host, true);
        });

        await RunSeconds(1);
        await Server.WaitAssertion(() => Assert.That(Swing(), Is.True, "The host can't even swing"));
        await RunTicksSync(5);
        await Server.WaitAssertion(() => Assert.That(SEntMan.EntityExists(egg), Is.True, "The host crushed its own egg"));

        await RunSeconds((float) Comp.EggWeakness.TotalSeconds);
        await Server.WaitAssertion(() =>
        {
            Assert.That(CanThrow(), Is.True, "The weakness never ends");
            Assert.That(Swing(), Is.True);
        });

        await RunTicksSync(5);
        await Server.WaitAssertion(() => Assert.That(SEntMan.EntityExists(egg), Is.False, "The host still misses"));
    }

    [Test]
    public async Task BroodHasALimit()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Assert.That(System.TakeControl(Horror), Is.True);
            Comp.Chemicals = Comp.MaxChemicals;
            for (var i = 1; i < Comp.BroodLimit; i++)
                Spawn(i % 2 == 0 ? "MobEldritchHorror" : "HorrorEgg", 6);

            Assert.That(Use(_host, "ActionHorrorLayEgg"), Is.False);
        });
    }

    [Test]
    public async Task DiesWithTheHost()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Assert.That(System.TakeControl(Horror), Is.True);
            SEntMan.System<MobStateSystem>().ChangeMobState(_host, MobState.Critical);
            Assert.That((Comp.Controlling, Comp.Host), Is.EqualTo((false, (EntityUid?) _host)));
            Assert.That(Alive(_horror), Is.True);

            SEntMan.System<MobStateSystem>().ChangeMobState(_host, MobState.Dead);
            Assert.That(Comp.Host, Is.Null);
            Assert.That(Alive(_horror), Is.False, "It outlived its host");
        });
    }

    [Test]
    public async Task DoesntSleepInAPod()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var pod = Spawn("CryogenicSleepUnit", 5);
            var containers = SEntMan.System<SharedContainerSystem>();
            var slot = containers.GetContainer(pod, SComp<CryostorageComponent>(pod).ContainerId);
            Assert.That(containers.Insert(_host, slot, force: true), Is.True);

            Assert.That(Comp.Host, Is.Null, "It went to sleep with its host");
            Assert.That(containers.IsEntityInContainer(_horror), Is.False, "It is stuck in the pod");
            Assert.That(Alive(_horror), Is.True);
        });
    }

    [Test]
    public async Task SurgeonPullsItOutHelpless()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Assert.That(LimbTargetMap.TryGetOrganByCategory(SEntMan, SComp<BodyComponent>(_host), "Head", out var head), Is.True);
            var surgery = Spawn("SurgeryRemoveEldritchHorror", 0);

            bool Listed()
            {
                var ev = new SurgeryValidEvent(_host, head, Category: "Head");
                SEntMan.EventBus.RaiseLocalEvent(surgery, ref ev);
                return !ev.Cancelled;
            }

            Assert.That(Listed(), Is.False, "The surgery menu gives it away before the first cut");
            SEntMan.EnsureComponent<IncisionOpenComponent>(head);
            SEntMan.EnsureComponent<IncisionClampedComponent>(head);
            SEntMan.EnsureComponent<SkinRetractedComponent>(head);
            SEntMan.EnsureComponent<BonesSawedComponent>(head);
            SEntMan.EnsureComponent<InternalBleedersClampedComponent>(head);
            Assert.That(Listed(), Is.True);

            MoveTo(_other, 2);
            SEntMan.System<StandingStateSystem>().Down(_host, force: true);
            Assert.That(SEntMan.System<SharedHandsSystem>().TryForcePickupAnyHand(_other, Spawn("Hemostat", 2)), Is.True);
            Assert.That(SEntMan.System<SharedSurgerySystem>()
                .TryDoSurgeryStep(_host, head, _other, "SurgeryRemoveEldritchHorror", "SurgeryStepRemoveEldritchHorror", out var error), Is.True, $"{error}");
        });

        for (var i = 0; i < 20 && Comp.Host != null; i++)
            await RunSeconds(1);

        await Server.WaitAssertion(() =>
        {
            Assert.That(Comp.Host, Is.Null);
            Assert.That(Alive(_horror), Is.True);
            Assert.That(SEntMan.HasComponent<StunnedComponent>(_horror), Is.True, "It can jump at the surgeon");
        });
    }

    [Test]
    public async Task OnlyTheBroodHearsTheBrood()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var child = Spawn("MobEldritchHorror", 6);
            foreach (var uid in new[] { _horror, _host, _other, child })
                SEntMan.EnsureComponent<TestListenerComponent>(uid);

            var radio = SEntMan.System<RadioListenerSystem>();
            var aloud = Listen(_horror);

            Say(_horror, "Słyszysz mnie?");
            Assert.That(aloud(), Is.Empty, "It spoke out loud in a head");
            Assert.That(radio.Count(child), Is.Zero);

            Say(_horror, ":p Gdzie jesteś?");
            Assert.That((radio.Count(child), radio.Count(_other)), Is.EqualTo((1, 0)));

            Assert.That(System.TakeControl(Horror), Is.True);
            Say(child, ":p Tutaj.");
            Assert.That(radio.Count(_host), Is.EqualTo(1), "It can't hear the brood in a body it moves");
            Say(_host, ":p Zaraz będę.");
            Assert.That(radio.Count(child), Is.EqualTo(3));

            Comp.ControlEnd = SGameTiming.CurTime;
        });

        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Comp.Controlling, Is.False);
            Assert.That(SEntMan.HasComponent<ActiveRadioComponent>(_host), Is.False, "The host still hears the brood");
        });
    }

    [Test]
    public async Task EveryHorrorWantsABrood()
    {
        await Setup(false);
        await Server.WaitAssertion(() =>
        {
            var mind = MindOf(_horror)!.Value;
            var comp = SComp<MindComponent>(mind);
            var goal = comp.Objectives.Single(SEntMan.HasComponent<HorrorBroodConditionComponent>);
            Assert.That(comp.Objectives, Has.Count.EqualTo(2));

            var required = SComp<HorrorBroodConditionComponent>(goal).Required;
            Assert.That(required, Is.LessThanOrEqualTo(Comp.BroodLimit), "The limit doesn't let them do it");

            float? Progress() => SEntMan.System<SharedObjectivesSystem>().GetProgress(goal, (mind, comp));
            Assert.That(Progress(), Is.EqualTo(1f / required).Within(0.01f));
            for (var i = 1; i < required; i++)
                Spawn("MobEldritchHorror", 6);

            Assert.That(Progress(), Is.EqualTo(1f));
        });
    }
}
