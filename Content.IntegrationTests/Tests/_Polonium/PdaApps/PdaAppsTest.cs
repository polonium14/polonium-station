using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._Polonium.PdaApps;
using Content.Server.Power.Components;
using Content.Server.Station.Systems;
using Content.Shared._Polonium.PdaApps;
using Content.Shared.Access;
using Content.Shared.CartridgeLoader;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.PDA;
using NUnit.Framework;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.PdaApps;

[TestFixture]
[TestOf(typeof(AppStoreCartridgeSystem))]
[TestOf(typeof(PdaAppServerSystem))]
[TestOf(typeof(PdaMemorySystem))]
public sealed class PdaAppsTest : GameTest
{
    private static readonly EntProtoId PassengerPda = "PassengerPDA";
    private static readonly EntProtoId DoctorPda = "MedicalPDA";
    private static readonly EntProtoId HopCard = "HoPIDCard";
    private static readonly EntProtoId PassengerCard = "PassengerIDCard";
    private static readonly EntProtoId AppServer = "PdaAppServerFilled";
    private static readonly EntProtoId MedTek = "MedTekCartridge";
    private static readonly EntProtoId Notekeeper = "NotekeeperCartridge";
    private static readonly EntProtoId LogProbe = "LogProbeCartridge";
    private static readonly EntProtoId Card200 = "PdaMemoryCard200";
    private static readonly EntProtoId Card400 = "PdaMemoryCard400";
    private static readonly EntProtoId Human = "MobHuman";
    private static readonly ProtoId<AccessLevelPrototype> Medical = "Medical";
    private static readonly ProtoId<DamageTypePrototype> Blunt = "Blunt";

    /// <summary>
    /// Every PDA starts with its programs within the memory it has, and with the app store.
    /// </summary>
    [Test]
    public async Task StartingProgramsFit()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var map = await Pair.CreateTestMap();
        var loaders = entMan.System<CartridgeLoaderSystem>();

