using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Pair;
using Content.Server._Polonium.Economy;
using Content.Server._Polonium.Medical.Autodoc;
using Content.Server._Polonium.Medical.PatientIntake;
using Content.Server.Cargo.Systems;
using Content.Server.Station.Systems;
using Content.Shared._Polonium.Economy;
using Content.Shared._Polonium.Medical.Autodoc;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Components;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Systems;
using Content.Shared._Shitmed.Medical.Surgery.Wounds.Components;
using Content.Shared.Body;
using Content.Shared.Body.Systems;
using Content.Shared.Buckle;
using Content.Shared.Cargo.Components;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Roles;
using Content.Shared.Station.Components;
using Content.Shared._Polonium.Medical.PatientIntake;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Interaction;
using Robust.Shared.IoC;
using Robust.Shared.Localization;
using Content.Client._Polonium.Medical.Autodoc;
using Robust.Client.UserInterface;
using Content.Shared.Containers.ItemSlots;
using NUnit.Framework;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Medical;

[TestFixture]
[TestOf(typeof(AutodocSystem))]
public sealed class AutodocTest : GameTest
{
    private static readonly ProtoId<CargoAccountPrototype> Medical = "Medical";
    private static readonly ProtoId<JobPrototype> Passenger = "Passenger";
    private static readonly ProtoId<DamageTypePrototype> Blunt = "Blunt";

    /// <summary>
    /// A medic gets everything the autodoc can do for free: the bone set, bleeding stopped, blood back, the organ repaired.
    /// </summary>
    [Test]
    public async Task MedicTreatsForFree()
    {
        var (station, autodoc, patient) = await Setup(Pair);
        var server = Pair.Server;
        var entMan = server.EntMan;

        await Injure(Pair, patient);
        var medic = await SpawnUser(Pair, autodoc, "MedicalIDCard");
        await Send(Pair, autodoc, medic, new AutodocStartMessage());
        await Pair.RunTicksSync(30);

        await server.WaitAssertion(() =>
        {
            var kinds = entMan.System<PatientIntakeCheckSystem>().Check(patient).Select(f => f.Kind).ToList();
            Assert.That(kinds, Does.Not.Contain(IntakeFailureKind.Trauma));
            Assert.That(kinds, Does.Not.Contain(IntakeFailureKind.Bleeding));
            Assert.That(kinds, Does.Not.Contain(IntakeFailureKind.LowBlood));
            Assert.That(kinds, Does.Not.Contain(IntakeFailureKind.OrganDamage));
            Assert.That(entMan.GetComponent<AutodocComponent>(autodoc).Queue, Is.Empty);
            Assert.That(entMan.System<CargoSystem>().GetBalanceFromAccount(station, Medical), Is.Zero, "Medical staff pay nothing.");
        });
    }

