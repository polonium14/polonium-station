using System.Linq;
using Content.Shared._Polonium.Exodrone;

namespace Content.Server._Polonium.Exodrone;

public sealed partial class ExodroneSystem
{
    private void InitializeConsoles()
    {
        SubscribeLocalEvent<ExodroneConsoleComponent, ComponentShutdown>(OnConsoleShutdown);

        Subs.BuiEvents<ExodroneConsoleComponent>(ExodroneConsoleUiKey.Key,
            subs =>
            {
                subs.Event<BoundUIOpenedEvent>((uid, comp, _) => UpdateConsole((uid, comp), true));
                subs.Event<ExodroneSelectMessage>(OnSelect);
                subs.Event<ExodroneReleaseMessage>(OnRelease);
                subs.Event<ExodroneConfirmLossMessage>(OnConfirmLoss);
                subs.Event<ExodroneSelfDestructMessage>((uid, comp, args) => Command((uid, comp), drone => SelfDestruct(drone, args.Actor)));
                subs.Event<ExodroneSetToolMessage>((uid, comp, args) => Command((uid, comp), drone => SetTool(drone, args.Tool, args.Installed)));
                subs.Event<ExodroneTravelMessage>((uid, comp, args) => Command((uid, comp), drone => Travel(drone, args.Site, args.Actor)));
                subs.Event<ExodroneExploreMessage>((uid, comp, args) => Command((uid, comp), drone => Explore(drone, args.Encounter)));
                subs.Event<ExodroneChooseMessage>((uid, comp, args) => Command((uid, comp), drone => Choose(drone, args.Option)));
                subs.Event<ExodroneJettisonMessage>((uid, comp, args) => Command((uid, comp), drone =>
                {
                    if (TryGetEntity(args.Item, out var item))
                        Jettison(drone, item.Value, args.Actor);
                }));
            });

        Subs.BuiEvents<ExoscannerConsoleComponent>(ExoscannerConsoleUiKey.Key,
            subs =>
            {
                subs.Event<BoundUIOpenedEvent>((uid, comp, _) => UpdateConsole((uid, comp), true));
                subs.Event<ExoscanStartMessage>(OnScanStart);
                subs.Event<ExoscanStopMessage>(OnScanStop);
                subs.Event<ExoscanConfirmFailureMessage>(OnScanConfirmFailure);
            });
    }

    #region Drone console

    private void OnConsoleShutdown(Entity<ExodroneConsoleComponent> ent, ref ComponentShutdown args)
    {
        Release(ent);
    }

    private void OnSelect(Entity<ExodroneConsoleComponent> ent, ref ExodroneSelectMessage args)
    {
        if (!TryGetEntity(args.Drone, out var uid) || !TryComp<ExodroneComponent>(uid, out var drone) || drone.Console != null)
            return;

        Release(ent);
        ent.Comp.Drone = uid;
        drone.Console = ent;
        _audio.PlayPvs(ent.Comp.ConnectSound, ent);
        UpdateConsoleAlert(ent);
        _revision++;
        UpdateConsole(ent);
    }

    private void OnRelease(Entity<ExodroneConsoleComponent> ent, ref ExodroneReleaseMessage args)
    {
        Release(ent);
        UpdateConsoleAlert(ent);
        UpdateConsole(ent);
    }

    private void Release(Entity<ExodroneConsoleComponent> ent)
    {
        if (TryComp<ExodroneComponent>(ent.Comp.Drone, out var drone))
            drone.Console = null;

        ent.Comp.Drone = null;
        _revision++;
    }

    private void OnConfirmLoss(Entity<ExodroneConsoleComponent> ent, ref ExodroneConfirmLossMessage args)
    {
        ent.Comp.SignalLost = false;
        UpdateConsole(ent);
    }

    private void Command(Entity<ExodroneConsoleComponent> ent, Action<Entity<ExodroneComponent>> command)
    {
        if (TryComp<ExodroneComponent>(ent.Comp.Drone, out var drone))
            command((ent.Comp.Drone.Value, drone));

        UpdateConsole(ent);
    }

    private void Choose(Entity<ExodroneComponent> ent, int option)
    {
        if (ent.Comp is { Status: ExodroneStatus.Exploration, Encounter: { } encounter })
            ChooseInEncounter(ent, encounter, option);
        else if (ent.Comp is { Status: ExodroneStatus.Adventure, Adventure: { } run })
            ChooseInAdventure(ent, run, option);
    }

    private void UpdateConsoleAlert(Entity<ExodroneConsoleComponent> ent)
    {
        var alert = ent.Comp.SignalLost
                    || TryComp<ExodroneComponent>(ent.Comp.Drone, out var drone)
                    && drone.Status is ExodroneStatus.Exploration or ExodroneStatus.Adventure;
        _appearance.SetData(ent, ExodroneConsoleVisuals.Alert, alert);
    }

    private void UpdateConsole(Entity<ExodroneConsoleComponent> ent, bool force = false)
    {
        if (!_ui.IsUiOpen(ent.Owner, ExodroneConsoleUiKey.Key))
            return;

        var info = TryComp<ExodroneComponent>(ent.Comp.Drone, out var drone) ? GetDroneInfo((ent.Comp.Drone.Value, drone)) : null;
        // The rest of the state only changes together with the revision.
        var hash = HashCode.Combine(_revision, ent.Comp.SignalLost, info?.TravelError, info?.TravelTime, info?.Integrity);
        if (!force && hash == ent.Comp.StateHash)
            return;

        ent.Comp.StateHash = hash;
        var drones = new List<ExodroneListEntry>();
        if (info == null)
        {
            var query = AllEntityQuery<ExodroneComponent>();
            while (query.MoveNext(out var uid, out var other))
            {
                drones.Add(new ExodroneListEntry(GetNetEntity(uid), Name(uid), GetStatusText(other), other.Console != null));
            }
        }

        var sites = info == null ? [] : EnsureSector().Comp.Sites.Select(GetSiteInfo).ToArray();
        _ui.SetUiState(ent.Owner, ExodroneConsoleUiKey.Key, new ExodroneConsoleState(ent.Comp.SignalLost, drones.ToArray(), sites, info));
    }

