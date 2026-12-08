using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Tests._Polonium.Medical;
using Content.Server._Polonium.Body;
using Content.Shared._Polonium.Body;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Components;
using Content.Shared.Body;
using Content.Shared.Changeling.Systems;
using Content.Shared.FixedPoint;
using NUnit.Framework;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Body;

[TestFixture]
[TestOf(typeof(ChangelingOrganRegenerationSystem))]
public sealed class ChangelingOrganRegenerationTest : GameTest
{
    private static readonly EntProtoId StasisAction = "ActionChangelingStasis";

    /// <summary>
    /// Leaving regenerative stasis brings a dead heart back and heals a damaged liver, so the changeling doesn't
    /// stop again at once; a kidney cut out stays gone.
    /// </summary>
    [Test]
    public async Task StasisHealsOrgansButDoesNotRegrowThem()
    {
        var map = await Pair.CreateTestMap();
        EntityUid body = default;

        await Server.WaitAssertion(() =>
        {
            PatientIntakeMachineTest.AddAir(SEntMan, map.MapUid);
            body = SEntMan.SpawnAtPosition("MobHuman", map.GridCoords);
            var debug = SEntMan.System<BodyDebugSystem>();

            Assert.That(debug.TrySetOrganIntegrity(body, Organ(body, "Heart"), FixedPoint2.Zero));
            var liver = Organ(body, "Liver");
            Assert.That(debug.TrySetOrganIntegrity(body, liver, SEntMan.GetComponent<OrganIntegrityComponent>(liver).IntegrityCap / 2));
            Assert.That(debug.TryRemoveOrgan(body, Organ(body, "KidneyLeft")));
        });
        await Pair.RunTicksSync(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<DeadOrganComponent>(Organ(body, "Heart")), "The heart is dead before the stasis.");

            var action = SEntMan.Spawn(StasisAction);
            var stasis = SEntMan.System<RegenerativeStasisSystem>();
            stasis.EnterStasis(action, body);
            stasis.ExitStasis(action, body);
        });
        await Pair.RunTicksSync(5);

        await Server.WaitAssertion(() =>
        {
            var liver = SEntMan.GetComponent<OrganIntegrityComponent>(Organ(body, "Liver"));
            Assert.Multiple(() =>
            {
                Assert.That(SEntMan.HasComponent<DeadOrganComponent>(Organ(body, "Heart")), Is.False, "The heart lives again.");
                Assert.That(SEntMan.System<CirculationSystem>().IsStopped(body), Is.False, "The blood flows again.");
                Assert.That(liver.OrganIntegrity, Is.EqualTo(liver.IntegrityCap), "The liver is healed.");
                Assert.That(Organs(body).Any(o => SEntMan.GetComponent<OrganComponent>(o).Category == "KidneyLeft"), Is.False,
                    "What was cut out does not grow back.");
            });
        });
    }

    private EntityUid Organ(EntityUid body, string category)
    {
        return Organs(body).First(o => SEntMan.GetComponent<OrganComponent>(o).Category == category);
    }

    private IEnumerable<EntityUid> Organs(EntityUid body)
    {
        return SEntMan.GetComponent<BodyComponent>(body).Organs!.ContainedEntities;
    }
}
