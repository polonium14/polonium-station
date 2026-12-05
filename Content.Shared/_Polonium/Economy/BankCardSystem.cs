using Content.Shared.Examine;

namespace Content.Shared._Polonium.Economy;

/// <summary>
/// Links ID cards to personal bank accounts and shows the account number on close examination,
/// so others know where to send a payment.
/// </summary>
public sealed class BankCardSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BankCardComponent, ExaminedEvent>(OnExamined);
    }

    private void OnExamined(Entity<BankCardComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        args.PushMarkup(Loc.GetString("bank-card-examine-account", ("number", ent.Comp.AccountNumber)));
    }

    /// <summary>
    /// Makes the card open the given account, replacing any account it opened before.
    /// </summary>
    public void SetAccount(EntityUid card, int accountNumber)
    {
        var comp = EnsureComp<BankCardComponent>(card);
        comp.AccountNumber = accountNumber;
        Dirty(card, comp);
    }

    /// <summary>
    /// Stops the card from opening any account.
    /// </summary>
    public void ClearAccount(EntityUid card)
    {
        RemComp<BankCardComponent>(card);
    }
}