        await server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                foreach (var proto in server.ProtoMan.EnumeratePrototypes<EntityPrototype>())
                {
                    if (proto.Abstract || Pair.IsTestPrototype(proto) || !proto.HasComp<PdaComponent>(entMan.ComponentFactory))
                        continue;

                    var pda = entMan.Spawn(proto.ID, new MapCoordinates(Vector2.Zero, map.MapId));
                    if (loaders.GetDiskSpace(pda) is { } space)
                        Assert.That(loaders.UsedDiskSpace(pda), Is.LessThanOrEqualTo(space), $"Programs of {proto.ID} don't fit in its memory.");
                    Assert.That(loaders.HasProgram<AppStoreCartridgeComponent>(pda), $"{proto.ID} has no app store.");
                    entMan.DeleteEntity(pda);
                }
            });
        });
    }

    /// <summary>
    /// The server for mapping offers every program there is.
    /// </summary>
    [Test]
    public async Task FilledServerHasEveryApp()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var map = await Pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var expected = server.ProtoMan.EnumeratePrototypes<EntityPrototype>()
                .Where(p => !p.Abstract && !Pair.IsTestPrototype(p) && p.HasComp<PdaAppComponent>(entMan.ComponentFactory))
                .Select(p => p.ID);
            var uid = entMan.SpawnAtPosition(AppServer, map.GridCoords);
            var actual = entMan.System<PdaAppServerSystem>().GetApps(uid).Select(a => entMan.GetComponent<MetaDataComponent>(a).EntityPrototype!.ID);
            Assert.That(actual, Is.EquivalentTo(expected));
        });
    }

    /// <summary>
    /// Downloading takes time, needs access from the ID card, room in memory and a working server.
    /// </summary>
    [Test]
    public async Task Download()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var loaders = entMan.System<CartridgeLoaderSystem>();
        var servers = entMan.System<PdaAppServerSystem>();
        var (appServer, passenger) = await Setup(PassengerPda);

        await server.WaitAssertion(() =>
        {
            // Programs that aren't built in can be uninstalled, even if the PDA starts with them.
            foreach (var program in loaders.GetRemovablePrograms(passenger).ToArray())
            {
                var message = new CartridgeLoaderUiMessage(entMan.GetNetEntity(program), CartridgeUiMessageAction.Uninstall) { Actor = passenger };
                entMan.EventBus.RaiseLocalEvent(passenger, message);
            }

            Send(entMan, passenger, new AppStoreDownloadMessage(MedTek));
            Assert.That(GetStore(entMan, passenger).Comp.Error, Is.EqualTo(new LocId("app-store-error-access")));

            Send(entMan, passenger, new AppStoreDownloadMessage("PassengerPDA"));
            Assert.That(GetStore(entMan, passenger).Comp.Error, Is.EqualTo(new LocId("app-store-error-unavailable")));

            Send(entMan, passenger, new AppStoreDownloadMessage(Notekeeper));
            Assert.That(GetStore(entMan, passenger).Comp.Error, Is.Null);
            Assert.That(loaders.IsInstalled(passenger, Notekeeper), Is.False, "Downloading takes time.");
        });
        await Pair.RunSeconds(DownloadSeconds(entMan, passenger, Notekeeper));

        await server.WaitAssertion(() =>
        {
            Assert.That(loaders.IsInstalled(passenger, Notekeeper));
            Assert.That(loaders.UsedDiskSpace(passenger), Is.EqualTo(10));
            Assert.That(loaders.GetPreinstalledPrograms(passenger).Any(p => entMan.HasComponent<PdaAppComponent>(p)), Is.False);

            // Access changed in the server applies to new downloads.
            Assert.That(servers.TryGetApp(appServer, MedTek, out var medTek));
            var hop = SpawnWithCard(entMan, entMan.GetComponent<TransformComponent>(appServer).Coordinates, HopCard);
            SendToServer(entMan, appServer, hop, new PdaAppServerSetAccessMessage(entMan.GetNetEntity(medTek!.Value), [Medical], false));
            Send(entMan, passenger, new AppStoreDownloadMessage(MedTek));
            Assert.That(GetStore(entMan, passenger).Comp.Error, Is.Null);
            SetPower(entMan, appServer, false);
        });
        await Pair.RunSeconds(DownloadSeconds(entMan, passenger, MedTek));

        await server.WaitAssertion(() =>
        {
            Assert.That(loaders.IsInstalled(passenger, MedTek), Is.False, "Losing power interrupts the download.");
            Assert.That(GetStore(entMan, passenger).Comp.Error, Is.EqualTo(new LocId("app-store-error-connection-lost")));
            SetPower(entMan, appServer, true);
        });
        await Pair.RunSeconds(1);

        await server.WaitAssertion(() => Send(entMan, passenger, new AppStoreDownloadMessage(MedTek)));
        await Pair.RunSeconds(DownloadSeconds(entMan, passenger, MedTek));

        await server.WaitAssertion(() =>
        {
            Assert.That(loaders.IsInstalled(passenger, MedTek));

            // 60 MB are used, so 40 MB more fit exactly and nothing else does.
            Assert.That(loaders.InstallProgram((passenger, entMan.GetComponent<CartridgeLoaderComponent>(passenger)), LogProbe));
            Send(entMan, passenger, new AppStoreDownloadMessage("NanoTaskCartridge"));
            Assert.That(GetStore(entMan, passenger).Comp.Error, Is.EqualTo(new LocId("app-store-error-space")));
        });
    }

    /// <summary>
    /// An outage interrupts the download even if the power is back before the next regular check.
    /// </summary>
    [Test]
    public async Task ShortOutageInterruptsDownload()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var loaders = entMan.System<CartridgeLoaderSystem>();
        var (appServer, pda) = await Setup(DoctorPda);

        await server.WaitAssertion(() =>
        {
            Send(entMan, pda, new AppStoreDownloadMessage(Notekeeper));
            Assert.That(GetStore(entMan, pda).Comp.Error, Is.Null);
            SetPower(entMan, appServer, false);
        });
        await Pair.RunTicksSync(3);
        await server.WaitPost(() => SetPower(entMan, appServer, true));
        await Pair.RunSeconds(DownloadSeconds(entMan, pda, Notekeeper));

        await server.WaitAssertion(() =>
        {
            Assert.That(loaders.IsInstalled(pda, Notekeeper), Is.False);
            Assert.That(GetStore(entMan, pda).Comp.Error, Is.EqualTo(new LocId("app-store-error-connection-lost")));
        });
    }

    /// <summary>
    /// A bigger card adds memory, and no card can be removed or swapped for one the programs don't fit on.
    /// </summary>
    [Test]
    public async Task MemoryCards()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var loaders = entMan.System<CartridgeLoaderSystem>();
        var slots = entMan.System<ItemSlotsSystem>();
        var (_, pda) = await Setup(DoctorPda);

        await server.WaitAssertion(() =>
        {
            Entity<CartridgeLoaderComponent> loader = (pda, entMan.GetComponent<CartridgeLoaderComponent>(pda));
            var slot = entMan.GetComponent<PdaMemorySlotComponent>(pda).Slot;
            var coords = entMan.GetComponent<TransformComponent>(pda).Coordinates;
            var user = entMan.SpawnAtPosition(Human, coords);
            Assert.That(loaders.GetDiskSpace(pda), Is.EqualTo(100));

            var small = entMan.SpawnAtPosition(Card200, coords);
            UseOn(entMan, user, small, pda);
            Assert.That(slot.Item, Is.EqualTo(small));
            Assert.That(loaders.GetDiskSpace(pda), Is.EqualTo(200));

            // 70 MB of starting programs and 130 MB more fill the card.
            foreach (var app in new[] { "LogProbeCartridge", "AstroNavCartridge", "FinesCartridge", "NetProbeCartridge" })
            {
                Assert.That(loaders.InstallProgram(loader, app), app);
            }

            Assert.That(loaders.UsedDiskSpace(pda), Is.EqualTo(200));
            Assert.That(loaders.InstallProgram(loader, Notekeeper), Is.False);
            Assert.That(slots.CanEject(pda, slot, user), Is.False, "The programs don't fit without the card.");

            var big = entMan.SpawnAtPosition(Card400, coords);
            UseOn(entMan, user, big, pda);
            Assert.That(slot.Item, Is.EqualTo(big), "A bigger card can be swapped in even if the old one can't be ejected.");
            Assert.That(entMan.EntityExists(small), "The old card isn't lost.");
            Assert.That(loaders.InstallProgram(loader, Notekeeper));

            UseOn(entMan, user, small, pda);
            Assert.That(slot.Item, Is.EqualTo(big), "The programs don't fit on the smaller card.");
        });
    }

    /// <summary>
    /// Only the right ID card manages the server, and only with cartridges and access levels it really has.
    /// </summary>
    [Test]
    public async Task ServerManagement()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var servers = entMan.System<PdaAppServerSystem>();
        var (appServer, _) = await Setup(PassengerPda);

        await server.WaitAssertion(() =>
        {
            var coords = entMan.GetComponent<TransformComponent>(appServer).Coordinates;
            Assert.That(servers.TryGetApp(appServer, MedTek, out var app));
            var cartridge = entMan.GetNetEntity(app!.Value.Owner);

            var passenger = SpawnWithCard(entMan, coords, PassengerCard);
            SendToServer(entMan, appServer, passenger, new PdaAppServerSetAccessMessage(cartridge, [Medical], false));
            SendToServer(entMan, appServer, passenger, new PdaAppServerEjectMessage(cartridge));
            Assert.That(app.Value.Comp.Access, Is.EquivalentTo(new[] { Medical }));
            Assert.That(servers.TryGetApp(appServer, MedTek, out _));

            var hop = SpawnWithCard(entMan, coords, HopCard);
            SendToServer(entMan, appServer, hop, new PdaAppServerSetAccessMessage(cartridge, null!, true));
            SendToServer(entMan, appServer, hop, new PdaAppServerSetAccessMessage(cartridge, ["CentralCommand"], true));
            Assert.That(app.Value.Comp.Access, Is.EquivalentTo(new[] { Medical }));

            SendToServer(entMan, appServer, hop, new PdaAppServerSetAccessMessage(cartridge, [Medical], false));
            Assert.That(app.Value.Comp.Access, Is.Empty);
            SendToServer(entMan, appServer, hop, new PdaAppServerResetAccessMessage(cartridge));
            Assert.That(app.Value.Comp.Access, Is.EquivalentTo(new[] { Medical }));

            // Not in the server, so it can't be ejected or changed through it.
            var outside = entMan.SpawnAtPosition(MedTek, coords);
            SendToServer(entMan, appServer, hop, new PdaAppServerSetAccessMessage(entMan.GetNetEntity(outside), [Medical], false));
            Assert.That(entMan.GetComponent<PdaAppComponent>(outside).CustomAccess, Is.Null);

            SendToServer(entMan, appServer, hop, new PdaAppServerEjectMessage(cartridge));
            Assert.That(servers.TryGetApp(appServer, MedTek, out _), Is.False);
            Assert.That(entMan.EntityExists(app.Value));

            UseOn(entMan, hop, outside, appServer);
            Assert.That(servers.TryGetApp(appServer, MedTek, out var inserted));
            Assert.That(inserted!.Value.Owner, Is.EqualTo(outside));
        });
    }

    /// <summary>
    /// A destroyed server drops its cartridges instead of deleting them.
    /// </summary>
    /// <param name="damage">Enough to break it into a machine frame, or to destroy it at once.</param>
    [Test]
    [TestCase(400)]
    [TestCase(5000)]
    public async Task DestroyedServerDropsCartridges(int damage)
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var (appServer, _) = await Setup(PassengerPda);
        var cartridges = Array.Empty<EntityUid>();

        await server.WaitPost(() =>
        {
            cartridges = entMan.System<PdaAppServerSystem>().GetApps(appServer).Select(a => a.Owner).ToArray();
            entMan.System<DamageableSystem>().TryChangeDamage(appServer, new DamageSpecifier(server.ProtoMan.Index(Blunt), damage), true);
        });
        await Pair.RunSeconds(1);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.EntityExists(appServer), Is.False);
            Assert.That(cartridges, Is.Not.Empty);
            foreach (var cartridge in cartridges)
            {
                Assert.That(entMan.EntityExists(cartridge));
                Assert.That(entMan.System<SharedContainerSystem>().IsEntityInContainer(cartridge), Is.False);
            }
        });
    }

    /// <summary>
    /// Clients can uninstall what's installed, but not the programs every PDA comes with.
    /// </summary>
    [Test]
    public async Task PreinstalledProgramsStay()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var loaders = entMan.System<CartridgeLoaderSystem>();
        var (_, pda) = await Setup(DoctorPda);

        await server.WaitPost(() =>
        {
            foreach (var program in loaders.GetDiskPrograms(pda).ToArray())
            {
                var message = new CartridgeLoaderUiMessage(entMan.GetNetEntity(program), CartridgeUiMessageAction.Uninstall) { Actor = pda };
                entMan.EventBus.RaiseLocalEvent(pda, message);
            }

            // An entity made up by the client mustn't throw.
            entMan.EventBus.RaiseLocalEvent(pda, new CartridgeLoaderUiMessage(NetEntity.Invalid, CartridgeUiMessageAction.Install) { Actor = pda });
        });
        await Pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            Assert.That(loaders.GetRemovablePrograms(pda), Is.Empty);
            Assert.That(loaders.GetPreinstalledPrograms(pda), Is.Not.Empty);
        });
    }

    /// <summary>
    /// The home screen starts with the programs the PDA comes with, and only takes installed programs.
    /// </summary>
    [Test]
    public async Task HomeScreen()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var loaders = entMan.System<CartridgeLoaderSystem>();
        var home = entMan.System<PdaHomeScreenSystem>();
        var (_, pda) = await Setup(DoctorPda);

        await server.WaitAssertion(() =>
        {
            var shown = new List<EntityUid>();
            home.GetHomePrograms(pda, shown);
            Assert.That(shown, Is.EquivalentTo(loaders.GetDiskPrograms(pda)), "The starting programs aren't on the home screen.");

            var program = shown[0];
            SetHome(entMan.GetNetEntity(program), false);
            Assert.That(shown, Does.Not.Contain(program));

            // Adding twice mustn't show it twice.
            SetHome(entMan.GetNetEntity(program), true);
            SetHome(entMan.GetNetEntity(program), true);
            Assert.That(shown.Count(p => p == program), Is.EqualTo(1));
            Assert.That(shown[^1], Is.EqualTo(program), "A new program should go to the end.");

            // The client can send anything.
            var count = shown.Count;
            SetHome(NetEntity.Invalid, true);
            SetHome(entMan.GetNetEntity(pda), true);
            Assert.That(shown, Has.Count.EqualTo(count));

            Assert.That(loaders.InstallProgram((pda, entMan.GetComponent<CartridgeLoaderComponent>(pda)), Notekeeper));
            home.GetHomePrograms(pda, shown);
            Assert.That(shown, Has.Count.EqualTo(count), "A new program is only added by the player.");

            void SetHome(NetEntity target, bool onHome)
            {
                entMan.EventBus.RaiseLocalEvent(pda, new PdaSetHomeAppMessage(target, onHome) { Actor = pda });
                home.GetHomePrograms(pda, shown);
            }
        });
    }

    /// <summary>
    /// Spawns a powered, filled app server and a PDA on the same station.
    /// </summary>
    private async Task<(EntityUid Server, EntityUid Pda)> Setup(EntProtoId pdaProto)
    {
        var entMan = Pair.Server.EntMan;
        var map = await Pair.CreateTestMap();
        EntityUid appServer = default;
        EntityUid pda = default;

        await Pair.Server.WaitPost(() =>
        {
            var stations = entMan.System<ServerStationSystem>();
            var station = stations.InitializeNewStation(new() { StationPrototype = "StandardNanotrasenStation" }, [map.Grid.Owner], "Test");
            _station = station;
            appServer = entMan.SpawnAtPosition(AppServer, map.GridCoords);
            SetPower(entMan, appServer, true);
            pda = entMan.SpawnAtPosition(pdaProto, map.GridCoords);
        });
        await Pair.RunTicksSync(5);
        return (appServer, pda);
    }

    private EntityUid? _station;

    public override async Task DoTeardown()
    {
        if (_station is { } station)
            await Pair.Server.WaitPost(() => Pair.Server.EntMan.System<ServerStationSystem>().DeleteStation(station));
        _station = null;
        await base.DoTeardown();
    }

    private static void SetPower(IEntityManager entMan, EntityUid uid, bool powered)
    {
        var receiver = entMan.GetComponent<ApcPowerReceiverComponent>(uid);
        receiver.NeedsPower = !powered;
    }

    private static Entity<AppStoreCartridgeComponent> GetStore(IEntityManager entMan, EntityUid pda)
    {
        return entMan.System<CartridgeLoaderSystem>().TryGetProgram<AppStoreCartridgeComponent>(pda)!.Value;
    }

    /// <summary>
    /// How long to wait for a download, with a second to spare.
    /// </summary>
    private static float DownloadSeconds(IEntityManager entMan, EntityUid pda, EntProtoId app)
    {
        return entMan.System<CartridgeLoaderSystem>().GetProgramSize(app) / GetStore(entMan, pda).Comp.DownloadSpeed + 1;
    }

    private static void Send(IEntityManager entMan, EntityUid pda, CartridgeMessageEvent message)
    {
        // Typed as the base class, because that's how CartridgeLoaderSystem relays it to the program.
        message.LoaderUid = entMan.GetNetEntity(pda);
        message.Actor = pda;
        entMan.EventBus.RaiseLocalEvent(GetStore(entMan, pda), message);
    }

    private static void SendToServer<T>(IEntityManager entMan, EntityUid server, EntityUid user, T message) where T : BoundUserInterfaceMessage
    {
        message.Actor = user;
        message.UiKey = PdaAppServerUiKey.Key;
        entMan.EventBus.RaiseLocalEvent(server, message);
    }

    private static EntityUid SpawnWithCard(IEntityManager entMan, EntityCoordinates coords, EntProtoId card)
    {
        var user = entMan.SpawnAtPosition(Human, coords);
        Assert.That(entMan.System<SharedHandsSystem>().TryPickupAnyHand(user, entMan.SpawnAtPosition(card, coords)));
        return user;
    }

    private static void UseOn(IEntityManager entMan, EntityUid user, EntityUid used, EntityUid target)
    {
        Assert.That(entMan.System<SharedHandsSystem>().TryForcePickupAnyHand(user, used));
        var ev = new InteractUsingEvent(user, used, target, entMan.GetComponent<TransformComponent>(target).Coordinates);
        entMan.EventBus.RaiseLocalEvent(target, ev);
    }
}
