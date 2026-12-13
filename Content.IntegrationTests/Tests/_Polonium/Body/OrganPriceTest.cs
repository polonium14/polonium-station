using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server._Polonium.Medical.PatientIntake;
using Content.Server.Cargo.Systems;
using Content.Server.GameTicking;
using Content.Shared._Polonium.Medical.PatientIntake;
using Content.Shared.Body;
using Content.Shared.GameTicking;
using Content.Shared.Mind;
using NUnit.Framework;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Body;

/// <summary>
/// An organ sells only if it was born with a body a player was in, so the biofab, monkey cubes
/// and the patient intake machine are not money printers.
/// </summary>
[TestFixture]
public sealed class OrganPriceTest : GameTest
{
    private static readonly ProtoId<PatientIntakeCasePrototype> Case = "PatientIntakeEasy";

    [Test]
    public async Task OnlyOrgansOfAPlayerBodyHaveAPrice()
    {
        var map = await Pair.CreateTestMap();
        var pricing = SEntMan.System<PricingSystem>();

        await Server.WaitAssertion(() =>
        {
            var printed = SEntMan.SpawnAtPosition("OrganHumanHeart", map.GridCoords);
            Assert.That(pricing.GetPrice(printed), Is.Zero, "Straight from the biofab.");

            var body = SEntMan.SpawnAtPosition("MobHuman", map.GridCoords);
            GiveMind(body);
            var organs = SEntMan.GetComponent<BodyComponent>(body).Organs!;
            var whole = pricing.GetPrice(body);
            var heart = Organ(body, "Heart");
            var arm = Organ(body, "ArmLeft");

            var containers = SEntMan.System<SharedContainerSystem>();
            Assert.That(containers.Remove(heart, organs));
            Assert.That(containers.Remove(arm, organs));

            Assert.Multiple(() =>
            {
                Assert.That(pricing.GetPrice(heart), Is.InRange(1200, 3000), "A fresh heart is at full integrity.");
                Assert.That(pricing.GetPrice(arm, includeContents: false), Is.EqualTo(100));
                Assert.That(pricing.GetPrice(body), Is.EqualTo(whole), "Organs inside a body add nothing to it.");
            });
        });
    }

    /// <summary>
    /// A trip through a player's body must not turn a printed organ into a sellable one,
    /// and must not cost a real one its price.
    /// </summary>
    [Test]
    public async Task TransplantDoesNotChangeWhatAnOrganIsWorth()
    {
        var map = await Pair.CreateTestMap();
        var pricing = SEntMan.System<PricingSystem>();
        var containers = SEntMan.System<SharedContainerSystem>();
        var minds = SEntMan.System<SharedMindSystem>();

        EntityUid printed = default, donor = default, host = default;
        // Printed in an earlier tick than the bodies appear: organs born in the very tick of a body count as its own.
        await Server.WaitPost(() => printed = SEntMan.SpawnAtPosition("OrganHumanHeart", map.GridCoords));
        await Pair.RunTicksSync(5);
        await Server.WaitPost(() =>
        {
            donor = SEntMan.SpawnAtPosition("MobHuman", map.GridCoords);
            host = SEntMan.SpawnAtPosition("MobHuman", map.GridCoords);
            GiveMind(donor);
        });
        await Pair.RunTicksSync(5);

        await Server.WaitAssertion(() =>
        {
            var hostMind = GiveMind(host);
            var hostOrgans = SEntMan.GetComponent<BodyComponent>(host).Organs!;
            var donorOrgans = SEntMan.GetComponent<BodyComponent>(donor).Organs!;
            var donorHeart = Organ(donor, "Heart");

            Assert.That(containers.Remove(Organ(host, "Heart"), hostOrgans));
            Assert.That(containers.Insert(printed, hostOrgans));

            // The player leaves the body and comes back, e.g. as a ghost.
            minds.TransferTo(hostMind, null);
            minds.TransferTo(hostMind, host);

            Assert.That(containers.Remove(printed, hostOrgans));
            Assert.That(pricing.GetPrice(printed), Is.Zero, "A printed organ stays worthless after a transplant.");

            Assert.That(containers.Remove(donorHeart, donorOrgans));
            var worth = pricing.GetPrice(donorHeart);
            Assert.That(worth, Is.InRange(1200, 3000));
            Assert.That(containers.Insert(donorHeart, hostOrgans));
            Assert.That(containers.Remove(donorHeart, hostOrgans));
            Assert.That(pricing.GetPrice(donorHeart), Is.EqualTo(worth), "A real organ keeps its price after a transplant.");
        });
    }