    /// <summary>
    /// Anyone else pays with the ID card in the slot, once its PIN was entered: the scan and each procedure before
    /// it starts. Out of money, the treatment stops.
    /// </summary>
    [Test]
    public async Task StrangerPaysUntilTheMoneyRunsOut()
    {
        var (station, autodoc, patient) = await Setup(Pair);
        var server = Pair.Server;
        var entMan = server.EntMan;

        await Injure(Pair, patient);
        var stranger = await SpawnUser(Pair, autodoc, "PassengerIDCard");
        PersonalBankAccount account = default!;
        int afford = 0;
        await server.WaitPost(() =>
        {
            var comp = entMan.GetComponent<AutodocComponent>(autodoc);
            // Enough for the scan and the first procedure, bleeding, and nothing more.
            afford = comp.ScanPrice + comp.Procedures[AutodocProcedure.StopBleeding].Price;
            account = OpenAccount(entMan, station, stranger);
            account.Balance = afford;
            var card = entMan.System<SharedHandsSystem>().EnumerateHeld(stranger).First();
            Assert.That(entMan.System<ItemSlotsSystem>().TryInsert(autodoc, AutodocComponent.CardSlotId, card, stranger));
        });

        // No PIN yet: nothing starts and nothing is charged.
        await Send(Pair, autodoc, stranger, new AutodocStartMessage());
        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.GetComponent<AutodocComponent>(autodoc).Queue, Is.Empty, "A paid treatment needs the PIN.");
            Assert.That(account.Balance, Is.EqualTo(afford));
        });

        await Send(Pair, autodoc, stranger, new AutodocUnlockMessage(account.Pin));
        await Send(Pair, autodoc, stranger, new AutodocStartMessage());
        await Pair.RunTicksSync(30);

        await server.WaitAssertion(() =>
        {
            var kinds = entMan.System<PatientIntakeCheckSystem>().Check(patient).Select(f => f.Kind).ToList();
            Assert.That(kinds, Does.Not.Contain(IntakeFailureKind.Bleeding), "The paid procedure was done.");
            Assert.That(kinds, Does.Contain(IntakeFailureKind.Trauma), "The unpaid one was not.");
            Assert.That(account.Balance, Is.Zero);
            Assert.That(entMan.System<CargoSystem>().GetBalanceFromAccount(station, Medical), Is.EqualTo(afford), "The money goes to Medical.");
            Assert.That(entMan.GetComponent<AutodocComponent>(autodoc).Queue, Is.Empty, "Out of money, the treatment stops.");
        });
    }

    /// <summary>
    /// With no clinical staff on the station, a dead patient whose heart works is revived for free, and nothing else is done.
    /// </summary>
    [Test]
    public async Task RevivesForFreeWithoutMedics()
    {
        var (station, autodoc, patient) = await Setup(Pair);
        var server = Pair.Server;
        var entMan = server.EntMan;

        await Injure(Pair, patient);
        var stranger = await SpawnUser(Pair, autodoc, "PassengerIDCard");
        PersonalBankAccount account = default!;
        await server.WaitPost(() =>
        {
            account = OpenAccount(entMan, station, stranger);
            account.Balance = 0;
            KillWithWounds(entMan, patient);
        });

        await Send(Pair, autodoc, stranger, new AutodocStartMessage());
        await Pair.RunTicksSync(30);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.System<MobStateSystem>().IsDead(patient), Is.False);
            Assert.That(entMan.GetComponent<AutodocComponent>(autodoc).Status, Is.Not.EqualTo(Loc.GetString("autodoc-status-revive-failed")));
            var kinds = entMan.System<PatientIntakeCheckSystem>().Check(patient).Select(f => f.Kind).ToList();
            Assert.That(kinds, Does.Not.Contain(IntakeFailureKind.Bleeding), "The bleeding stops before the revival.");
            Assert.That(kinds, Does.Not.Contain(IntakeFailureKind.LowBlood), "The blood is back before the revival.");
            Assert.That(kinds, Does.Contain(IntakeFailureKind.Trauma), "The rest is paid later.");
            Assert.That(account.Balance, Is.Zero);
        });
    }

    /// <summary>
    /// A Bluespace NFZ patient is refused even to a medic: the machine pays for them healed.
    /// </summary>
    [Test]
    public async Task RefusesBluespaceNfzPatients()
    {
        var (_, autodoc, patient) = await Setup(Pair);
        var entMan = Pair.Server.EntMan;

        await Injure(Pair, patient);
        await Pair.Server.WaitPost(() => entMan.AddComponent<PatientIntakePatientComponent>(patient));
        var medic = await SpawnUser(Pair, autodoc, "MedicalIDCard");
        await Send(Pair, autodoc, medic, new AutodocStartMessage());
        await Pair.RunTicksSync(30);

        await Pair.Server.WaitAssertion(() =>
            Assert.That(entMan.System<PatientIntakeCheckSystem>().Check(patient).Select(f => f.Kind), Does.Contain(IntakeFailureKind.Trauma)));
    }

    /// <summary>
    /// Real wounds on every limb until the patient dies.
    /// </summary>
    public static void KillWithWounds(IEntityManager entMan, EntityUid patient)
    {
        var damageable = entMan.System<DamageableSystem>();
        var mobState = entMan.System<MobStateSystem>();
        foreach (var limb in entMan.GetComponent<BodyComponent>(patient).Organs!.ContainedEntities.Where(entMan.HasComponent<WoundableComponent>).ToList())
        {
            if (mobState.IsDead(patient))
                break;

            damageable.TryChangeDamage(limb, new DamageSpecifier(IoCManager.Resolve<IPrototypeManager>().Index(Blunt), 60), ignoreResistances: true);
        }

        Assert.That(mobState.IsDead(patient), "The wounds killed the patient.");
    }

    /// <summary>
    /// A stasis bed works as well as an operating table, so a long treatment doesn't kill the patient.
    /// </summary>
    [Test]
    public async Task TreatsOnAStasisBed()
    {
        var (_, autodoc, patient) = await Setup(Pair, bed: "StasisBed");
        var entMan = Pair.Server.EntMan;

        await Injure(Pair, patient);
        var medic = await SpawnUser(Pair, autodoc, "MedicalIDCard");
        await Send(Pair, autodoc, medic, new AutodocStartMessage());
        await Pair.RunTicksSync(30);

        await Pair.Server.WaitAssertion(() =>
            Assert.That(entMan.System<PatientIntakeCheckSystem>().Check(patient).Select(f => f.Kind), Does.Not.Contain(IntakeFailureKind.Trauma)));
    }

    public static async Task<(EntityUid Station, EntityUid Autodoc, EntityUid Patient)> Setup(TestPair pair, bool instant = true, string bed = "OperatingTable")
    {
        var server = pair.Server;
        var entMan = server.EntMan;
        var map = await pair.CreateTestMap();
        EntityUid station = default;
        EntityUid autodoc = default;
        EntityUid patient = default;

        await server.WaitPost(() =>
        {
            station = entMan.Spawn();
            entMan.AddComponent<StationDataComponent>(station);
            entMan.AddComponent<StationBankAccountComponent>(station);
            entMan.AddComponent<PersonalBankComponent>(station);
            entMan.System<ServerStationSystem>().AddGridToStation(station, map.Grid);
            entMan.System<CargoSystem>().TrySetBankAccount(station, Medical, 0);

            // The test map is one tile: the autodoc and the user stand on the next ones.
            for (var x = 1; x <= 2; x++)
            {
                entMan.System<SharedMapSystem>().SetTile(map.Grid, new Vector2i(x, 0), map.Tile.Tile);
            }

            var table = entMan.SpawnEntity(bed, new EntityCoordinates(map.Grid, Vector2.Zero));
            autodoc = entMan.SpawnEntity("Autodoc", new EntityCoordinates(map.Grid, new Vector2(1, 0)));
            entMan.System<SharedPowerReceiverSystem>().SetNeedsPower(autodoc, false);
            foreach (var data in entMan.GetComponent<AutodocComponent>(autodoc).Procedures.Values)
            {
                if (instant)
                    data.Duration = TimeSpan.Zero;
            }

            patient = entMan.SpawnEntity("MobHuman", new EntityCoordinates(map.Grid, Vector2.Zero));
            Assert.That(entMan.System<SharedBuckleSystem>().TryBuckle(patient, null, table, popup: false));
        });

        // The receiver only counts as powered after a power update.
        await pair.RunTicksSync(5);
        return (station, autodoc, patient);
    }

    /// <summary>
    /// A broken leg, a damaged heart, bleeding and blood loss.
    /// </summary>
    private static async Task Injure(TestPair pair, EntityUid patient)
    {
        var entMan = pair.Server.EntMan;
        await pair.Server.WaitPost(() =>
        {
        var trauma = entMan.System<TraumaSystem>();
        var leg = Organ(entMan, patient, "LegLeft");
        var bone = entMan.GetComponent<WoundableComponent>(leg).Bone!.ContainedEntities[0];
        trauma.ApplyDamageToBone(bone, 50);
        var heart = Organ(entMan, patient, "Heart");
        var heartCap = entMan.GetComponent<OrganIntegrityComponent>(heart).IntegrityCap;
        trauma.TryCreateOrganDamageModifier(heart, heartCap * 0.5, patient, "AutodocTest");
        var bloodstream = entMan.System<BloodstreamSystem>();
        bloodstream.TryModifyBleedAmount(patient, 5);
        bloodstream.TryModifyBloodLevel(patient, -150);
        });
    }

    public static async Task<EntityUid> SpawnUser(TestPair pair, EntityUid autodoc, string idCard)
    {
        var entMan = pair.Server.EntMan;
        EntityUid user = default;
        await pair.Server.WaitPost(() =>
        {
            var coords = new EntityCoordinates(autodoc, new Vector2(1, 0));
            user = entMan.SpawnEntity("MobHuman", coords);
            entMan.System<SharedHandsSystem>().TryPickupAnyHand(user, entMan.SpawnEntity(idCard, coords));
        });
        return user;
    }

    private static PersonalBankAccount OpenAccount(IEntityManager entMan, EntityUid station, EntityUid user)
    {
        var minds = entMan.System<SharedMindSystem>();
        var mind = minds.CreateMind(null, "Jan Kowalski");
        minds.TransferTo(mind, user);
        var card = entMan.System<SharedHandsSystem>().EnumerateHeld(user).First();
        return entMan.System<PersonalBankSystem>().OpenAccount((station, entMan.GetComponent<PersonalBankComponent>(station)),
            "Jan Kowalski", Passenger, card, mind, null);
    }

    public static async Task Send(TestPair pair, EntityUid autodoc, EntityUid user, BoundUserInterfaceMessage message)
    {
        message.UiKey = AutodocUiKey.Key;
        message.Actor = user;
        await pair.Server.WaitPost(() => pair.Server.EntMan.EventBus.RaiseLocalEvent(autodoc, (object) message));
        await pair.RunTicksSync(5);
    }

    private static EntityUid Organ(IEntityManager entMan, EntityUid patient, string category)
    {
        return entMan.GetComponent<BodyComponent>(patient).Organs!.ContainedEntities
            .First(o => entMan.GetComponent<OrganComponent>(o).Category == category);
    }
}

