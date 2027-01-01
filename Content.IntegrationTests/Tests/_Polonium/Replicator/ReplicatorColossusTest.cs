#nullable enable
#pragma warning disable RA0002
using System.Linq;
using Content.Shared._Impstation.Replicator;
using Content.Shared._Polonium.Replicator.Colossus;
using Content.Shared.Destructible;
using Content.Shared.GameTicking;
using Content.Shared.Mobs;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests._Polonium.Replicator;

[TestOf(typeof(ReplicatorColossusComponent))]
public sealed class ReplicatorColossusTest : ReplicatorTestBase
{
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

    private string Text(string key)
    {
        return Server.ResolveDependency<ILocalizationManager>().GetString(key);
    }
}
