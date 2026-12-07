using Content.Shared.Containers.ItemSlots;

namespace Content.Shared._Polonium.Economy;

/// <summary>
/// Registers the ID card slot of the accounting console on both sides, so inserting a card is predicted.
/// Admin consoles get no slot.
/// </summary>
public abstract partial class SharedAccountingConsoleSystem : EntitySystem
{
    [Dependency] private ItemSlotsSystem _itemSlots = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AccountingConsoleComponent, ComponentInit>(OnComponentInit);
        SubscribeLocalEvent<AccountingConsoleComponent, ComponentRemove>(OnComponentRemove);
    }

    private void OnComponentInit(Entity<AccountingConsoleComponent> ent, ref ComponentInit args)
    {
        // admin consoles take no card
        if (ent.Comp.AdminSignature != null)
            return;

        _itemSlots.AddItemSlot(ent.Owner, AccountingConsoleComponent.IdSlotId, ent.Comp.IdSlot);
    }

    private void OnComponentRemove(Entity<AccountingConsoleComponent> ent, ref ComponentRemove args)
    {
        if (ent.Comp.AdminSignature != null)
            return;

        _itemSlots.RemoveItemSlot(ent.Owner, ent.Comp.IdSlot);
    }

    /// <summary>
    /// Rounds a requested salary multiplier to the console's step and clamps it to its range.
    /// </summary>
    public static float ClampMultiplier(AccountingConsoleComponent console, float multiplier)
    {
        var steps = MathF.Round(multiplier / console.MultiplierStep);
        return Math.Clamp(steps * console.MultiplierStep, console.MinMultiplier, console.MaxMultiplier);
    }
}
