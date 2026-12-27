using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server.Station.Systems;
using Content.Shared.Maps;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Robust.Shared.GameObjects;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Station;

[TestFixture]
[TestOf(typeof(ServerStationJobsSystem))]
public sealed class JobPreferenceOrderTest : GameTest
{
    private const string MapId = "JobPreferenceOrderStation";
    private const int EngineerSlots = 3;

    private static readonly ProtoId<JobPrototype> Captain = "Captain";
    private static readonly ProtoId<JobPrototype> Doctor = "MedicalDoctor";
    private static readonly ProtoId<JobPrototype> Engineer = "StationEngineer";

    [TestPrototypes]
    private static readonly string Prototypes = $@"
- type: gameMap
  id: {MapId}
  minPlayers: 0
  mapName: {MapId}
  mapPath: /Maps/Test/empty.yml
  stations:
    Station:
      mapNameTemplate: {MapId}
      stationProto: StandardNanotrasenStation
      components:
        - type: StationJobs
          availableJobs:
            Captain: [1, 1]
            MedicalDoctor: [2, 3]
            StationEngineer: [2, {EngineerSlots}]
";

    /// <summary>
    /// Required slots that players marked as a backup do not take them away from the job they want most.
    /// </summary>
    [Test]
    public async Task HighPriorityBeatsRequiredBackupJobs()
    {
        var jobs = await AssignEngineers(EngineerSlots);

        Assert.That(jobs, Is.All.EqualTo(Engineer));
    }

    /// <summary>
    /// A player whose wanted job is full gets a backup, starting with the heaviest required one.
    /// </summary>
    [Test]
    public async Task BackupJobIsUsedWhenWantedJobIsFull()
    {
        var jobs = await AssignEngineers(EngineerSlots + 1);

        Assert.That(jobs.Count(job => job == Engineer), Is.EqualTo(EngineerSlots));
        Assert.That(jobs.Count(job => job == Captain), Is.EqualTo(1));
    }

    private async Task<List<ProtoId<JobPrototype>>> AssignEngineers(int count)
    {
        var server = Pair.Server;
        var map = server.ProtoMan.Index<GameMapPrototype>(MapId);
        var stationSystem = server.System<ServerStationSystem>();
        var stationJobs = server.System<ServerStationJobsSystem>();
        var dummies = await server.AddDummySessions(count);
        var result = new List<ProtoId<JobPrototype>>();

        await server.WaitAssertion(() =>
        {
            var station = stationSystem.InitializeNewStation(map.Stations["Station"], null, MapId, map);
            var profiles = new Dictionary<NetUserId, HumanoidCharacterProfile>();
            foreach (var dummy in dummies)
            {
                profiles.Add(dummy.UserId, new HumanoidCharacterProfile()
                    .WithJobPriorities(new Dictionary<ProtoId<JobPrototype>, JobPriority>
                    {
                        [Engineer] = JobPriority.High,
                        [Doctor] = JobPriority.Low,
                        [Captain] = JobPriority.Low,
                    }));
            }

            var assigned = stationJobs.AssignJobs(profiles, [station]);
            Assert.That(assigned, Has.Count.EqualTo(count));
            result.AddRange(assigned.Values.Select(x => x.Item1!.Value));
        });

        return result;
    }
}
