using Content.Server.Cargo.Components;
using Content.Server.Cargo.Systems;
using Content.Shared._Polonium.Exodrone;
using Content.Shared.Cargo.Components;
using Content.Shared.Database;
using Content.Shared.Interaction;

namespace Content.Server._Polonium.Exodrone;

public sealed partial class ExodroneSystem
{
    [Dependency] private CargoSystem _cargo = default!;

    private void InitializeTrade()
    {
        SubscribeLocalEvent<ExodroneMarketUnlockedEvent>(OnMarketUnlocked);
        SubscribeLocalEvent<ExodroneTradeChipComponent, AfterInteractEvent>(OnChipInteract);
    }

    private void OnMarketUnlocked(ref ExodroneMarketUnlockedEvent args)
    {
        var query = EntityQueryEnumerator<StationCargoOrderDatabaseComponent>();
        while (query.MoveNext(out var database))
        {
            args.Unlocked |= database.Markets.Contains(args.Market);
        }
    }

    private void OnChipInteract(Entity<ExodroneTradeChipComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || !HasComp<CargoOrderConsoleComponent>(args.Target))
            return;

        args.Handled = true;
        var console = args.Target.Value;
        if (!TryComp<StationCargoOrderDatabaseComponent>(_station.GetOwningStation(console), out var database))
        {
            _popup.PopupEntity(Loc.GetString("exodrone-popup-contract-no-station"), console, args.User);
            return;
        }

        if (database.Markets.Contains(ent.Comp.Market))
        {
            _popup.PopupEntity(Loc.GetString("exodrone-popup-contract-known"), console, args.User);
            return;
        }

        database.Markets.Add(ent.Comp.Market);
        _cargo.UpdateOrders(_station.GetOwningStation(console)!.Value);
        _popup.PopupEntity(Loc.GetString("exodrone-popup-contract-accepted"), console, args.User);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(args.User):player} unlocked cargo market {ent.Comp.Market} with {ToPrettyString(ent)}");
        QueueDel(ent);
    }
}