    private ExodroneInfo GetDroneInfo(Entity<ExodroneComponent> ent)
    {
        var max = GetMaxIntegrity(ent);
        var info = new ExodroneInfo
        {
            Drone = GetNetEntity(ent),
            Name = Name(ent),
            StatusText = GetStatusText(ent),
            Status = ent.Comp.Status,
            Integrity = (max - _damageable.GetTotalDamage(ent.Owner)).Float(),
            MaxIntegrity = max.Float(),
            Slots = ent.Comp.Slots,
            Tools = ent.Comp.Tools.ToArray(),
            Cargo = GetCargo(ent).ContainedEntities.Select(item => new ExodroneCargoEntry(GetNetEntity(item), Name(item))).ToArray(),
            Log = ent.Comp.Log.ToArray(),
            Site = ent.Comp.Site?.Id,
            TravelTime = GetTravelTime(ent),
            TravelError = GetTravelError(ent),
            BusyText = ent.Comp.BusyText,
            BusyStart = ent.Comp.BusyStart,
            BusyEnd = ent.Comp.BusyEnd,
        };

        if (ent.Comp is { Status: ExodroneStatus.Adventure, Adventure: { } run })
        {
            info.Scene = GetAdventureScene(ent, run);
        }
        else if (ent.Comp is { Status: ExodroneStatus.Exploration, Site: { } site })
        {
            if (ent.Comp.Encounter is { } encounter)
                info.Scene = GetEncounterScene(ent, encounter);

            info.Encounters = site.Events
                .Select((siteEvent, index) => (siteEvent, index))
                .Where(pair => pair.siteEvent is ExodroneSiteEncounter { Visited: true, Remaining: > 0 })
                .Select(pair => new ExodroneKnownEncounter(pair.index, Loc.GetString(((ExodroneSiteEncounter) pair.siteEvent).Prototype.Name)))
                .ToArray();
        }

        return info;
    }

    #endregion

    #region Scanner console

    private void OnScanStart(Entity<ExoscannerConsoleComponent> ent, ref ExoscanStartMessage args)
    {
        StartScan(ent, args.Type, args.Site, args.Actor);
        UpdateConsole(ent);
    }

    private void OnScanStop(Entity<ExoscannerConsoleComponent> ent, ref ExoscanStopMessage args)
    {
        if (GetSector() is { Comp.Scan: not null } sector)
            SetScan(sector, null);

        UpdateConsole(ent);
    }

    private void OnScanConfirmFailure(Entity<ExoscannerConsoleComponent> ent, ref ExoscanConfirmFailureMessage args)
    {
        ent.Comp.Failed = false;
        UpdateConsole(ent);
    }

    private void UpdateConsole(Entity<ExoscannerConsoleComponent> ent, bool force = false)
    {
        if (!_ui.IsUiOpen(ent.Owner, ExoscannerConsoleUiKey.Key))
            return;

        var sector = EnsureSector();
        var dishes = GetDishes(sector.Comp.Sites);
        var power = GetPower(dishes, null);
        var powers = sector.Comp.Sites.Select(site => GetPower(dishes, site)).ToArray();

        var hashCode = new HashCode();
        hashCode.Add(_revision);
        hashCode.Add(ent.Comp.Failed);
        hashCode.Add(power);
        foreach (var sitePower in powers)
        {
            hashCode.Add(sitePower);
        }

        var hash = hashCode.ToHashCode();
        if (!force && hash == ent.Comp.StateHash)
            return;

        ent.Comp.StateHash = hash;
        ExoscanInfo? scan = sector.Comp.Scan is { } current
            ? new ExoscanInfo(current.Type, GetScanText(current), current.Power, current.Start, current.End)
            : null;
        var sites = sector.Comp.Sites
            .Select((site, i) => new ExoscanSiteInfo(GetSiteInfo(site),
                powers[i],
                GetTargetedScanTime(sector, site, ExoscanType.Point, powers[i]),
                GetTargetedScanTime(sector, site, ExoscanType.Deep, powers[i]),
                site.Conditions.Select(condition => Loc.GetString(condition.Description)).ToArray()))
            .ToArray();
        _ui.SetUiState(ent.Owner, ExoscannerConsoleUiKey.Key, new ExoscannerConsoleState(ent.Comp.Failed, power, GetWideScanTime(sector, power), scan, sites));
    }

    private string GetScanText(Exoscan scan)
    {
        return scan.Site == null
            ? Loc.GetString("exoscanner-scan-wide")
            : Loc.GetString(scan.Type == ExoscanType.Point ? "exoscanner-scan-point" : "exoscanner-scan-deep", ("site", GetSiteName(scan.Site)));
    }

    #endregion

    private void UpdateConsoles()
    {
        var drones = EntityQueryEnumerator<ExodroneConsoleComponent>();
        while (drones.MoveNext(out var uid, out var comp))
        {
            UpdateConsole((uid, comp));
        }

        var scanners = EntityQueryEnumerator<ExoscannerConsoleComponent>();
        while (scanners.MoveNext(out var uid, out var comp))
        {
            UpdateConsole((uid, comp));
        }
    }
}
