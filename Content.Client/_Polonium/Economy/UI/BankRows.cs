using Content.Client._Polonium.Stylesheets.Blankiet;
using Content.Shared._Polonium.Economy;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Utility;

namespace Content.Client._Polonium.Economy.UI;

/// <summary>
/// List entries of a personal account in the Blankiet bank style, the same in NanoBank and at the ATM.
/// </summary>
public static class BankRows
{
    /// <summary>
    /// Replaces the contents of <paramref name="container"/> with the history, newest first as given.
    /// </summary>
    public static void FillHistory(BoxContainer container, List<PersonalBankTransaction> history)
    {
        container.RemoveAllChildren();
        if (history.Count == 0)
        {
            container.AddChild(new Label
            {
                Text = Loc.GetString("nanobank-history-empty"),
                StyleClasses = { BlankietStyleClass.Muted },
            });
        }

        foreach (var entry in history)
        {
            container.AddChild(CreateHistoryRow(entry));
        }
    }

    /// <summary>
    /// A history line: time, what happened and the amount, green when money came in and red when it went out.
    /// </summary>
    public static Control CreateHistoryRow(PersonalBankTransaction entry)
    {
        var row = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            HorizontalExpand = true,
            SeparationOverride = 8,
        };

        // Time and amount in figures of equal width, so both columns line up down the list.
        row.AddChild(new Label
        {
            Text = PersonalBankHistoryRow.FormatTime(entry.Time),
            StyleClasses = { BlankietStyleClass.BankFigure },
            FontColorOverride = BlankietColors.TextMuted,
            VerticalAlignment = Control.VAlignment.Top,
        });

        var description = new RichTextLabel { HorizontalExpand = true, StyleClasses = { BlankietStyleClass.Body } };
        description.SetMessage(FormattedMessage.FromMarkupOrThrow(PersonalBankHistoryRow.Describe(entry)), BlankietColors.Text);
        row.AddChild(description);

        if (entry.Amount != 0)
        {
            row.AddChild(new Label
            {
                Text = Loc.GetString("nanobank-history-signed-amount", ("amount", entry.Amount), ("positive", entry.Amount > 0)),
                StyleClasses = { entry.Amount > 0 ? BlankietStyleClass.MoneyIn : BlankietStyleClass.MoneyOut },
                VerticalAlignment = Control.VAlignment.Top,
            });
        }

        return row;
    }

    /// <summary>
    /// An amount in a list: the figure in digits of equal width, so amounts line up, and the currency quieter after it.
    /// </summary>
    public static Control CreateAmount(int amount, string figureStyleClass)
    {
        var box = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = 4,
            VerticalAlignment = Control.VAlignment.Center,
        };
        box.AddChild(new Label
        {
            Text = amount.ToString(),
            StyleClasses = { figureStyleClass },
            VerticalAlignment = Control.VAlignment.Center,
        });
        box.AddChild(new Label
        {
            Text = Loc.GetString("nanobank-currency"),
            StyleClasses = { BlankietStyleClass.Muted },
            VerticalAlignment = Control.VAlignment.Center,
        });
        return box;
    }

    /// <summary>
    /// An unpaid fine: the amount in red with a pay button, and below it the reason, the issuer and the deadline.
    /// </summary>
    public static Control CreateFineStub(FineEntry fine, Action<int> onPay)
    {
        var top = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, SeparationOverride = 8 };
        top.AddChild(new Label
        {
            Text = Loc.GetString("nanobank-amount", ("amount", fine.Amount)),
            StyleClasses = { BlankietStyleClass.MoneyOut },
            HorizontalExpand = true,
            VerticalAlignment = Control.VAlignment.Center,
        });

        var pay = new Button
        {
            Text = Loc.GetString("nanobank-fine-pay"),
            StyleClasses = { BlankietStyleClass.ButtonBank },
        };
        var id = fine.Id;
        pay.OnPressed += _ => onPay(id);
        top.AddChild(pay);

        var details = new RichTextLabel { StyleClasses = { BlankietStyleClass.Muted } };
        details.SetMessage(FormattedMessage.FromUnformatted(Loc.GetString("nanobank-fine-details",
                ("reason", fine.Reason),
                ("issuer", fine.IssuedBy),
                ("deadline", PersonalBankHistoryRow.FormatTime(fine.Deadline)))),
            BlankietColors.TextMuted);

        var column = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 2 };
        column.AddChild(top);
        column.AddChild(details);

        var stub = new PanelContainer { StyleClasses = { BlankietStyleClass.Stub } };
        stub.AddChild(column);
        return stub;
    }
}
