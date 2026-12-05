using Content.Shared._Polonium.Economy;
using Robust.Shared.Prototypes;

namespace Content.Client._Polonium.Economy;

/// <inheritdoc/>
public sealed partial class PaidVendingSystem : SharedPaidVendingSystem
{
    /// <summary>
    /// The client doesn't know the balance, so it never predicts a paid vend and waits for the server.
    /// </summary>
    protected override bool TryPay(Entity<PaidVendingMachineComponent> machine, EntityUid user, EntProtoId item, int price)
    {
        return false;
    }
}
