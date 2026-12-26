#nullable enable
#pragma warning disable RA0002
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Server._Polonium.Voidwalker;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Station.Systems;
using Content.Shared._Polonium.Voidwalker.Components;
using Content.Shared._Shitmed.Medical.Surgery;
using Content.Shared.Atmos;
using Content.Shared.Bed.Sleep;
using Content.Shared.Charges.Systems;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.CombatMode.Pacification;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Electrocution;
using Content.Shared.Eye;
using Content.Shared.Fluids;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Station.Components;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stealth.Components;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Melee.Events;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Physics.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests._Polonium.Voidwalker;

[TestOf(typeof(VoidwalkerSystem))]
public sealed class VoidwalkerTest : PeopleTestBase
{
    private static readonly ProtoId<DamageTypePrototype> Blunt = "Blunt";

    /// <summary>
    /// The row of floor ends at 8, so this is open space.
    /// </summary>
    private const float Space = 12;

    private ICommonSession[] _sessions = default!;
    private EntityUid _walker;
    private EntityUid _victim;

    private VoidwalkerComponent Comp => SComp<VoidwalkerComponent>(_walker);
    private TimeSpan Now => Server.Resolve<IGameTiming>().CurTime;
    private MapId StationMap => SComp<TransformComponent>(Grid).MapID;

    private async Task Setup(float walker = Space, float victim = Space)
    {
        _sessions = await SetupRow(8, 2);
        await Server.WaitPost(() =>
        {
            _victim = Human(victim, "Victim Victimowski", _sessions[0]);
            _walker = Spawn("MobVoidwalker", walker);
            GiveMind(_walker, "walker", _sessions[1]);
        });
        await RunTicksSync(5);
    }

    private EntityUid Spawn(EntProtoId id, float x)
    {
        return SSpawnAtPosition(id, Tile(x));
    }

    private void Hurt(EntityUid uid, float amount)
    {
        var damage = new DamageSpecifier(SProtoMan.Index(Blunt), amount);
        SEntMan.System<DamageableSystem>().TryChangeDamage(uid, damage, true);
    }

    private float Damage(EntityUid uid)
    {
        return SEntMan.System<DamageableSystem>().GetAllDamage(uid).GetTotal().Float();
    }

    private int Count<T>() where T : IComponent
    {
        var count = 0;
        var query = SEntMan.EntityQueryEnumerator<T>();
        while (query.MoveNext(out var uid, out _))
        {
            if (!SEntMan.IsQueuedForDeletion(uid))
                count++;
        }

        return count;
    }

    private Entity<VoidWispComponent> Wisp(EntityUid captive)
    {
        var wisp = SComp<VoidCaptiveComponent>(captive).Wisp;
        return (wisp, SComp<VoidWispComponent>(wisp));
    }

    /// <summary>
    /// Makes the row a station with air, so there is a safe place to come back to.
    /// </summary>
    private async Task MakeStation()
    {
        await Server.WaitPost(() =>
        {
            var station = SSpawn(null);
            SEntMan.AddComponent<StationDataComponent>(station);
            SEntMan.System<ServerStationSystem>().AddGridToStation(station, Grid);
            var air = new GasMixture(Atmospherics.CellVolume) { Temperature = Atmospherics.T20C };
            air.AdjustMoles(Gas.Oxygen, Atmospherics.OxygenMolesStandard);
            air.AdjustMoles(Gas.Nitrogen, Atmospherics.NitrogenMolesStandard);
            SEntMan.System<AtmosphereSystem>().SetMapAtmosphere(SComp<TransformComponent>(Grid).MapUid!.Value, false, air);
        });
    }

    private void AssertBack(EntityUid person)
    {
        Assert.Multiple(() =>
        {
            Assert.That(SEntMan.Deleted(person), Is.False);
            Assert.That(SComp<TransformComponent>(person).MapID, Is.EqualTo(StationMap), "The victim is not on the station's map");
            Assert.That(SEntMan.System<SharedContainerSystem>().IsEntityInContainer(person), Is.False);
            Assert.That(SEntMan.HasComponent<VoidCaptiveComponent>(person), Is.False);
            Assert.That(SEntMan.HasComponent<RelayInputMoverComponent>(person), Is.False);
        });
    }

    #region Kidnapping

