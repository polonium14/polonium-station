using Content.Client._Polonium.Stylesheets.Blankiet;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._Polonium.Economy.UI;

/// <summary>
/// The account balance on a card with a deep blue outline: the caption on the left, the amount in green
/// on the right. Shown by NanoBank and the ATM.
/// </summary>
public sealed class BankBalanceCard : PanelContainer
{
    private readonly Label _amount;

    public BankBalanceCard()
    {
        StyleClasses.Add(BlankietStyleClass.BankCard);

        var row = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal };
        row.AddChild(new Label
        {
            Text = Loc.GetString("nanobank-balance-caption"),
            StyleClasses = { BlankietStyleClass.Muted },
            HorizontalExpand = true,
            VerticalAlignment = VAlignment.Center,
        });

        _amount = new Label
        {
            StyleClasses = { BlankietStyleClass.Balance },
            HorizontalAlignment = HAlignment.Right,
        };
        row.AddChild(_amount);
        AddChild(row);
    }

    public void SetBalance(int balance)
    {
        _amount.Text = Loc.GetString("nanobank-amount", ("amount", balance));
    }
}