    /// <summary>
    /// Bodies that cost next to nothing to get: a monkey from a cube and a patient from the intake machine.
    /// </summary>
    [Test]
    public async Task OrgansOfABodyNobodyPlayedAreWorthless()
    {
        var map = await Pair.CreateTestMap();
        var pricing = SEntMan.System<PricingSystem>();
        var containers = SEntMan.System<SharedContainerSystem>();
        var intake = SEntMan.System<PatientIntakeSystem>();
        var protos = Server.ResolveDependency<IPrototypeManager>();

        EntityUid patient = default, monkey = default, played = default;
        await Server.WaitPost(() =>
        {
            // A ghost role in a monkey: played, but not a crew species.
            played = SEntMan.SpawnAtPosition("MobMonkey", map.GridCoords);
            GiveMind(played);
            var machine = SEntMan.SpawnAtPosition("PatientIntakeMachine", map.GridCoords);
            patient = intake.SpawnPatient((machine, SEntMan.GetComponent<PatientIntakeMachineComponent>(machine)),
                protos.Index(Case), map.GridCoords);
            monkey = SEntMan.SpawnAtPosition("MobMonkey", map.GridCoords);
        });
        await Pair.RunTicksSync(5);

        await Server.WaitAssertion(() =>
        {
            foreach (var body in new[] { patient, monkey, played })
            {
                var organs = SEntMan.GetComponent<BodyComponent>(body).Organs!;
                foreach (var organ in organs.ContainedEntities.ToList())
                {
                    Assert.That(containers.Remove(organ, organs), Is.True);
                    Assert.That(pricing.GetPrice(organ, includeContents: false), Is.Zero, $"{SEntMan.ToPrettyString(organ)} sells.");
                }
            }
        });
    }

    private Entity<MindComponent> GiveMind(EntityUid body)
    {
        var minds = SEntMan.System<SharedMindSystem>();
        var mind = minds.CreateMind(null);
        minds.TransferTo(mind, body);
        return mind;
    }

    private EntityUid Organ(EntityUid body, string category)
    {
        return SEntMan.GetComponent<BodyComponent>(body).Organs!.ContainedEntities
            .Single(o => SEntMan.GetComponent<OrganComponent>(o).Category == category);
    }
}

/// <summary>
/// The hand-made bodies of <see cref="OrganPriceTest"/> say nothing about the order the game itself spawns
/// a player in, so this one joins a round the normal way.
/// </summary>
[TestFixture]
public sealed class OrganPriceRoundTest : GameTest
{
    public override PoolSettings PoolSettings => new()
    {
        Dirty = true,
        DummyTicker = false,
        Connected = true,
        InLobby = true,
    };

    [Test]
    public async Task CrewOrgansSellAfterJoiningARound()
    {
        var pricing = SEntMan.System<PricingSystem>();
        var containers = SEntMan.System<SharedContainerSystem>();

        await Pair.WaitClientCommand("toggleready True");
        await Pair.WaitCommand("startround");
        await Pair.RunTicksSync(10);
        Assert.That(SEntMan.System<GameTicker>().RunLevel, Is.EqualTo(GameRunLevel.InRound));

        await Server.WaitAssertion(() =>
        {
            var player = ServerSession!.AttachedEntity;
            Assert.That(player, Is.Not.Null, "The player did not spawn.");
            var organs = SEntMan.GetComponent<BodyComponent>(player!.Value).Organs!;
            var heart = organs.ContainedEntities.Single(o => SEntMan.GetComponent<OrganComponent>(o).Category == "Heart");

            Assert.That(containers.Remove(heart, organs));
            Assert.That(pricing.GetPrice(heart), Is.InRange(1200, 3000));
        });
    }
}
