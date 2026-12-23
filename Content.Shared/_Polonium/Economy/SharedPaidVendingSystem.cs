using Content.Shared._Polonium.VendingMachines;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Economy;

/// <summary>
/// Prices of items in paid vending machines. The server charges the user's account before the vend starts.
/// The client never predicts a paid vend, because only the server knows the balance.
/// </summary>
public abstract partial class SharedPaidVendingSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _proto = default!;

    private readonly Dictionary<EntProtoId, int> _prices = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PaidVendingMachineComponent, VendingMachineVendAttemptEvent>(OnVendAttempt);
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(OnPrototypesReloaded);

        LoadPrices();
    }

    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        if (args.WasModified<VendingPriceTierPrototype>())
            LoadPrices();
    }

    private void LoadPrices()
    {
        _prices.Clear();
        foreach (var tier in _proto.EnumeratePrototypes<VendingPriceTierPrototype>())
        {
            foreach (var item in tier.Items)
            {
                if (!_prices.TryAdd(item, tier.Price))
                    Log.Error($"Item {item} is in more than one vending price tier, {tier.ID} is ignored for it.");
            }
        }
    }

    /// <summary>
    /// What the item costs in paid machines, or null if it is free.
    /// </summary>
    public int? GetPrice(EntProtoId item)
    {
        return _prices.TryGetValue(item, out var price) ? price : null;
    }

    /// <summary>
    /// What the item costs in this machine, or null if the machine is free or the item has no price.
    /// </summary>
    public int? GetPrice(Entity<PaidVendingMachineComponent?> machine, EntProtoId item)
    {
        if (!Resolve(machine, ref machine.Comp, false))
            return null;

        return GetPrice(machine.Comp, item);
    }

    /// <summary>
    /// What the item costs in a machine with this component, or null if it is free there.
    /// </summary>
    public int? GetPrice(PaidVendingMachineComponent machine, EntProtoId item)
    {
        return IsFreeIn(machine, item) ? null : GetPrice(item);
    }

    /// <summary>
    /// Whether the machine gives the item away on purpose, whatever it costs elsewhere.
    /// </summary>
    public bool IsFreeIn(PaidVendingMachineComponent machine, EntProtoId item)
    {
        return machine.AllItemsFree || machine.FreeItems.Contains(item);
    }

    private void OnVendAttempt(Entity<PaidVendingMachineComponent> ent, ref VendingMachineVendAttemptEvent args)
    {
        if (args.Cancelled || args.User is not { } user || GetPrice(ent.Comp, args.Item) is not { } price)
            return;

        // the client never predicts a paid vend, see TryPay
        args.Unpredicted = true;
        if (!TryPay(ent, user, args.Item, price))
            args.Cancelled = true;
    }

    /// <summary>
    /// Takes the price from the user's account. Returns false to stop the vend.
    /// </summary>
    protected abstract bool TryPay(Entity<PaidVendingMachineComponent> machine, EntityUid user, EntProtoId item, int price);
}
