using System.Linq;
using Content.Shared._Polonium.PdaApps;
using Content.Shared.Administration.Logs;
using Content.Shared.CartridgeLoader;
using Content.Shared.Database;
using Content.Shared.PDA;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.PdaApps;

/// <summary>
/// Handles the app store PDA program: shows what the station's app server offers and downloads it into the PDA.
/// </summary>
public sealed partial class AppStoreCartridgeSystem : EntitySystem
{
    [Dependency] private CartridgeLoaderSystem _cartridgeLoader = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private PdaAppServerSystem _servers = default!;
    [Dependency] private SharedPdaSystem _pda = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    /// <summary>
    /// Programs whose UI gets refreshed in the tick after the given one. The PDA has a single UI state per tick,
    /// so refreshing right away would drop the state the PDA itself sends for the same change.
    /// </summary>
    private readonly Dictionary<EntityUid, GameTick> _refreshQueue = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AppStoreCartridgeComponent, CartridgeUiReadyEvent>(OnUiReady);
        SubscribeLocalEvent<AppStoreCartridgeComponent, CartridgeMessageEvent>(OnUiMessage);
        SubscribeLocalEvent<PdaMemorySlotComponent, EntInsertedIntoContainerMessage>(OnPdaInserted);
        SubscribeLocalEvent<PdaMemorySlotComponent, EntRemovedFromContainerMessage>(OnPdaRemoved);
        SubscribeLocalEvent<PdaAppServersChangedEvent>(OnServersChanged);
    }

    private void OnUiReady(Entity<AppStoreCartridgeComponent> ent, ref CartridgeUiReadyEvent args)
    {
        ent.Comp.Error = null;
        UpdateUiState(ent, args.Loader);
    }

    private void OnUiMessage(EntityUid uid, AppStoreCartridgeComponent component, CartridgeMessageEvent args)
    {
        Entity<AppStoreCartridgeComponent> ent = (uid, component);
        if (!TryComp<CartridgeLoaderComponent>(GetEntity(args.LoaderUid), out var loaderComp))
            return;

        Entity<CartridgeLoaderComponent> loader = (GetEntity(args.LoaderUid), loaderComp);
        switch (args)
        {
            case AppStoreDownloadMessage download:
                component.Error = TryStartDownload(ent, loader, download.App, args.Actor);
                break;

            case AppStoreCancelMessage:
                component.Error = null;
                RemComp<AppStoreDownloadComponent>(ent);
                break;

            default:
                return;
        }

        UpdateUiState(ent, loader);
    }

    private void OnPdaInserted(Entity<PdaMemorySlotComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        QueueRefresh(ent);
    }

    private void OnPdaRemoved(Entity<PdaMemorySlotComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (TerminatingOrDeleted(ent))
            return;

        // The PDA only refreshes by itself when its own slots are emptied.
        if (args.Container.ID == PdaMemorySlotComponent.SlotId)
            _pda.UpdatePdaUi(ent);

        QueueRefresh(ent);
    }

    private void OnServersChanged(ref PdaAppServersChangedEvent args)
    {
        var query = EntityQueryEnumerator<AppStoreCartridgeComponent, CartridgeComponent>();
        while (query.MoveNext(out _, out _, out var cartridge))
        {
            if (cartridge.LoaderUid is { } loader)
                QueueRefresh(loader);
        }

        // Check downloads right away, or an outage shorter than the check interval would go unnoticed.
        var downloads = EntityQueryEnumerator<AppStoreDownloadComponent>();
        while (downloads.MoveNext(out _, out var download))
        {
            download.NextCheck = _timing.CurTime;
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        ProcessRefreshes();

        var curTime = _timing.CurTime;
        var query = EntityQueryEnumerator<AppStoreDownloadComponent, AppStoreCartridgeComponent, CartridgeComponent>();
        while (query.MoveNext(out var uid, out var download, out var app, out var cartridge))
        {
            if (curTime < download.NextCheck && curTime < download.EndTime)
                continue;

            download.NextCheck = curTime + download.CheckInterval;

            if (cartridge.LoaderUid is not { } loader || !TryComp<CartridgeLoaderComponent>(loader, out var loaderComp))
            {
                RemComp<AppStoreDownloadComponent>(uid);
                continue;
            }

            if (!_servers.TryGetServer(loader, out var server)
                || server.Value.Owner != download.Server
                || !_servers.TryGetApp(server.Value, download.App, out _))
            {
                FinishDownload((uid, app), (loader, loaderComp), download.App, "app-store-error-connection-lost");
                continue;
            }

            if (curTime < download.EndTime)
                continue;

            FinishDownload((uid, app), (loader, loaderComp), download.App, Install((loader, loaderComp), download.App));
        }
    }

    private LocId? TryStartDownload(Entity<AppStoreCartridgeComponent> ent, Entity<CartridgeLoaderComponent> loader, EntProtoId app, EntityUid user)
    {
        if (HasComp<AppStoreDownloadComponent>(ent))
            return "app-store-error-busy";

        // The prototype comes from the network, so it's only used to look up what the server really has.
        if (!_servers.TryGetServer(loader, out var server) || !_servers.TryGetApp(server.Value, app, out var offered))
            return "app-store-error-unavailable";

        if (_cartridgeLoader.IsInstalled(loader, app))
            return "app-store-error-installed";

        if (!_servers.CanDownload(CompOrNull<PdaComponent>(loader)?.ContainedId, offered.Value.Comp))
            return "app-store-error-access";

        if (!_cartridgeLoader.HasDiskSpaceFor(loader.AsNullable(), app))
            return "app-store-error-space";

        var curTime = _timing.CurTime;
        var download = AddComp<AppStoreDownloadComponent>(ent);
        download.App = app;
        download.Server = server.Value;
        download.StartTime = curTime;
        download.EndTime = curTime + TimeSpan.FromSeconds(offered.Value.Comp.Size / ent.Comp.DownloadSpeed);
        download.NextCheck = curTime + download.CheckInterval;

        _adminLog.Add(LogType.Action, LogImpact.Low,
            $"{ToPrettyString(user):player} started downloading {app} to {ToPrettyString(loader):pda}");
        return null;
    }

    private LocId? Install(Entity<CartridgeLoaderComponent> loader, EntProtoId app)
    {
        // Both could have changed during the download, by installing a cartridge.
        if (_cartridgeLoader.IsInstalled(loader, app))
            return "app-store-error-installed";

        return _cartridgeLoader.InstallProgram(loader, app) ? null : "app-store-error-space";
    }

    private void FinishDownload(Entity<AppStoreCartridgeComponent> ent, Entity<CartridgeLoaderComponent> loader, EntProtoId app, LocId? error)
    {
        RemComp<AppStoreDownloadComponent>(ent);
        ent.Comp.Error = error;
        QueueRefresh(loader);

        // Whoever is looking at the store sees the result there.
        if (IsStoreOpen(ent, loader))
            return;

        var name = GetProgramName(app);
        _cartridgeLoader.SendNotification(loader,
            Loc.GetString(Comp<CartridgeComponent>(ent).ProgramName),
            error == null
                ? Loc.GetString("app-store-notification-finished", ("app", name))
                : Loc.GetString("app-store-notification-failed", ("app", name)));
    }

    private string GetProgramName(EntProtoId app)
    {
        return _proto.TryIndex(app, out var proto) && proto.TryComp<CartridgeComponent>(out var cartridge, Factory)
            ? Loc.GetString(cartridge.ProgramName)
            : app.Id;
    }

    private bool IsStoreOpen(EntityUid program, Entity<CartridgeLoaderComponent> loader)
    {
        return loader.Comp.ActiveProgram == program && _ui.IsUiOpen(loader.Owner, loader.Comp.UiKey);
    }

    private void QueueRefresh(EntityUid loader)
    {
        if (_cartridgeLoader.TryGetProgram<AppStoreCartridgeComponent>(loader) is { } program
            && IsStoreOpen(program, (loader, Comp<CartridgeLoaderComponent>(loader))))
            _refreshQueue[program] = _timing.CurTick;
    }

    private void ProcessRefreshes()
    {
        if (_refreshQueue.Count == 0)
            return;

        foreach (var (program, tick) in _refreshQueue)
        {
            if (tick >= _timing.CurTick)
                continue;

            _refreshQueue.Remove(program);

            if (TryComp<AppStoreCartridgeComponent>(program, out var app)
                && CompOrNull<CartridgeComponent>(program)?.LoaderUid is { } loader
                && TryComp<CartridgeLoaderComponent>(loader, out var loaderComp)
                && IsStoreOpen(program, (loader, loaderComp)))
                UpdateUiState((program, app), (loader, loaderComp));
        }
    }

    private void UpdateUiState(Entity<AppStoreCartridgeComponent> ent, Entity<CartridgeLoaderComponent> loader)
    {
        var connected = _servers.TryGetServer(loader, out var server);
        var apps = connected
            ? _servers.GetApps(server!.Value)
                .Select(app =>
                {
                    EntProtoId proto = Prototype(app)!.ID;
                    return new AppStoreEntry(proto, app.Comp.Size, GetStatus(loader, proto, app.Comp));
                })
                .ToList()
            : new List<AppStoreEntry>();

        var state = new AppStoreUiState(connected, apps, _cartridgeLoader.UsedDiskSpace(loader), _cartridgeLoader.GetDiskSpace(loader.AsNullable()))
        {
            Error = ent.Comp.Error,
        };

        if (TryComp<AppStoreDownloadComponent>(ent, out var download))
            state.Download = new AppStoreDownload(download.App, download.StartTime, download.EndTime);

        _cartridgeLoader.UpdateCartridgeUiState(loader, state);
    }

    private AppStoreEntryStatus GetStatus(Entity<CartridgeLoaderComponent> loader, EntProtoId proto, PdaAppComponent app)
    {
        if (_cartridgeLoader.IsInstalled(loader, proto))
            return AppStoreEntryStatus.Installed;

        if (!_servers.CanDownload(CompOrNull<PdaComponent>(loader)?.ContainedId, app))
            return AppStoreEntryStatus.NoAccess;

        return _cartridgeLoader.HasDiskSpaceFor(loader.AsNullable(), proto)
            ? AppStoreEntryStatus.Available
            : AppStoreEntryStatus.NoSpace;
    }
}
