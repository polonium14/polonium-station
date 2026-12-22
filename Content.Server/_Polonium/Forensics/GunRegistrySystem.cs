using System.Linq;
using Content.Server.Station.Systems;
using Content.Shared._Polonium.Forensics;
using Content.Shared.Access;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.Administration.Logs;
using Content.Shared.CriminalRecords;
using Content.Shared.CriminalRecords.Components;
using Content.Shared.Database;
using Content.Shared.Examine;
using Content.Shared.GameTicking;
using Content.Shared.Hands;
using Content.Shared.Popups;
using Content.Shared.Tools;
using Content.Shared.Tools.Systems;
using Content.Shared.Verbs;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Forensics;

/// <summary>
/// Serial numbers on guns and the registry telling whom each gun was given to.
/// </summary>
public sealed partial class GunRegistrySystem : EntitySystem
{
    [Dependency] private GameTicker _ticker = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private SharedIdCardSystem _idCard = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private ServerStationSystem _station = default!;
    [Dependency] private SharedToolSystem _tool = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private static readonly ProtoId<AccessLevelPrototype> ArmoryAccess = "Armory";
    private static readonly ProtoId<ToolQualityPrototype> FilingQuality = "Screwing";

    /// <summary>
    /// The registry of this round, keyed by the serial number.
    /// </summary>
    private readonly Dictionary<string, GunRegistryEntry> _entries = [];

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GunSerialComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<GunSerialComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<GunSerialComponent, GetVerbsEvent<InteractionVerb>>(OnGetVerbs);
        SubscribeLocalEvent<GunSerialComponent, FileSerialDoAfterEvent>(OnFiled);
        SubscribeLocalEvent<GunSerialComponent, EntGotRemovedFromContainerMessage>(OnTakenOut);
        SubscribeLocalEvent<GunSerialComponent, GotEquippedHandEvent>(OnPickedUp);
        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(OnPlayerSpawned);
        SubscribeLocalEvent<CargoOrderSpawnedEvent>(OnCargoOrder);
        SubscribeLocalEvent<ForensicScanEvent>(OnScan);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(_ => _entries.Clear());

