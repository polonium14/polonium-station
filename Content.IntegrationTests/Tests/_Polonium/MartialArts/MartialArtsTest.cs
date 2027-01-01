#nullable enable
#pragma warning disable RA0002
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._Polonium.MartialArts;
using Content.Server.Gravity;
using Content.Shared._Polonium.Body;
using Content.Shared._Polonium.Grab;
using Content.Shared._Polonium.MartialArts;
using Content.Shared._Polonium.Weapons.Ranged;
using Content.Shared._Shitmed.Targeting;
using Content.Shared.Changeling.Components;
using Content.Shared.CombatMode;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Implants;
using Content.Shared.Implants.Components;
using Content.Shared.Interaction.Events;
using Content.Shared.Inventory;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Speech;
using Content.Shared.Standing;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Hitscan.Events;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.MartialArts;

/// <summary>
/// Grabs, the combos of every style and how the styles are learned.
/// </summary>
[TestOf(typeof(MartialArtsSystem))]
public sealed class MartialArtsTest : GameTest
{
    public override PoolSettings PoolSettings => new() { Dirty = true };

    private EntityUid _user;
    private EntityUid _target;
    private EntityCoordinates _origin;

    private PullingSystem Pulling => SEntMan.System<PullingSystem>();
    private StandingStateSystem Standing => SEntMan.System<StandingStateSystem>();
    private SharedHandsSystem Hands => SEntMan.System<SharedHandsSystem>();
    private InventorySystem Inventory => SEntMan.System<InventorySystem>();
    private SharedStunSystem Stun => SEntMan.System<SharedStunSystem>();
    private StatusEffectsSystem Status => SEntMan.System<StatusEffectsSystem>();
    private MobStateSystem MobState => SEntMan.System<MobStateSystem>();

