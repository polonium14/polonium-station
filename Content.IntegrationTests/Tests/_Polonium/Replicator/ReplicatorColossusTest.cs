#nullable enable
#pragma warning disable RA0002
using System.Linq;
using Content.Server.Lathe;
using Content.Shared._Impstation.Replicator;
using Content.Shared._Polonium.Replicator.Colossus;
using Content.Shared._Polonium.Replicator.Components;
using Content.Shared.Damage;
using Content.Shared.Destructible;
using Content.Shared.GameTicking;
using Content.Shared.Ghost;
using Content.Shared.Inventory;
using Content.Shared.Lathe;
using Content.Shared.Mobs;
using Content.Shared.Stunnable;
using Content.Shared.Verbs;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Maths;
using Robust.Shared.Physics.Components;

namespace Content.IntegrationTests.Tests._Polonium.Replicator;

[TestOf(typeof(ReplicatorColossusComponent))]
public sealed class ReplicatorColossusTest : ReplicatorTestBase
{
    private const string Pulse = "ActionReplicatorColossusPulse";
    private const string Sweep = "ActionReplicatorColossusSweep";
    private const string RaiseBeacon = "ActionReplicatorColossusBeacon";

    private static readonly Vector2i Site = new(12, 12);
    private static readonly Vector2i BeaconSite = Site + new Vector2i(3, 0);

    private EntityUid _colossus;
    private EntityUid _beacon;

    private ReplicatorColossusBeaconComponent Beacon => SComp<ReplicatorColossusBeaconComponent>(_beacon);

    private async Task SetupColossus()
    {
        await Setup(1);
        await Server.WaitPost(() =>
        {
            _colossus = Spawn("MobReplicatorColossus", Site);
            SComp<ReplicatorComponent>(_colossus).MyNest = Nest;
            NestComp.SpawnedMinions.Add(_colossus);
            LayHiveFloor(BeaconSite, 0);
        });
        await RunTicksSync(5);
    }

    private async Task SetupBeacon()
    {
        await SetupColossus();
        await Server.WaitAssertion(() =>
        {
            Assert.That(UseAt(_colossus, RaiseBeacon, BeaconSite + new Vector2i(1, 0)), Is.False, "It is not hive floor");
            Assert.That(UseAt(_colossus, RaiseBeacon, BeaconSite), Is.True);
        });
        await RunSeconds((float) SComp<ReplicatorColossusAssimilationComponent>(_colossus).BeaconDelay.TotalSeconds + 1);
        await Server.WaitAssertion(() =>
        {
            _beacon = SComp<ReplicatorColossusAssimilationComponent>(_colossus).BeaconEntity!.Value;
            Assert.That(Beacon.Ready, Is.False);
            Assert.That((Beacon.ReadyTime - SGameTiming.CurTime).TotalMinutes, Is.EqualTo(Beacon.ChargeTime.TotalMinutes).Within(0.1));
            Assert.That(UseAt(_colossus, RaiseBeacon, BeaconSite), Is.False, "It has one already");
        });
    }

    private async Task Charge()
    {
        await Server.WaitPost(() => Beacon.ReadyTime = SGameTiming.CurTime);
        await RunTicksSync(5);
    }

    private bool CanShoot()
    {
        var gun = Hands.EnumerateHeld(_colossus).First();
        var attempt = new ShotAttemptedEvent { User = _colossus, Used = (gun, SComp<GunComponent>(gun)) };
        SEntMan.EventBus.RaiseLocalEvent(_colossus, ref attempt);
        return !attempt.Cancelled;
    }