        Subs.BuiEvents<CriminalRecordsConsoleComponent>(CriminalRecordsConsoleKey.Key, subs =>
        {
            subs.Event<GunRegistryRequestMessage>(OnRegistryRequested);
        });
    }

    private void OnMapInit(Entity<GunSerialComponent> ent, ref MapInitEvent args)
    {
        if (ent.Comp.Serial != string.Empty)
            return;

        ent.Comp.Serial = $"NT-{_random.Next(10_000_000):D7}";
        Dirty(ent);
    }

    private void OnExamined(Entity<GunSerialComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        args.PushMarkup(ent.Comp.Filed
            ? Loc.GetString("gun-serial-examine-filed")
            : Loc.GetString("gun-serial-examine", ("serial", ent.Comp.Serial)));
    }

    #region Filing

    private void OnGetVerbs(Entity<GunSerialComponent> ent, ref GetVerbsEvent<InteractionVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || ent.Comp.Filed || args.Using is not { } tool || !_tool.HasQuality(tool, FilingQuality))
            return;

        var user = args.User;
        args.Verbs.Add(new InteractionVerb
        {
            Text = Loc.GetString("gun-serial-file-verb"),
            Act = () =>
            {
                if (_tool.UseTool(tool, user, ent, (float) ent.Comp.FileDelay.TotalSeconds, FilingQuality, new FileSerialDoAfterEvent()))
                    _popup.PopupEntity(Loc.GetString("gun-serial-file-start", ("user", user), ("gun", ent.Owner)), user, PopupType.MediumCaution);
            },
        });
    }

    private void OnFiled(Entity<GunSerialComponent> ent, ref FileSerialDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || ent.Comp.Filed)
            return;

        args.Handled = true;
        ent.Comp.Filed = true;
        Dirty(ent);
        _popup.PopupEntity(Loc.GetString("gun-serial-file-done", ("gun", ent.Owner)), args.User, args.User);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(args.User):user} filed the serial number {ent.Comp.Serial} off {ToPrettyString(ent.Owner):gun}");
    }

    #endregion

    #region Registering

    /// <summary>
    /// Puts a gun into the registry. The first entry stays, whoever holds the gun later.
    /// </summary>
    public void Register(Entity<GunSerialComponent> gun, string owner, GunRegistrySource source)
    {
        if (gun.Comp.Filed || gun.Comp.Serial == string.Empty)
            return;

        gun.Comp.FromArmory = false;
        _entries.TryAdd(gun.Comp.Serial,
            new GunRegistryEntry(gun.Comp.Serial, Name(gun), owner, source, _ticker.RoundDuration()));
    }

    /// <summary>
    /// The registry entry of a gun, unless the gun is unknown or its number was filed off.
    /// </summary>
    public bool TryGetEntry(Entity<GunSerialComponent> gun, out GunRegistryEntry entry)
    {
        entry = default;
        return !gun.Comp.Filed && _entries.TryGetValue(gun.Comp.Serial, out entry);
    }

    private void OnTakenOut(Entity<GunSerialComponent> ent, ref EntGotRemovedFromContainerMessage args)
    {
        if (ent.Comp.Filed
            || _entries.ContainsKey(ent.Comp.Serial)
            || !TryComp<AccessReaderComponent>(args.Container.Owner, out var reader)
            || !reader.AccessLists.Any(list => list.Contains(ArmoryAccess))
            || _station.GetOwningStation(args.Container.Owner) == null)
            return;

        ent.Comp.FromArmory = true;
    }

    private void OnPickedUp(Entity<GunSerialComponent> ent, ref GotEquippedHandEvent args)
    {
        if (!ent.Comp.FromArmory)
            return;

        var owner = _idCard.TryFindIdCard(args.User, out var card) && !string.IsNullOrEmpty(card.Comp.FullName)
            ? card.Comp.FullName
            : Loc.GetString("gun-registry-owner-unknown");
        Register(ent, owner, GunRegistrySource.Armory);
    }

    private void OnPlayerSpawned(PlayerSpawnCompleteEvent args)
    {
        RegisterContents(args.Mob, Name(args.Mob), GunRegistrySource.Equipment);
    }

    private void OnCargoOrder(ref CargoOrderSpawnedEvent args)
    {
        var owner = string.IsNullOrWhiteSpace(args.Requester) ? Loc.GetString("gun-registry-owner-cargo") : args.Requester;
        RegisterContents(args.Item, owner, GunRegistrySource.Cargo);
    }

    private void RegisterContents(EntityUid uid, string owner, GunRegistrySource source)
    {
        if (TryComp<GunSerialComponent>(uid, out var serial))
            Register((uid, serial), owner, source);

        if (!TryComp<ContainerManagerComponent>(uid, out var containers))
            return;

        foreach (var container in containers.Containers.Values)
        {
            foreach (var contained in container.ContainedEntities)
            {
                RegisterContents(contained, owner, source);
            }
        }
    }

    #endregion

    private void OnRegistryRequested(Entity<CriminalRecordsConsoleComponent> ent, ref GunRegistryRequestMessage args)
    {
        var entries = _entries.Values.OrderBy(entry => entry.Owner).ThenBy(entry => entry.Serial).ToList();
        _ui.ServerSendUiMessage(ent.Owner, CriminalRecordsConsoleKey.Key, new GunRegistryMessage(entries), args.Actor);
    }

    private void OnScan(ref ForensicScanEvent args)
    {
        if (!TryComp<GunSerialComponent>(args.Target, out var serial))
            return;

        var lines = new List<string>();
        if (serial.Filed)
            lines.Add(Loc.GetString("gun-serial-report-filed"));
        else
            lines.Add(Loc.GetString("gun-serial-report", ("serial", serial.Serial)));

        if (TryGetEntry((args.Target, serial), out var entry))
            lines.Add(Loc.GetString("gun-serial-report-owner", ("owner", entry.Owner)));

        ForensicReport.AddSection(args.Sections, "gun-serial-report-heading", lines);
    }
}
