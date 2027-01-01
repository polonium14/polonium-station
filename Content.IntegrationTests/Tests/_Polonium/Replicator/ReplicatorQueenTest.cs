#nullable enable
#pragma warning disable RA0002
using System.Linq;
using Content.Server._Polonium.Replicator;
using Content.Server._Polonium.Replicator.Components;
using Content.Shared._Impstation.Replicator;
using Content.Shared._Polonium.Replicator.Components;
using Content.Shared.Destructible;
using Content.Shared.Mobs;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests._Polonium.Replicator;

[TestOf(typeof(ReplicatorQueenSystem))]
public sealed class ReplicatorQueenTest : ReplicatorTestBase
{
    private const string SpawnNest = "ActionReplicatorSpawnNest";

    private EntityUid[] _hive = [];

    private EntityUid Queen => _hive.Single(IsQueen);

    private bool IsQueen(EntityUid uid)
    {
        return SEntMan.TryGetComponent<ReplicatorComponent>(uid, out var replicator) && replicator.Queen;
    }

    private async Task SetupHive()
    {
        await StartRound();
        await Setup(3);
        await Server.WaitPost(() =>
        {
            _hive = Players.Select((player, i) => Replicator(new Vector2i(10 + i, 10))).ToArray();
            SComp<ReplicatorComponent>(_hive[0]).Queen = true;
            for (var i = 0; i < _hive.Length; i++)
            {
                GiveMind(_hive[i], $"replicator {i}", Players[i]);
            }
        });
        await RunTicksSync(5);
        Assert.That(Queen, Is.EqualTo(_hive[0]));
    }

    [Test]
    public async Task CrownPassesOnDeath()
    {
        await SetupHive();
        await Server.WaitPost(() => MobStates.ChangeMobState(_hive[0], MobState.Dead));
        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Queen, Is.Not.EqualTo(_hive[0]));
            Assert.That(HasAction(Queen, SpawnNest), Is.False, "They still have a nest");
        });
    }

    [Test]
    public async Task QueenReopensALostNest()
    {
        await SetupHive();
        await Server.WaitPost(() => SEntMan.System<SharedDestructibleSystem>().DestroyEntity(Nest));
        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Queen, Is.EqualTo(_hive[0]));
            Assert.That(_hive.Count(uid => HasAction(uid, SpawnNest)), Is.EqualTo(1));
            Use(Queen, SpawnNest);
        });
        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(_hive.Any(uid => HasAction(uid, SpawnNest)), Is.False);
            var nest = SComp<ReplicatorComponent>(Queen).MyNest!.Value;
            Assert.That(_hive.Select(uid => SComp<ReplicatorComponent>(uid).MyNest), Is.All.EqualTo(nest));
            Assert.That(SComp<ReplicatorNestComponent>(nest).SpawnedMinions, Is.EquivalentTo(_hive));
        });
    }

    [Test]
    public async Task CrownWaitsForAPlayerWhoDropped()
    {
        await SetupHive();
        await Server.WaitPost(() => Server.PlayerMan.SetAttachedEntity(Players[0], null));
        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Queen, Is.EqualTo(_hive[0]));
            var absent = SComp<ReplicatorQueenAbsentComponent>(_hive[0]);
            Assert.That((absent.Deadline - SGameTiming.CurTime).TotalSeconds,
                Is.EqualTo(SComp<ReplicatorComponent>(_hive[0]).QueenAbsenceGrace.TotalSeconds).Within(1));
            absent.Deadline = SGameTiming.CurTime;
        });
        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Queen, Is.Not.EqualTo(_hive[0]));
            Assert.That(SEntMan.HasComponent<ReplicatorQueenAbsentComponent>(_hive[0]), Is.False);
        });
    }

    [Test]
    public async Task GhostedQueenLosesTheCrownAtOnce()
    {
        await SetupHive();
        await Server.WaitPost(() => Minds.TransferTo(Minds.GetMind(_hive[0])!.Value, SSpawnAtPosition("MobObserver", Tile(1))));
        await RunTicksSync(5);
        await Server.WaitAssertion(() => Assert.That(Queen, Is.Not.EqualTo(_hive[0])));
    }

    [Test]
    public async Task AbandonedNestCallsForAQueen()
    {
        await SetupHive();
        await Server.WaitPost(() =>
        {
            foreach (var uid in _hive)
            {
                SDeleteNow(uid);
            }
        });
        var hive = SComp<ReplicatorHiveComponent>(Nest);
        await RunSeconds((float) hive.QueenCheckInterval.TotalSeconds + 1);
        await Server.WaitAssertion(() =>
        {
            Assert.That(NestComp.UnclaimedSpawners, Is.Empty);
            Assert.That(hive.QueenDueAt, Is.Not.Null);
            hive.QueenDueAt = SGameTiming.CurTime;
        });
        await RunSeconds((float) hive.QueenCheckInterval.TotalSeconds + 1);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<MetaDataComponent>(NestComp.UnclaimedSpawners.Single()).EntityPrototype?.ID, Is.EqualTo(hive.QueenSpawner.Id));
            Assert.That(hive.QueenDueAt, Is.Null);
        });
    }
}