    private async Task Setup(string user = "MobHuman", string target = "MobHuman")
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitPost(() =>
        {
            var maps = SEntMan.System<SharedMapSystem>();
            for (var x = -8; x <= 8; x++)
            {
                for (var y = -2; y <= 2; y++)
                    maps.SetTile(map.Grid.Owner, map.Grid.Comp, new Vector2i(x, y), map.Tile.Tile);
            }

            // Nobody can fall over when weightless.
            SEntMan.System<GravitySystem>().EnableGravity(map.Grid.Owner);

            _origin = new EntityCoordinates(map.Grid.Owner, new Vector2(0.5f, 0.5f));
            _user = SEntMan.SpawnAtPosition(user, _origin);
            _target = SEntMan.SpawnAtPosition(target, _origin.Offset(new Vector2(0.8f, 0f)));
            SEntMan.System<SharedCombatModeSystem>().SetInCombatMode(_user, true);
        });
        await RunTicksSync(5);
    }

    private float Stamina => SEntMan.GetComponent<StaminaComponent>(_target).StaminaDamage;

    private float Damage => SEntMan.System<DamageableSystem>().GetTotalDamage(_target).Float();

    private GrabStage Stage => SEntMan.GetComponent<GrabbableComponent>(_target).Stage;

    private void Learn(ProtoId<MartialArtPrototype> style)
    {
        SEntMan.EnsureComponent<MartialArtsKnowledgeComponent>(_user).Style = style;
    }

    private void Attack(params ComboAttackType[] attacks)
    {
        foreach (var type in attacks)
        {
            var ev = new ComboAttackPerformedEvent(_target, _user, type);
            SEntMan.EventBus.RaiseLocalEvent(_user, ref ev);
        }
    }

    private void Grab(GrabStage stage)
    {
        Assert.That(Pulling.TryStartPull(_user, _target), "Could not start the pull");
        Assert.That(SEntMan.System<GrabSystem>().TrySetStage(_user, _target, stage), $"Could not grab to {stage}");
    }

    [Test]
    public async Task GrabStagesTest()
    {
        await Setup();

        await Server.WaitAssertion(() =>
        {
            Assert.That(Pulling.TogglePull(_target, _user));
            Assert.That(Stage, Is.EqualTo(GrabStage.Soft), "A pull in combat mode should be a grab");
        });

        for (var stage = GrabStage.Hard; stage <= GrabStage.Suffocate; stage++)
        {
            await RunSeconds(1.2f);
            await Server.WaitAssertion(() =>
            {
                Assert.That(Pulling.TogglePull(_target, _user));
                Assert.That(Stage, Is.EqualTo(stage));
            });
        }

        await Server.WaitAssertion(() =>
        {
            Assert.That(Hands.CountFreeHands(_user), Is.Zero, "Choking should take both hands");

            var breath = new BreathAttemptEvent();
            SEntMan.EventBus.RaiseLocalEvent(_target, ref breath);
            var speak = new SpeakAttemptEvent(_target);
            SEntMan.EventBus.RaiseLocalEvent(_target, speak);
            Assert.That(breath.Cancelled && speak.Cancelled, "The choked can neither breathe nor speak");

            // Loosening the grab frees a hand and does not end the pull.
            Assert.That(SEntMan.System<GrabSystem>().TrySetStage(_user, _target, GrabStage.Hard));
        });

        await RunTicksSync(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Hands.CountFreeHands(_user), Is.EqualTo(1));
            Assert.That(Pulling.GetPulling(_user), Is.EqualTo(_target));

            Assert.That(Pulling.TryStopPull(_target, SEntMan.GetComponent<PullableComponent>(_target), _user));
            Assert.That(Stage, Is.EqualTo(GrabStage.No));
        });

        await RunTicksSync(2);
        await Server.WaitAssertion(() => Assert.That(Hands.CountFreeHands(_user), Is.EqualTo(2)));
    }

    /// <summary>
    /// Choking takes both hands, so letting go with one of them lets go of the target.
    /// </summary>
    [Test]
    public async Task DropHoldingHandTest()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Grab(GrabStage.Suffocate);
            Assert.That(Hands.TryDrop(_user, Hands.EnumerateHeld(_user).First()));
        });
        await RunTicksSync(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Pulling.GetPulling(_user), Is.Null);
            Assert.That(Stage, Is.EqualTo(GrabStage.No));
            Assert.That(Hands.CountFreeHands(_user), Is.EqualTo(2));
        });
    }

    [Test]
    public async Task PullWithoutCombatModeTest()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            SEntMan.System<SharedCombatModeSystem>().SetInCombatMode(_user, false);
            Assert.That(Pulling.TogglePull(_target, _user));
            Assert.That(Stage, Is.EqualTo(GrabStage.No));
            Assert.That(Pulling.TogglePull(_target, _user));
            Assert.That(Pulling.GetPulling(_user), Is.Null, "Pulling again should let go");
        });
    }

    [Test]
    public async Task StunnedPullerCannotTightenTest()
    {
        await Setup();
        await Server.WaitAssertion(() => Grab(GrabStage.Soft));
        await RunSeconds(1.2f);
        await Server.WaitAssertion(() =>
        {
            SEntMan.EnsureComponent<StunnedComponent>(_user);
            Pulling.TogglePull(_target, _user);
            Assert.That(Stage, Is.LessThanOrEqualTo(GrabStage.Soft));
        });
    }

    /// <summary>
    /// Reptilians pull without hands, so the end of a grab must not end the pull.
    /// </summary>
    [Test]
    public async Task HandlessPullerLoosensTest()
    {
        await Setup("MobReptilian");
        await Server.WaitAssertion(() =>
        {
            Grab(GrabStage.Soft);
            Assert.That(SEntMan.System<GrabSystem>().TrySetStage(_user, _target, GrabStage.No));
        });
        await RunTicksSync(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Pulling.GetPulling(_user), Is.EqualTo(_target));
            Assert.That(Hands.CountFreeHands(_user), Is.EqualTo(2));
        });
    }

    /// <summary>
    /// Only a firm grab pins to the ground.
    /// </summary>
    [TestCase(GrabStage.Soft, false)]
    [TestCase(GrabStage.Hard, true)]
    public async Task StandUpWhileGrabbedTest(GrabStage stage, bool pinned)
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Grab(stage);
            Assert.That(Stun.TryKnockdown(_target, TimeSpan.FromSeconds(1)));
        });
        await RunSeconds(6);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Stage, Is.EqualTo(stage));
            Assert.That(Standing.IsDown(_target), Is.EqualTo(pinned));
        });
    }

    /// <summary>
    /// A hostile mob that cannot break free bites whoever holds it.
    /// </summary>
    [Test]
    public async Task GrabbedMobFightsBackTest()
    {
        await Setup(target: "MobCarp");
        await Server.WaitAssertion(() =>
        {
            var chances = SEntMan.GetComponent<GrabIntentComponent>(_user).EscapeChances;
            foreach (var stage in chances.Keys.ToList())
                chances[stage] = 0f;

            Grab(GrabStage.Hard);
        });

        float GetBites()
        {
            var damage = SEntMan.System<DamageableSystem>().GetAllDamage(_user).DamageDict;
            return (damage.GetValueOrDefault("Slash") + damage.GetValueOrDefault("Piercing")).Float();
        }

        // The attack planned before the grab does not count.
        await RunSeconds(3);
        var before = 0f;
        await Server.WaitPost(() => before = GetBites());

        var bites = 0f;
        for (var i = 0; i < 30 && bites <= 0f && Pulling.GetPulling(_user) == _target; i++)
        {
            await RunSeconds(0.2f);
            await Server.WaitPost(() => bites = GetBites() - before);
        }

        Assert.That(bites, Is.GreaterThan(0f), "The carp should bite");
        Assert.That(Pulling.GetPulling(_user), Is.EqualTo(_target), "The carp should bite while it is held");
    }

    [Test]
    public async Task EscapeTest()
    {
        await Setup();
        await Server.WaitAssertion(() => Grab(GrabStage.Hard));

        for (var i = 0; i < 40 && Pulling.GetPulling(_user) != null; i++)
        {
            await Server.WaitPost(() =>
                Pulling.TryStopPull(_target, SEntMan.GetComponent<PullableComponent>(_target), _target));
            await RunSeconds(2.1f);
        }

        Assert.That(Pulling.GetPulling(_user), Is.Null, "Nobody should be held forever");
    }

    /// <summary>
    /// A failed escape does not hinder the escape from the next grab.
    /// </summary>
    [Test]
    public async Task EscapeCooldownEndsWithGrabTest()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var grabs = SEntMan.System<GrabSystem>();
            Grab(GrabStage.Hard);
            SEntMan.GetComponent<GrabbableComponent>(_target).NextEscapeAttempt = TimeSpan.MaxValue;
            Assert.That(grabs.CanTryEscape(_target), Is.False);

            // The cooldown also ends when the grab was loosened to a pull first.
            Assert.That(grabs.TrySetStage(_user, _target, GrabStage.No));
            Assert.That(Pulling.TryStopPull(_target, SEntMan.GetComponent<PullableComponent>(_target), _user));
            Grab(GrabStage.Soft);
            Assert.That(grabs.CanTryEscape(_target));
        });
    }

    /// <summary>
    /// Shoving the holder does not skip the roll to break free, but anybody else can still end the grab with a shove.
    /// </summary>
    [Test]
    public async Task ShoveDoesNotSkipEscapeTest()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Grab(GrabStage.Suffocate);
            SEntMan.GetComponent<GrabIntentComponent>(_user).EscapeChances[GrabStage.Suffocate] = 0f;

            var shove = new DisarmedEvent(_user, _target, 0f);
            SEntMan.EventBus.RaiseLocalEvent(_user, ref shove);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(Pulling.GetPulling(_user), Is.EqualTo(_target));
                Assert.That(Stage, Is.EqualTo(GrabStage.Suffocate));
                Assert.That(SEntMan.HasComponent<ThrownItemComponent>(_target), Is.False);
            }

            var friend = SEntMan.SpawnAtPosition("MobHuman", _origin);
            shove = new DisarmedEvent(_user, friend, 0f);
            SEntMan.EventBus.RaiseLocalEvent(_user, ref shove);
            Assert.That(Pulling.GetPulling(_user), Is.Null);
        });
    }

    [Test]
    public async Task ThrowGrabbedTest()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Grab(GrabStage.Hard);
            var hand = Hands.EnumerateHeld(_user).First();
            var ev = new BeforeThrowEvent(hand, new Vector2(4f, 0f), 10f, _user);
            SEntMan.EventBus.RaiseLocalEvent(_user, ref ev);
            Assert.That(ev.Cancelled, "The target should be thrown, not the virtual item");
            Assert.That(Pulling.GetPulling(_user), Is.Null);
            Assert.That(SEntMan.HasComponent<ThrownItemComponent>(_target));
        });

        await RunSeconds(3);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<GrabThrownComponent>(_target), Is.False);
            Assert.That(Damage, Is.GreaterThan(0f), "Landing should hurt");
        });
    }

    [TestCase(ComboAttackType.Disarm, ComboAttackType.Disarm, ComboAttackType.Harm, 120f, 10f, false)]
    [TestCase(ComboAttackType.Disarm, ComboAttackType.Grab, null, 90f, 0f, false)]
    [TestCase(ComboAttackType.Grab, ComboAttackType.Grab, null, 30f, 0f, true)]
    [TestCase(ComboAttackType.Harm, ComboAttackType.Harm, null, 25f, 0f, true)]
    [TestCase(ComboAttackType.Grab, ComboAttackType.Harm, null, 0f, 10f, true)]
    public async Task CqcComboTest(ComboAttackType a, ComboAttackType b, ComboAttackType? c, float stamina, float damage, bool down)
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Learn("CloseQuartersCombat");
            Attack(c == null ? new[] { a, b } : new[] { a, b, c.Value });
            using (Assert.EnterMultipleScope())
            {
                Assert.That(Stamina, Is.GreaterThanOrEqualTo(Math.Min(stamina, 100f)));
                Assert.That(Damage, Is.GreaterThanOrEqualTo(damage * 0.9f));
                Assert.That(Standing.IsDown(_target), Is.EqualTo(down || Stamina >= 100f));
                Assert.That(SEntMan.GetComponent<MartialArtsKnowledgeComponent>(_user).LastAttacks, Is.Empty);
            }
        });
    }

    /// <summary>
    /// Moves that need no grab cannot end the grab of somebody else.
    /// </summary>
    [TestCase("CloseQuartersCombat", ComboAttackType.Harm, ComboAttackType.Harm)]
    [TestCase("SleepingCarp", ComboAttackType.Harm, ComboAttackType.Disarm)]
    public async Task ThrowingMoveKeepsForeignGrabTest(string style, params ComboAttackType[] attacks)
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var holder = SEntMan.SpawnAtPosition("MobHuman", _origin.Offset(new Vector2(1.6f, 0f)));
            Assert.That(Pulling.TryStartPull(holder, _target));
            Assert.That(SEntMan.System<GrabSystem>().TrySetStage(holder, _target, GrabStage.Hard));

            Learn(style);
            Attack(attacks);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(Pulling.GetPuller(_target), Is.EqualTo(holder));
                Assert.That(Stage, Is.EqualTo(GrabStage.Hard));
                Assert.That(SEntMan.HasComponent<ThrownItemComponent>(_target), Is.False);
            }

            // The same move works once nobody else holds the target.
            Assert.That(Pulling.TryStopPull(_target, SEntMan.GetComponent<PullableComponent>(_target), holder));
            SEntMan.GetComponent<MartialArtsKnowledgeComponent>(_user).LastAttacks.Clear();
            Attack(attacks);
            Assert.That(SEntMan.HasComponent<ThrownItemComponent>(_target));
        });
    }

    [Test]
    public async Task CqcTalentsTest()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Learn("CloseQuartersCombat");

            Stun.TryKnockdown(_user, TimeSpan.FromSeconds(20));
            Attack(ComboAttackType.Harm);
            Assert.That(Standing.IsDown(_target), "The leg sweep should knock down");
            Assert.That(Standing.IsDown(_user), Is.False, "The leg sweep should get the attacker up");

            Grab(GrabStage.Suffocate);
            SEntMan.System<SharedStaminaSystem>().TakeStaminaDamage(_target, 200f);
            SEntMan.EnsureComponent<TargetingComponent>(_user).Target = TargetBodyPart.Head;

            // Chefs cannot do it until they read the manual, not even in the kitchen.
            var knowledge = SEntMan.GetComponent<MartialArtsKnowledgeComponent>(_user);
            SEntMan.SpawnAtPosition("SpawnPointChef", _origin);
            knowledge.KitchenBound = true;
            Attack(ComboAttackType.Harm);
            Assert.That(MobState.IsDead(_target), Is.False, "A chef should not snap necks");

            knowledge.KitchenBound = false;
            knowledge.LastAttacks.Clear();
            Attack(ComboAttackType.Harm);
            Assert.That(MobState.IsDead(_target), "A snapped neck should kill");
        });
    }

    [Test]
    public async Task CqcPressureStealsTest([Values] bool exhausts)
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Learn("CloseQuartersCombat");
            var item = SEntMan.SpawnAtPosition("Crowbar", _origin);
            Assert.That(Hands.TryPickupAnyHand(_target, item));
            if (exhausts)
                Attack(ComboAttackType.Disarm);
            Attack(ComboAttackType.Disarm, ComboAttackType.Grab);
            Assert.That(SEntMan.GetComponent<StaminaComponent>(_target).Critical, Is.EqualTo(exhausts));
            Assert.That(Hands.IsHolding(_user, item));
        });
    }

    [Test]
    public async Task ChefKitchenTest()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Learn("CloseQuartersCombat");
            SEntMan.GetComponent<MartialArtsKnowledgeComponent>(_user).KitchenBound = true;

            Attack(ComboAttackType.Grab, ComboAttackType.Harm);
            Assert.That(Standing.IsDown(_target), Is.False, "There is no kitchen here");

            SEntMan.SpawnAtPosition("SpawnPointChef", _origin);
            Attack(ComboAttackType.Grab, ComboAttackType.Harm);
            Assert.That(Standing.IsDown(_target), "The style should work in the kitchen");

            // Changelings cannot learn any style, so the manual does not lift the restriction for them.
            var manual = SEntMan.SpawnAtPosition("CQCManual", _origin);
            SEntMan.AddComponent<ChangelingIdentityComponent>(_user);
            SEntMan.EventBus.RaiseLocalEvent(manual, new UseInHandEvent(_user));
            Assert.That(SEntMan.GetComponent<MartialArtsKnowledgeComponent>(_user).KitchenBound);
            SEntMan.RemoveComponent<ChangelingIdentityComponent>(_user);

            // The manual lifts the restriction.
            SEntMan.EventBus.RaiseLocalEvent(manual, new UseInHandEvent(_user));
            Assert.That(SEntMan.GetComponent<MartialArtsKnowledgeComponent>(_user).KitchenBound, Is.False);
        });
    }

    [Test]
    public async Task JudoTest()
    {
        await Setup();
        EntityUid belt = default;
        await Server.WaitAssertion(() =>
        {
            belt = SEntMan.SpawnAtPosition("ClothingBeltCorporateJudo", _origin);
            Assert.That(Inventory.TryEquip(_user, belt, "belt", force: true));
            Assert.That(SEntMan.GetComponent<MartialArtsKnowledgeComponent>(_user).Style.Id, Is.EqualTo("CorporateJudo"));

            Attack(ComboAttackType.Disarm, ComboAttackType.Harm);
            Assert.That(Status.HasStatusEffect(_target, "StatusEffectBlindness"), "Eye poke");

            Attack(ComboAttackType.Disarm, ComboAttackType.Grab);
            Assert.That(Status.HasStatusEffect(_target, "MartialArtsSlowdownStatusEffect"), "Discombobulate");

            Attack(ComboAttackType.Grab, ComboAttackType.Disarm);
            Assert.That(Standing.IsDown(_target), "Judo throw");

            Grab(GrabStage.Soft);
            Attack(ComboAttackType.Disarm, ComboAttackType.Disarm, ComboAttackType.Grab);
            Assert.That(SEntMan.HasComponent<ArmbarredComponent>(_target), "Armbar");
            Assert.That(Stage, Is.EqualTo(GrabStage.Suffocate));

            Attack(ComboAttackType.Grab, ComboAttackType.Disarm, ComboAttackType.Harm);
            Assert.That(Pulling.GetPulling(_user), Is.Null, "Wheel throw");
            Assert.That(SEntMan.GetComponent<StaminaComponent>(_target).Critical, "Wheel throw");
        });

        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<ArmbarredComponent>(_target), Is.False);

            var baton = SEntMan.SpawnAtPosition("Stunbaton", _origin);
            var ev = new AttemptMeleeEvent(_user);
            SEntMan.EventBus.RaiseLocalEvent(baton, ref ev);
            Assert.That(ev.Cancelled, "Judo should reject stun batons");

            Assert.That(Inventory.TryUnequip(_user, "belt", force: true));
            Assert.That(SEntMan.HasComponent<MartialArtsKnowledgeComponent>(_user), Is.False);
        });
    }

    [Test]
    public async Task SleepingCarpTest()
    {
        await Setup();
        EntityUid scroll = default;
        await Server.WaitPost(() => scroll = SEntMan.SpawnAtPosition("SleepingCarpScroll", _origin));

        for (var i = 0; i < 3; i++)
        {
            await Server.WaitAssertion(() =>
            {
                Assert.That(SEntMan.HasComponent<MartialArtsKnowledgeComponent>(_user), Is.False);
                SEntMan.EventBus.RaiseLocalEvent(scroll, new UseInHandEvent(_user));
                // Reading again right away teaches nothing.
                if (i < 2)
                {
                    SEntMan.EventBus.RaiseLocalEvent(scroll, new UseInHandEvent(_user));
                    Assert.That(SEntMan.GetComponent<MartialArtManualComponent>(scroll).LessonsTaken, Is.EqualTo(i + 1));
                    SEntMan.GetComponent<MartialArtManualComponent>(scroll).NextLesson = TimeSpan.Zero;
                }
            });
        }

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.GetComponent<MartialArtsKnowledgeComponent>(_user).Style.Id, Is.EqualTo("SleepingCarp"));
            Assert.That(SEntMan.HasComponent<ShotDodgeComponent>(_user));

            Attack(ComboAttackType.Harm, ComboAttackType.Harm);
            var first = Damage;
            Assert.That(first, Is.GreaterThan(15f), "Gnashing teeth");
            Attack(ComboAttackType.Harm, ComboAttackType.Harm);
            Assert.That(Damage - first, Is.GreaterThan(first), "Every next bite should be stronger");

            Attack(ComboAttackType.Harm, ComboAttackType.Disarm);
            Assert.That(SEntMan.HasComponent<ThrownItemComponent>(_target), "Crashing waves");
        });

        await RunSeconds(4);
        await Server.WaitAssertion(() =>
        {
            Attack(ComboAttackType.Harm, ComboAttackType.Grab);
            Assert.That(Stamina, Is.GreaterThanOrEqualTo(40f), "Knee haul");
        });
    }

    [Test]
    public async Task KravMagaTest()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var gloves = SEntMan.SpawnAtPosition("ClothingHandsGlovesKravMaga", _origin);
            Assert.That(Inventory.TryEquip(_user, gloves, "gloves", force: true));
            var krav = SEntMan.GetComponent<KravMagaComponent>(_user);
            Assert.That(krav.Actions, Has.Count.EqualTo(3));

            foreach (var action in krav.Actions)
            {
                krav.ReadiedMove = action;
                var hit = new MeleeHitEvent([_target], _user, _user, new(), null);
                SEntMan.EventBus.RaiseLocalEvent(_user, hit);
                Assert.That(krav.ReadiedMove, Is.Null, "A hit should use the move up");
            }

            var breath = new BreathAttemptEvent();
            SEntMan.EventBus.RaiseLocalEvent(_target, ref breath);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(Standing.IsDown(_target), "Leg sweep");
                Assert.That(Status.HasStatusEffect(_target, "StatusEffectMuted"), "Neck chop");
                Assert.That(breath.Cancelled, "Lung punch");
                Assert.That(Stamina, Is.GreaterThanOrEqualTo(40f), "Lung punch");
            }

            Assert.That(Inventory.TryUnequip(_user, "gloves", force: true));
            Assert.That(SEntMan.HasComponent<KravMagaComponent>(_user), Is.False);
        });
    }

    [Test]
    public async Task KravMagaImplantTest()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var implants = SEntMan.System<SharedSubdermalImplantSystem>();
            var implanters = SEntMan.System<SharedImplanterSystem>();
            var implanter = SEntMan.SpawnAtPosition("KravMagaImplanter", _origin);
            var comp = SEntMan.GetComponent<ImplanterComponent>(implanter);

            Assert.That(implanters.CanImplant(_user, _user, (implanter, comp), out _, out _));
            var implant = implants.AddImplant(_user, "KravMagaImplant");
            Assert.That(implant, Is.Not.Null);
            Assert.That(SEntMan.GetComponent<KravMagaComponent>(_user).Actions, Has.Count.EqualTo(3));
            Assert.That(implanters.CanImplant(_user, _user, (implanter, comp), out _, out _), Is.False);

            // Taking the gloves off does not take the implant's moves away.
            var gloves = SEntMan.SpawnAtPosition("ClothingHandsGlovesKravMaga", _origin);
            Assert.That(Inventory.TryEquip(_user, gloves, "gloves", force: true));
            Assert.That(Inventory.TryUnequip(_user, "gloves", force: true));
            Assert.That(SEntMan.HasComponent<KravMagaComponent>(_user));

            // Removing the implant does not take the gloves' moves away.
            Assert.That(Inventory.TryEquip(_user, gloves, "gloves", force: true));
            implants.ForceRemove(_user, implant!.Value);
            Assert.That(SEntMan.GetComponent<KravMagaComponent>(_user).Actions, Has.Count.EqualTo(3));

            Assert.That(Inventory.TryUnequip(_user, "gloves", force: true));
            Assert.That(SEntMan.HasComponent<KravMagaComponent>(_user), Is.False);

            // Nobody can know two styles.
            Learn("CloseQuartersCombat");
            Assert.That(implanters.CanImplant(_user, _user, (implanter, comp), out _, out _), Is.False);
        });
    }

    /// <summary>
    /// An implant forced on a wearer of the judo belt starts to work after the belt is taken off.
    /// </summary>
    [Test]
    public async Task ForcedKravMagaImplantWorksAfterJudoTest()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var belt = SEntMan.SpawnAtPosition("ClothingBeltCorporateJudo", _origin);
            Assert.That(Inventory.TryEquip(_user, belt, "belt", force: true));

            var implants = SEntMan.System<SharedSubdermalImplantSystem>();
            var implant = implants.AddImplant(_user, "KravMagaImplant");
            Assert.That(implant, Is.Not.Null);
            Assert.That(SEntMan.HasComponent<KravMagaComponent>(_user), Is.False, "Nobody can know two styles");

            Assert.That(Inventory.TryUnequip(_user, "belt", force: true));
            Assert.That(SEntMan.GetComponent<KravMagaComponent>(_user).Actions, Has.Count.EqualTo(3));

            implants.ForceRemove(_user, implant!.Value);
            Assert.That(SEntMan.HasComponent<KravMagaComponent>(_user), Is.False);
        });
    }

    /// <summary>
    /// Worn clothing refused because of another style starts to work once that style is gone.
    /// </summary>
    [Test]
    public async Task WornStylesReplaceEachOtherTest()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var belt = SEntMan.SpawnAtPosition("ClothingBeltCorporateJudo", _origin);
            var gloves = SEntMan.SpawnAtPosition("ClothingHandsGlovesKravMaga", _origin);
            Assert.That(Inventory.TryEquip(_user, belt, "belt", force: true));
            Assert.That(Inventory.TryEquip(_user, gloves, "gloves", force: true));
            Assert.That(SEntMan.HasComponent<KravMagaComponent>(_user), Is.False);

            Assert.That(Inventory.TryUnequip(_user, "belt", force: true));
            Assert.That(SEntMan.GetComponent<KravMagaComponent>(_user).Actions, Has.Count.EqualTo(3));

            Assert.That(Inventory.TryEquip(_user, belt, "belt", force: true));
            Assert.That(SEntMan.HasComponent<MartialArtsKnowledgeComponent>(_user), Is.False);

            Assert.That(Inventory.TryUnequip(_user, "gloves", force: true));
            Assert.That(SEntMan.HasComponent<KravMagaComponent>(_user), Is.False);
            Assert.That(SEntMan.GetComponent<MartialArtsKnowledgeComponent>(_user).Style.Id, Is.EqualTo("CorporateJudo"));
        });
    }

    /// <summary>
    /// A master of the carp dodges bullets, everybody else is hit by them.
    /// </summary>
    [Test]
    public async Task DodgeTest([Values] bool dodges)
    {
        await Setup();
        await Server.WaitPost(() =>
        {
            if (dodges)
                SEntMan.EnsureComponent<ShotDodgeComponent>(_target);

            var gun = SEntMan.System<SharedGunSystem>();
            for (var i = 0; i < 3; i++)
            {
                var bullet = SEntMan.SpawnAtPosition("BulletPistol", _origin);
                gun.ShootProjectile(bullet, Vector2.UnitX, Vector2.Zero, null, _user);
            }
        });

        await RunSeconds(1);
        await Server.WaitAssertion(() =>
        {
            var damage = SEntMan.System<DamageableSystem>().GetAllDamage(_target).DamageDict;
            Assert.That(damage.GetValueOrDefault("Piercing") > 0, Is.Not.EqualTo(dodges));

            // The client of the shooter cannot claim that it hit.
            var claimed = new PredictedHitAttemptEvent(SEntMan.SpawnAtPosition("BulletPistol", _origin));
            SEntMan.EventBus.RaiseLocalEvent(_target, ref claimed);
            Assert.That(claimed.Cancelled, Is.EqualTo(dodges));
        });
    }

    /// <summary>
    /// A laser flies past any number of masters of the carp, even in the same place, and hits whoever is behind them.
    /// </summary>
    [Test]
    public async Task DodgeLaserTest()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var masters = new List<EntityUid> { _target };
            foreach (var x in new[] { 0.8f, 2f, 3f, 4f })
                masters.Add(SEntMan.SpawnAtPosition("MobHuman", _origin.Offset(new Vector2(x, 0f))));
            foreach (var master in masters)
                SEntMan.EnsureComponent<ShotDodgeComponent>(master);
            var bystander = SEntMan.SpawnAtPosition("MobHuman", _origin.Offset(new Vector2(6f, 0f)));

            var laser = SEntMan.SpawnAtPosition("RedLaser", _origin);
            var ev = new HitscanTraceEvent
            {
                FromCoordinates = _origin,
                ShotDirection = Vector2.UnitX,
                Gun = _user,
                Shooter = _user,
                Target = _target,
            };
            SEntMan.EventBus.RaiseLocalEvent(laser, ref ev);

            var damageable = SEntMan.System<DamageableSystem>();
            using (Assert.EnterMultipleScope())
            {
                foreach (var master in masters)
                    Assert.That(damageable.GetTotalDamage(master).Float(), Is.Zero);
                Assert.That(damageable.GetTotalDamage(bystander).Float(), Is.GreaterThan(0f));
            }
        });
    }

    [Test]
    public async Task CarpRefusesGunsTest()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var gun = SEntMan.SpawnAtPosition("WeaponPistolViper", _origin);
            var ev = new ShotAttemptedEvent { User = _user, Used = (gun, SEntMan.GetComponent<GunComponent>(gun)) };
            SEntMan.EventBus.RaiseLocalEvent(_user, ref ev);
            Assert.That(ev.Cancelled, Is.False);

            Learn("SleepingCarp");
            SEntMan.EventBus.RaiseLocalEvent(_user, ref ev);
            Assert.That(ev.Cancelled);
        });
    }

    /// <summary>
    /// The real attacks reach the combos, and only the unarmed ones.
    /// </summary>
    [Test]
    public async Task RealAttacksTest()
    {
        await Setup();
        var melee = SEntMan.System<SharedMeleeWeaponSystem>();
        await Server.WaitPost(() => Learn("CloseQuartersCombat"));

        await Server.WaitAssertion(() =>
        {
            Assert.That(melee.AttemptLightAttack(_user, _user, SEntMan.GetComponent<MeleeWeaponComponent>(_user), _target));
            Assert.That(SEntMan.GetComponent<MartialArtsKnowledgeComponent>(_user).LastAttacks,
                Is.EqualTo(new[] { ComboAttackType.Harm }));
        });

        await RunSeconds(1.5f);
        await Server.WaitAssertion(() =>
        {
            melee.AttemptDisarmAttack(_user, _user, SEntMan.GetComponent<MeleeWeaponComponent>(_user), _target);
            Assert.That(SEntMan.GetComponent<MartialArtsKnowledgeComponent>(_user).LastAttacks,
                Is.EqualTo(new[] { ComboAttackType.Harm, ComboAttackType.Disarm }));
            Assert.That(Stamina, Is.GreaterThanOrEqualTo(20f), "CQC disarms should cost stamina");
        });
    }
}
