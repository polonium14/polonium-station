using Content.Client.Message;
using Content.Shared._Polonium.Economy;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Utility;

namespace Content.Client._Polonium.Economy.UI;

/// <summary>
/// One line of a personal account's history on the accounting console. NanoBank and the ATM use <see cref="BankRows"/>.
/// </summary>
public static class PersonalBankHistoryRow
{
    public static Control Create(PersonalBankTransaction entry)
    {
        var row = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            HorizontalExpand = true,
            Margin = new Thickness(0, 2),
        };

        row.AddChild(new Label
        {
            Text = FormatTime(entry.Time),
            Margin = new Thickness(0, 0, 8, 0),
        });

        var description = new RichTextLabel { HorizontalExpand = true };
        description.SetMarkup(Describe(entry));
        row.AddChild(description);

        if (entry.Amount != 0)
        {
            var amount = new RichTextLabel();
            amount.SetMarkup(Loc.GetString("nanobank-history-amount", ("amount", entry.Amount), ("positive", entry.Amount > 0)));
            row.AddChild(amount);
        }

        return row;
    }

    /// <summary>
    /// What happened, as markup.
    /// </summary>
    public static string Describe(PersonalBankTransaction entry)
    {
        return Loc.GetString(GetDescriptionLocId(entry.Kind),
            ("counterparty", FormattedMessage.EscapeText(entry.Counterparty ?? string.Empty)),
            ("percent", entry.Percent));
    }

    /// <summary>
    /// Round time as hours and minutes.
    /// </summary>
    public static string FormatTime(TimeSpan time)
    {
        return time.ToString(@"hh\:mm");
    }

    private static LocId GetDescriptionLocId(PersonalBankTransactionKind kind)
    {
        return kind switch
        {
            PersonalBankTransactionKind.Opened => "nanobank-history-opened",
            PersonalBankTransactionKind.Salary => "nanobank-history-salary",
            PersonalBankTransactionKind.SalaryMissed => "nanobank-history-salary-missed",
            PersonalBankTransactionKind.TransferIn => "nanobank-history-transfer-in",
            PersonalBankTransactionKind.TransferOut => "nanobank-history-transfer-out",
            PersonalBankTransactionKind.CashDeposit => "nanobank-history-cash-deposit",
            PersonalBankTransactionKind.CashWithdrawal => "nanobank-history-cash-withdrawal",
            PersonalBankTransactionKind.CardLinked => "nanobank-history-card-linked",
            PersonalBankTransactionKind.PinLockout => "nanobank-history-pin-lockout",
            PersonalBankTransactionKind.AdminAdjustment => "nanobank-history-admin",
            PersonalBankTransactionKind.Purchase => "nanobank-history-purchase",
            PersonalBankTransactionKind.PrivateOrder => "nanobank-history-private-order",
            PersonalBankTransactionKind.SalaryChanged => "nanobank-history-salary-changed",
            PersonalBankTransactionKind.Frozen => "nanobank-history-frozen",
            PersonalBankTransactionKind.Unfrozen => "nanobank-history-unfrozen",
            PersonalBankTransactionKind.Advance => "nanobank-history-advance",
            PersonalBankTransactionKind.AdvanceRepaid => "nanobank-history-advance-repaid",
            PersonalBankTransactionKind.FineIssued => "nanobank-history-fine-issued",
            PersonalBankTransactionKind.FinePaid => "nanobank-history-fine-paid",
            PersonalBankTransactionKind.FineCancelled => "nanobank-history-fine-cancelled",
            PersonalBankTransactionKind.CardPayment => "nanobank-history-card-payment",
            PersonalBankTransactionKind.CardSale => "nanobank-history-card-sale",
            PersonalBankTransactionKind.FineExpired => "nanobank-history-fine-expired",
            PersonalBankTransactionKind.AdminUnlock => "nanobank-history-admin-unlock",
            PersonalBankTransactionKind.IntakeBonus => "nanobank-history-intake-bonus",
            PersonalBankTransactionKind.Bonus => "nanobank-history-bonus",
            PersonalBankTransactionKind.ContractPosted => "nanobank-history-contract-posted",
            PersonalBankTransactionKind.ContractRefunded => "nanobank-history-contract-refunded",
            PersonalBankTransactionKind.ContractReward => "nanobank-history-contract-reward",
            _ => "nanobank-history-unknown",
        };
    }
}