    [Test]
    public async Task KidnappingAndReturn()
    {
        await Setup();
        await MakeStation();
        await Server.WaitAssertion(() =>
        {
            Assert.That(Use(_walker, "ActionVoidwalkerKidnap", _victim), Is.False, "Took a conscious person");
            Hurt(_victim, 120);
            Assert.That(SEntMan.System<MobStateSystem>().IsCritical(_victim), Is.True);
            Assert.That(Use(_walker, "ActionVoidwalkerKidnap", _victim), Is.True);
        });
        await RunSeconds(7);

        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(SEntMan.HasComponent<VoidRealmComponent>(SComp<TransformComponent>(_victim).MapUid), Is.True, "The victim is not in the void");
                Assert.That(SEntMan.HasComponent<VoidedComponent>(_victim), Is.True);
                Assert.That(SEntMan.System<MobStateSystem>().IsAlive(_victim), Is.True, "The victim did not wake up");
                Assert.That(Damage(_victim), Is.InRange(5f, 15f));
                Assert.That(SEntMan.System<SharedChargesSystem>().GetCurrentCharges(Comp.ConvertActionEntity!.Value), Is.EqualTo(3));
                Assert.That(Count<VoidOrbComponent>(), Is.EqualTo(6));
            });

            var before = Damage(_victim);
            Hurt(_victim, 500);
            Assert.That(Damage(_victim), Is.EqualTo(before), "The victim was hurt in the void");

            var left = Wisp(_victim).Comp.ReturnAt - Now;
            Assert.That(left.TotalSeconds, Is.InRange(50, 60));
        });

        await RunSeconds(61);
        await Server.WaitAssertion(() =>
        {
            AssertBack(_victim);
            Assert.Multiple(() =>
            {
                Assert.That(SComp<TransformComponent>(_victim).GridUid, Is.EqualTo(Grid), "The victim did not land on the station");
                Assert.That(Count<VoidRealmComponent>(), Is.Zero, "The void was not cleaned up");
                Assert.That(Count<VoidWispComponent>(), Is.Zero);
                Assert.That(Count<VoidOrbComponent>(), Is.Zero);
            });
        });
    }

    public enum Rescue
    {
        WispDeleted,
        MapDeleted,
        PulledOut,
        Teleported,
        NoStation,
    }

    [Test]
    public async Task VictimAlwaysComesBack([Values] Rescue rescue)
    {
        await Setup();
        if (rescue != Rescue.NoStation)
            await MakeStation();

        await Server.WaitAssertion(() =>
        {
            Hurt(_victim, 120);
            Assert.That(SEntMan.System<VoidRealmSystem>().TryTake(_victim, 0.1f), Is.True);
        });
        await RunTicksSync(5);

        await Server.WaitPost(() =>
        {
            var wisp = Wisp(_victim);
            switch (rescue)
            {
                case Rescue.WispDeleted:
                    SEntMan.DeleteEntity(wisp);
                    break;
                case Rescue.MapDeleted:
                    SEntMan.DeleteEntity(SComp<TransformComponent>(wisp).MapUid);
                    break;
                case Rescue.PulledOut:
                    var containers = SEntMan.System<SharedContainerSystem>();
                    containers.TryGetContainer(wisp, VoidWispComponent.ContainerId, out var container);
                    containers.Remove(_victim, container!, force: true);
                    break;
                case Rescue.Teleported:
                    SEntMan.System<TransformSystem>().SetCoordinates(_victim, Tile(3));
                    break;
                case Rescue.NoStation:
                    wisp.Comp.ReturnAt = Now;
                    break;
            }
        });
        await RunTicksSync(10);

        await Server.WaitAssertion(() =>
        {
            AssertBack(_victim);
            Assert.That(Count<VoidRealmComponent>(), Is.Zero, "The void was not cleaned up");
            Assert.That(Count<VoidWispComponent>(), Is.Zero);
        });
    }

    [Test]
    public async Task VoidStaysForTheNextVictim()
    {
        await Setup();
        await MakeStation();
        EntityUid other = default;
        await Server.WaitAssertion(() =>
        {
            other = Human(3, "Other Otherowski", null);
            var realm = SEntMan.System<VoidRealmSystem>();
            Assert.That(realm.TryTake(_victim, 0.1f) && realm.TryTake(other, 0.1f), Is.True);
            Assert.That(Count<VoidRealmComponent>(), Is.EqualTo(1));
            Wisp(_victim).Comp.ReturnAt = Now;
        });
        await RunTicksSync(5);

        await Server.WaitAssertion(() =>
        {
            AssertBack(_victim);
            Assert.That(SEntMan.HasComponent<VoidCaptiveComponent>(other), Is.True);
            Assert.That(Count<VoidRealmComponent>(), Is.EqualTo(1));
            Wisp(other).Comp.ReturnAt = Now;
        });
        await RunTicksSync(5);

        await Server.WaitAssertion(() =>
        {
            AssertBack(other);
            Assert.That(Count<VoidRealmComponent>(), Is.Zero);
        });
    }

    [Test]
    public async Task OrbsHealAndEdgesLoop()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Hurt(_victim, 120);
            Assert.That(SEntMan.System<VoidRealmSystem>().TryTake(_victim, 0.5f), Is.True);
        });
        await RunTicksSync(5);

        var before = 0f;
        await Server.WaitPost(() =>
        {
            before = Damage(_victim);
            var orbs = SEntMan.EntityQueryEnumerator<VoidOrbComponent, TransformComponent>();
            orbs.MoveNext(out _, out _, out var orb);
            SEntMan.System<TransformSystem>().SetCoordinates(Wisp(_victim), orb!.Coordinates);
        });
        await RunTicksSync(3);

        await Server.WaitAssertion(() =>
        {
            Assert.That(Damage(_victim), Is.LessThan(before));
            var wisp = Wisp(_victim);
            SEntMan.System<TransformSystem>().SetCoordinates(wisp, new EntityCoordinates(SComp<TransformComponent>(wisp).MapUid!.Value, new Vector2(18, 0)));
        });
        await RunTicksSync(3);
        await Server.WaitAssertion(() => Assert.That(SEntMan.System<TransformSystem>().GetWorldPosition(Wisp(_victim)).X, Is.LessThan(-16)));
    }

    #endregion

    #region Voided

    [Test]
    public async Task CurseAndCure()
    {
        await Setup(victim: 3);
        await Server.WaitAssertion(() =>
        {
            SEntMan.EnsureComponent<VoidedComponent>(_victim);
            Assert.That(SEntMan.HasComponent<PacifiedComponent>(_victim), Is.True);
        });
        await RunSeconds(1);
        await Server.WaitPost(() => MoveTo(_victim, Space));
        await RunSeconds(1);

        await Server.WaitAssertion(() =>
        {
            var position = SComp<TransformComponent>(_victim);
            Assert.That(position.GridUid, Is.EqualTo(Grid), "Space did not reject the person");
            Assert.That(position.LocalPosition.X, Is.EqualTo(3.5f).Within(0.5f));

            var step = SSpawn("SurgeryStepRemoveVoid");
            var ev = new SurgeryStepEvent(_victim, _victim, _victim, _victim, step, step);
            SEntMan.EventBus.RaiseLocalEvent(step, ref ev);
            Assert.Multiple(() =>
            {
                Assert.That(SEntMan.HasComponent<VoidedComponent>(_victim), Is.False);
                Assert.That(SEntMan.HasComponent<PacifiedComponent>(_victim), Is.False);
            });
        });
    }

    [Test]
    public async Task SkullAndVoidEater()
    {
        await Setup(victim: 3);
        EntityUid first = default;
        await Server.WaitAssertion(() =>
        {
            SEntMan.EnsureComponent<VoidedComponent>(_victim);
            first = Spawn("PoloniumCosmicSkull", 3);
            Assert.That(SEntMan.System<SharedHandsSystem>().TryPickupAnyHand(_victim, first), Is.True);
            SEntMan.EventBus.RaiseLocalEvent(first, new UseInHandEvent(_victim));
        });
        await RunSeconds(11);

        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(SComp<VoidedComponent>(_victim).Stable, Is.True);
                Assert.That(SComp<CosmicSkullComponent>(first).Drained, Is.True);
                Assert.That(SEntMan.HasComponent<PacifiedComponent>(_victim), Is.False);
                Assert.That(SEntMan.System<StatusEffectsSystem>().HasStatusEffect(_victim, "StatusEffectPressureImmunity"), Is.True);
            });
            SEntMan.DeleteEntity(first);
            var second = Spawn("PoloniumCosmicSkull", 3);
            Assert.That(SEntMan.System<SharedHandsSystem>().TryPickupAnyHand(_victim, second), Is.True);
            SEntMan.EventBus.RaiseLocalEvent(second, new UseInHandEvent(_victim));
        });
        await RunSeconds(11);

        EntityUid window = default;
        await Server.WaitAssertion(() =>
        {
            var eater = SEntMan.System<SharedHandsSystem>().EnumerateHeld(_victim).Single(uid => SEntMan.HasComponent<VoidEaterComponent>(uid));
            Assert.That(SEntMan.System<SharedHandsSystem>().TryDrop(_victim, eater), Is.False, "The void eater can be dropped");

            window = Spawn("Window", 4);
            var hit = new MeleeHitEvent(new HashSet<EntityUid> { window }, _victim, eater, new DamageSpecifier(), null);
            SEntMan.EventBus.RaiseLocalEvent(eater, hit);
            Assert.That(hit.Handled, Is.True);
            Assert.That(SComp<PhysicsComponent>(window).CanCollide, Is.False);
        });
        await RunSeconds(11);
        await Server.WaitAssertion(() => Assert.That(SComp<PhysicsComponent>(window).CanCollide, Is.True, "The glass did not grow back"));
    }

    #endregion

    #region Walker

    [Test]
    public async Task CamouflageAndHealing()
    {
        await Setup(victim: 3);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<StealthComponent>(_walker).Enabled, Is.True, "Visible in space");
            Hurt(_walker, 30);
        });
        await RunTicksSync(2);
        await Server.WaitAssertion(() => Assert.That(SComp<StealthComponent>(_walker).Enabled, Is.False, "A wound does not show the walker"));

        await RunSeconds(6);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<StealthComponent>(_walker).Enabled, Is.True);
            Assert.That(Damage(_walker), Is.LessThan(28));
            MoveTo(_walker, 2);
        });
        await RunTicksSync(2);
        await Server.WaitAssertion(() => Assert.That(SComp<StealthComponent>(_walker).Enabled, Is.False, "Invisible on the station"));
    }

    [Test]
    public async Task Diving()
    {
        await Setup(victim: 3);
        await Server.WaitAssertion(() => Assert.That(Use(_walker, "ActionVoidwalkerDive"), Is.True));
        await RunSeconds(4);

        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(Comp.Diving, Is.True);
                Assert.That(SComp<PhysicsComponent>(_walker).CanCollide, Is.False);
                Assert.That(SComp<MetaDataComponent>(_walker).VisibilityMask & (int) VisibilityFlags.VoidDive, Is.Not.Zero);
                Assert.That(SComp<EyeComponent>(_walker).VisibilityMask & (int) VisibilityFlags.VoidDive, Is.Not.Zero);
                Assert.That(SComp<EyeComponent>(_victim).VisibilityMask & (int) VisibilityFlags.VoidDive, Is.Zero);
            });
            Hurt(_walker, 50);
            Assert.That(Damage(_walker), Is.Zero);
            MoveTo(_walker, 5);
            Use(_walker, "ActionVoidwalkerDive");
        });
        await RunSeconds(2);

        await Server.WaitAssertion(() =>
        {
            Assert.That(Comp.Diving, Is.True, "Came out through the floor");
            Spawn("PoloniumNebulaVomit", 6);
            Assert.That(Use(_walker, "ActionVoidwalkerNebulaJump"), Is.True);
            Assert.That(SComp<TransformComponent>(_walker).LocalPosition.X, Is.EqualTo(6.5f).Within(0.1f));
            Use(_walker, "ActionVoidwalkerDive");
        });
        await RunSeconds(2);

        await Server.WaitAssertion(() =>
        {
            Assert.That(Comp.Diving, Is.False);
            Assert.That(SComp<PhysicsComponent>(_walker).CanCollide, Is.True);
            Assert.That(SComp<MetaDataComponent>(_walker).VisibilityMask, Is.EqualTo((int) VisibilityFlags.Normal));
        });
    }

    [Test]
    public async Task WalksThroughGlassButNotThroughPower([Values] bool powered)
    {
        await Setup(walker: 2, victim: 0);
        EntityUid window = default;
        await Server.WaitPost(() =>
        {
            var grille = Spawn("Grille", 4);
            window = Spawn("Window", 4);
            var electrified = SComp<ElectrifiedComponent>(grille);
            electrified.RequirePower = !powered;
        });
        await RunTicksSync(5);

        // Pushed the way a player walks.
        for (var i = 0; i < 90; i++)
        {
            await Server.WaitPost(() => SEntMan.System<PhysicsSystem>().SetLinearVelocity(_walker, new Vector2(3, 0)));
            await RunTicksSync(1);
        }

        await Server.WaitAssertion(() =>
        {
            var x = SComp<TransformComponent>(_walker).LocalPosition.X;
            Assert.That(x, powered ? Is.LessThan(4.2f) : Is.GreaterThan(5f));
            Assert.That(SEntMan.HasComponent<SoftGlassComponent>(window), Is.EqualTo(!powered));
        });
    }

    [Test]
    public async Task TouchKeepsTheHelplessAlive()
    {
        await Setup(walker: 2, victim: 3);
        await Server.WaitAssertion(() =>
        {
            Hurt(_victim, 120);
            var hit = new MeleeHitEvent(new HashSet<EntityUid> { _victim }, _walker, _walker, SComp<MeleeWeaponComponent>(_walker).Damage, null);
            SEntMan.EventBus.RaiseLocalEvent(_walker, hit);
            Assert.That(hit.Handled, Is.True, "A helpless person was hurt");

            var before = Damage(_victim);
            Hurt(_victim, 300);
            Assert.That(Damage(_victim), Is.EqualTo(before));
        });
        await RunSeconds(16);
        await Server.WaitAssertion(() =>
        {
            Hurt(_victim, 300);
            Assert.That(SEntMan.System<MobStateSystem>().IsDead(_victim), Is.True);
        });
    }

    [Test]
    public async Task NebulaIsCleaned([Values("MopItem", "Soap")] string tool)
    {
        await Setup(walker: 2, victim: 4);
        EntityUid nebula = default;
        await Server.WaitAssertion(() =>
        {
            nebula = Spawn("PoloniumNebulaVomit", 5);
            var item = Spawn(tool, 4);
            Assert.That(SEntMan.System<SharedHandsSystem>().TryPickupAnyHand(_victim, item), Is.True);
            if (SEntMan.TryGetComponent<AbsorbentComponent>(item, out var mop))
            {
                var solutions = SEntMan.System<SharedSolutionContainerSystem>();
                Assert.That(solutions.TryGetSolution(item, mop.SolutionName, out var solution), Is.True);
                solutions.TryAddReagent(solution!.Value, "Water", 20);
            }

            SEntMan.System<SharedInteractionSystem>().InteractUsing(_victim, item, nebula, SComp<TransformComponent>(nebula).Coordinates);
        });
        await RunSeconds(14);
        await Server.WaitAssertion(() => Assert.That(SEntMan.Deleted(nebula), Is.True));
    }

    [Test]
    public async Task UnsettleKnocksDown()
    {
        await Setup(walker: 1, victim: 5);
        await Server.WaitPost(() => Spawn("Window", 3)); // It works through glass
        await Server.WaitAssertion(() => Assert.That(Use(_walker, "ActionVoidwalkerUnsettle", _victim), Is.True));
        await RunSeconds(6.5f);
        await Server.WaitAssertion(() => Assert.That(SEntMan.System<StatusEffectsSystem>().HasStatusEffect(_victim, "StatusEffectSlurred"), Is.True));
    }

    [Test]
    public async Task WallsTurnIntoGlass()
    {
        await Setup(walker: 2, victim: 0);
        EntityUid reinforced = default;
        EntityUid wall = default;
        await Server.WaitPost(() =>
        {
            wall = Spawn("WallSolid", 3);
            Spawn("WallSolid", 4);
            reinforced = Spawn("WallReinforced", 5);
            Use(_walker, "ActionVoidwalkerConvert", wall);
        });
        await RunSeconds(9);

        var windows = 0;
        var charges = 0;
        await Server.WaitPost(() =>
        {
            var query = SEntMan.EntityQueryEnumerator<MetaDataComponent>();
            while (query.MoveNext(out var meta))
            {
                if (meta.EntityPrototype?.ID == "PoloniumVoidWindow")
                    windows++;
            }

            charges = SEntMan.System<SharedChargesSystem>().GetCurrentCharges(Comp.ConvertActionEntity!.Value);
        });

        Assert.Multiple(() =>
        {
            Assert.That(SEntMan.Deleted(wall), Is.True);
            Assert.That(windows, Is.EqualTo(2));
            Assert.That(SEntMan.Deleted(reinforced), Is.False);
            Assert.That(charges, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task ShattersOnDeath()
    {
        await Setup(walker: 2, victim: 5);
        await Server.WaitPost(() => Hurt(_walker, 200));
        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.Deleted(_walker), Is.True);
            Assert.That(Count<CosmicSkullComponent>(), Is.EqualTo(1));
        });
    }

    #endregion
}