/// <summary>
/// With a connected medical doctor alive on the station, the autodoc leaves the dead to them.
/// The pair is discarded afterwards: the session stays attached to an entity this test made.
/// </summary>
[TestFixture]
[TestOf(typeof(AutodocSystem))]
public sealed class AutodocPlayerTest : GameTest
{
    public override PoolSettings PoolSettings => new() { Connected = true, Dirty = true };

    /// <summary>
    /// The patient strapped to the table opens the autodoc themselves and sees the priced list.
    /// </summary>
    [Test]
    public async Task StrappedPatientOpensTheWindow()
    {
        var (_, autodoc, patient) = await AutodocTest.Setup(Pair, instant: false);
        var server = Pair.Server;
        var entMan = server.EntMan;

        await server.WaitPost(() =>
        {
            var minds = entMan.System<SharedMindSystem>();
            var mind = minds.CreateMind(ServerSession!.UserId);
            minds.TransferTo(mind, patient);
            var bloodstream = entMan.System<BloodstreamSystem>();
            bloodstream.TryModifyBloodLevel(patient, -150);
            entMan.System<SharedInteractionSystem>().UserInteraction(patient, entMan.GetComponent<TransformComponent>(autodoc).Coordinates, autodoc);
        });
        await Pair.RunSeconds(2);

        await server.WaitAssertion(() =>
        {
            var ui = entMan.System<SharedUserInterfaceSystem>();
            Assert.That(ui.IsUiOpen(autodoc, AutodocUiKey.Key, patient), "A strapped patient can reach the autodoc.");
            Assert.That(ui.TryGetUiState<AutodocBuiState>(autodoc, AutodocUiKey.Key, out var state));
            Assert.That(state!.Patient, Is.Not.Null);
            Assert.That(state.Rows.Select(r => r.Price), Has.Some.GreaterThan(0), "Each procedure shows its price.");
        });

        await Pair.Client.WaitAssertion(() =>
        {
            var window = Pair.Client.ResolveDependency<IUserInterfaceManager>().WindowRoot.Children.OfType<AutodocWindow>().Single();
            Assert.That(window.Rows.ChildCount, Is.GreaterThan(0), "The window lists the procedures.");
            Assert.That(window.StartButton.Disabled, Is.True, "A paid treatment waits for a card and its PIN.");
        });
    }

    [Test]
    public async Task NoRevivalWithAMedicAround()
    {
        var (_, autodoc, patient) = await AutodocTest.Setup(Pair);
        var server = Pair.Server;
        var entMan = server.EntMan;
        var stranger = await AutodocTest.SpawnUser(Pair, autodoc, "PassengerIDCard");

        await server.WaitPost(() =>
        {
            var medic = entMan.SpawnEntity("MobHuman", entMan.GetComponent<TransformComponent>(autodoc).Coordinates);
            var minds = entMan.System<SharedMindSystem>();
            var mind = minds.CreateMind(ServerSession!.UserId);
            minds.TransferTo(mind, medic);
            entMan.System<SharedRoleSystem>().MindAddJobRole(mind, silent: true, jobPrototype: "MedicalDoctor");
            AutodocTest.KillWithWounds(entMan, patient);
        });

        await AutodocTest.Send(Pair, autodoc, stranger, new AutodocStartMessage());
        await Pair.RunTicksSync(30);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.System<MobStateSystem>().IsDead(patient), Is.True);
            Assert.That(entMan.GetComponent<AutodocComponent>(autodoc).Queue, Is.Empty);
        });
    }
}