    [Test]
    public async Task LaunchClearsTheRoom()
    {
        await SetupColossus();
        EntityUid person = default;
        EntityUid wall = default;
        EntityUid farWall = default;
        await Server.WaitAssertion(() =>
        {
            wall = Spawn("WallSolid", Site + new Vector2i(-2, 0));
            farWall = Spawn("WallSolid", Site + new Vector2i(-5, 0));
            person = Person(Site + new Vector2i(0, 2));

            var ev = new GhostRoleSpawnerUsedEvent(Nest, _colossus);
            SEntMan.EventBus.RaiseLocalEvent(_colossus, ref ev);
            Assert.That(SComp<PhysicsComponent>(_colossus).CanCollide, Is.False);
            Assert.That(CanShoot(), Is.False);

            var hit = new DamageSpecifier();
            hit.DamageDict["Shock"] = 50;
            Assert.That(Damage.TryChangeDamage(_colossus, hit), Is.False);
            var launch = SComp<ReplicatorColossusLaunchComponent>(_colossus);
            Assert.That(launch.EndTime - launch.StartTime, Is.EqualTo(SComp<ReplicatorColossusComponent>(_colossus).LaunchDuration));
            launch.EndTime = SGameTiming.CurTime;
        });
        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<ReplicatorColossusLaunchComponent>(_colossus), Is.False);
            Assert.That(SComp<PhysicsComponent>(_colossus).CanCollide, Is.True);
            Assert.That(CanShoot(), Is.True);
            Assert.That(SEntMan.Deleted(wall), Is.True);
            Assert.That(SEntMan.Deleted(farWall), Is.False);
            Assert.That(SEntMan.HasComponent<KnockedDownComponent>(person), Is.True);
        });
    }

    [Test]
    public async Task PulseFlingsEveryoneWithoutAWard()
    {
        await SetupColossus();
        var near = Site + new Vector2i(0, 3);
        EntityUid victim = default;
        EntityUid warded = default;
        EntityUid minion = default;
        await Server.WaitAssertion(() =>
        {
            victim = Person(near);
            warded = Person(near);
            minion = Replicator(near);
            Assert.That(SEntMan.System<InventorySystem>().TryEquip(warded, Spawn("ClothingOuterArmorNaniteWard", near), "outerClothing", true, true), Is.True);
            Assert.That(SComp<ReplicatorColossusAmmoComponent>(_colossus).Count, Is.EqualTo(SComp<ReplicatorColossusAmmoComponent>(_colossus).Capacity));
            Assert.That(Use(_colossus, Pulse), Is.True);
        });
        await RunSeconds((float) SComp<ReplicatorColossusPulseComponent>(_colossus).Delay.TotalSeconds + 0.3f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(DistanceTo(victim, Site), Is.GreaterThan(3.1f));
            Assert.That(SEntMan.HasComponent<ReplicatorRecallImmuneComponent>(victim), Is.True);
            Assert.That(SEntMan.HasComponent<StunnedComponent>(victim), Is.True);
            Assert.That(DistanceTo(warded, near), Is.LessThan(1f));
            Assert.That(DistanceTo(minion, near), Is.LessThan(1f));

            var ammo = SComp<ReplicatorColossusAmmoComponent>(_colossus);
            Assert.That(ammo.Count, Is.LessThan(5));
            foreach (var gun in Hands.EnumerateHeld(_colossus).Where(gun => SComp<ReplicatorColossusGunComponent>(gun).SharedAmmo))
            {
                Assert.That(SComp<BasicEntityAmmoProviderComponent>(gun).Count, Is.EqualTo(ammo.Count));
            }
        });
        var before = SComp<ReplicatorColossusAmmoComponent>(_colossus).Count;
        await RunSeconds(2);
        await Server.WaitAssertion(() => Assert.That(SComp<ReplicatorColossusAmmoComponent>(_colossus).Count, Is.InRange(before + 3, before + 5)));
    }

    [Test]
    public async Task SweepTurnsEverythingAround()
    {
        await SetupColossus();
        var radius = SComp<ReplicatorColossusSweepComponent>(_colossus).Radius;
        var wall = Site + new Vector2i(-4, 0);
        await Server.WaitAssertion(() =>
        {
            Spawn("WallReinforced", wall);
            Assert.That(Use(_colossus, Sweep), Is.True);
            Assert.That(IsHiveFloor(Site + new Vector2i(-2, -2)), Is.False, "The beam has to get there first");
        });
        await RunSeconds((float) SComp<ReplicatorColossusSweepComponent>(_colossus).Duration.TotalSeconds + 0.3f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Standing(wall, "WallReplicatorReinforced"), Is.Not.Null);
            for (var x = 0; x < Size; x++)
            {
                for (var y = 0; y < Size; y++)
                {
                    var tile = new Vector2i(x, y);
                    if (tile != BeaconSite)
                        Assert.That(IsHiveFloor(tile), Is.EqualTo((tile - Site).Length <= radius), $"{tile}");
                }
            }

            Assert.That(SComp<ReplicatorColossusSweepComponent>(_colossus).Pending, Is.Empty);
        });
    }

    [Test]
    public async Task BrokenLinkCostsChargeAndWeapons()
    {
        await SetupBeacon();
        await Charge();
        await Server.WaitAssertion(() =>
        {
            Assert.That(Beacon.ReleaseTime, Is.Not.Null, "The colossus stands right next to it");
            Assert.That(SEntMan.HasComponent<ReplicatorColossusLinkedComponent>(_colossus), Is.True);
            Assert.That(CanShoot(), Is.False);
            Assert.That(Use(_colossus, Sweep), Is.False);
            Hurt(_beacon, Beacon.InterruptDamage.Int() - 1);
            Assert.That(Beacon.ReleaseTime, Is.Not.Null);
            Hurt(_beacon, 1);
            Assert.That(Beacon.ReleaseTime, Is.Null);
            Assert.That(Beacon.Ready, Is.False);
            Assert.That(Beacon.WarningsGiven, Is.EqualTo(Beacon.Warnings.Count(warning => warning >= Beacon.InterruptRollback)));
            Assert.That((Beacon.ReadyTime - SGameTiming.CurTime).TotalSeconds, Is.EqualTo(Beacon.InterruptRollback.TotalSeconds).Within(1));
        });
        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<ReplicatorColossusLinkedComponent>(_colossus), Is.False);
            Assert.That(CanShoot(), Is.False);
            SComp<ReplicatorColossusDisarmedComponent>(_colossus).EndTime = SGameTiming.CurTime;
        });
        await RunTicksSync(5);
        await Server.WaitAssertion(() => Assert.That(CanShoot(), Is.True));
    }

    [Test]
    public async Task BeaconWaitsForItsColossus()
    {
        await SetupBeacon();
        await Server.WaitPost(() => SEntMan.System<SharedTransformSystem>().SetCoordinates(_colossus, At(new Vector2i(3, 12))));
        await Charge();
        await Server.WaitAssertion(() =>
        {
            Assert.That((Beacon.Ready, Beacon.ReleaseTime), Is.EqualTo((true, (TimeSpan?) null)));
            SEntMan.System<SharedTransformSystem>().SetCoordinates(_colossus, At(Site));
        });
        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Beacon.ReleaseTime, Is.Not.Null);
            SEntMan.System<SharedDestructibleSystem>().DestroyEntity(_beacon);
        });
        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<ReplicatorColossusLinkedComponent>(_colossus), Is.False);
            Assert.That(SEntMan.HasComponent<ReplicatorColossusDisarmedComponent>(_colossus), Is.True);
        });
    }

    [Test]
    public async Task BeaconFallsWithItsColossus([Values] bool killed)
    {
        await SetupBeacon();
        await Charge();
        await Server.WaitAssertion(() =>
        {
            Assert.That(Beacon.ReleaseTime, Is.Not.Null);
            if (killed)
                MobStates.ChangeMobState(_colossus, MobState.Dead);
            else
                SDeleteNow(_colossus);
        });
        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.Deleted(_colossus), Is.True);
            Assert.That(SEntMan.Deleted(_beacon), Is.True);
        });
    }

    [Test]
    public async Task WaveTakesTheWholeStation()
    {
        await StartRound();
        await SetupBeacon();
        EntityUid person = default;
        EntityUid mind = default;
        EntityUid mouse = default;
        var wall = new Vector2i(4, 15);
        await Server.WaitPost(() =>
        {
            person = Person(new Vector2i(6, 6), Players[0]);
            mind = Minds.GetMind(person)!.Value;
            mouse = Spawn("MobMouse", new Vector2i(18, 18));
            Spawn("WallSolid", wall);
        });
        await Charge();
        await Server.WaitPost(() => Beacon.ReleaseTime = SGameTiming.CurTime);
        await RunSeconds(3);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<ReplicatorColossusDisarmedComponent>(_colossus), Is.False);
            Assert.That(SEntMan.Deleted(person), Is.True);
            Assert.That(SEntMan.Deleted(mouse), Is.True);
            Assert.That(LooseSheets(), Is.EqualTo(1));
            Assert.That(Standing(wall, "WallReplicator"), Is.Not.Null);
            for (var x = 0; x < Size; x++)
            {
                for (var y = 0; y < Size; y++)
                {
                    Assert.That(IsHiveFloor(new Vector2i(x, y)), Is.True);
                }
            }

            var body = SComp<Content.Shared.Mind.MindComponent>(mind).OwnedEntity!.Value;
            Assert.That(SComp<ReplicatorComponent>(body).MyNest, Is.EqualTo(Nest));
            Assert.That(NestComp.SpawnedMinions, Does.Contain(body));
            Assert.That(SEntMan.System<GameTicker>().RunLevel, Is.EqualTo(GameRunLevel.PostRound));
            Assert.That(RoundEndText(), Does.Contain(Text("replicator-round-end-assimilated")));
        });
    }

    [Test]
    public async Task DeathLeavesAWreckWithACoreToStudy()
    {
        await SetupBeacon();
        EntityUid person = default;
        EntityUid lathe = default;
        EntityUid core = default;
        const string recipe = "ClothingOuterArmorNaniteWard";
        await Server.WaitPost(() => MobStates.ChangeMobState(_colossus, MobState.Dead));
        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.Deleted(_colossus), Is.True);
            Assert.That(SEntMan.Deleted(_beacon), Is.True);
            Assert.That(SEntMan.Count<ReplicatorColossusWreckComponent>(), Is.EqualTo(1));
            Assert.That(RoundEndText(), Does.Contain(Text("replicator-round-end-colossus-destroyed")));

            person = Person(new Vector2i(5, 5));
            lathe = Spawn("Autolathe", new Vector2i(6, 6));
            core = Spawn("ReplicatorColossusCoreSalvage", new Vector2i(5, 5));
            Assert.That(Recipes(lathe), Does.Not.Contain(recipe));
            Study(core, person)!.Act!();
            Assert.That(Study(core, Replicator(new Vector2i(5, 5))), Is.Null);
        });
        await RunSeconds((float) SComp<ReplicatorColossusCoreComponent>(core).StudyTime.TotalSeconds + 1);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Recipes(lathe), Does.Contain(recipe));
            Assert.That(Recipes(Spawn("ReplicatorFabricator", new Vector2i(8, 8))), Does.Not.Contain(recipe));
            Assert.That(Study(core, person), Is.Null);
        });
    }

    [Test]
    public async Task WardBluntsReplicators()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var person = Person(Site);
            var replicator = Replicator(Site);
            var hit = new DamageSpecifier();
            hit.DamageDict["Cellular"] = 10;
            var full = Damage.ChangeDamage(person, hit, origin: replicator).GetTotal().Float();
            var ward = Spawn("ClothingOuterArmorNaniteWard", Site);
            Assert.That(SEntMan.System<InventorySystem>().TryEquip(person, ward, "outerClothing", true, true), Is.True);
            Assert.That(Damage.ChangeDamage(person, hit).GetTotal().Float(), Is.EqualTo(full).Within(0.1f));
            Assert.That(Damage.ChangeDamage(person, hit, origin: replicator).GetTotal().Float(),
                Is.EqualTo(full * SComp<ReplicatorWardComponent>(ward).DamageCoefficient).Within(0.1f));
        });
    }

    private System.Collections.Generic.List<string> Recipes(EntityUid lathe)
    {
        return SEntMan.System<LatheSystem>().GetAvailableRecipes(lathe, SComp<LatheComponent>(lathe)).Select(recipe => recipe.Id).ToList();
    }

    private AlternativeVerb? Study(EntityUid core, EntityUid user)
    {
        return SEntMan.System<SharedVerbSystem>()
            .GetLocalVerbs(core, user, typeof(AlternativeVerb), true)
            .OfType<AlternativeVerb>()
            .SingleOrDefault(verb => verb.Text == Text("replicator-colossus-core-verb-study"));
    }

    private string Text(string key)
    {
        return Server.ResolveDependency<ILocalizationManager>().GetString(key);
    }
}
