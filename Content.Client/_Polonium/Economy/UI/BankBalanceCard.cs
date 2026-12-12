using System.Globalization;
using Content.Client._Polonium.Stylesheets.Blankiet;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Utility;

namespace Content.Client._Polonium.Economy.UI;

/// <summary>
/// The account as a Nanotrasen bank card: the balance in large white figures, the account number, the owner and an
/// optional note such as the next payday. Shown by NanoBank and the ATM.
/// </summary>
public sealed class BankBalanceCard : PanelContainer
{
    private readonly Label _number;
    private readonly Label _amount;
    private readonly Label _owner;
    private readonly RichTextLabel _note;

    public BankBalanceCard()
    {
        StyleClasses.Add(BlankietStyleClass.BankCard);

        var top = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal };
        top.AddChild(new Label
        {
            Text = Loc.GetString("nanobank-balance-caption"),
            StyleClasses = { BlankietStyleClass.BankCardCaption },
            HorizontalExpand = true,
            VerticalAlignment = VAlignment.Center,
        });
        _number = new Label
        {
            StyleClasses = { BlankietStyleClass.BankCardNumber },
            VerticalAlignment = VAlignment.Center,
            Visible = false,
        };
        top.AddChild(_number);

        _amount = new Label { StyleClasses = { BlankietStyleClass.Balance } };
        _owner = new Label
        {
            StyleClasses = { BlankietStyleClass.BankCardName },
            ClipText = true,
            Margin = new Thickness(0, 4, 0, 0),
            Visible = false,
        };
        _note = new RichTextLabel { StyleClasses = { BlankietStyleClass.BankCardCaption }, Visible = false };

        var column = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 4 };
        column.AddChild(top);
        column.AddChild(_amount);
        column.AddChild(_owner);
        column.AddChild(_note);
        AddChild(column);
    }

    public void SetBalance(int balance)
    {
        _amount.Text = Loc.GetString("nanobank-amount", ("amount", balance));
        // Admins can leave an account in debt.
        _amount.FontColorOverride = balance < 0 ? BlankietColors.MoneyOut : null;
    }

    /// <summary>
    /// Shows whose card it is. The number is grouped by three, as printed on a card.
    /// </summary>
    public void SetAccount(string owner, int number)
    {
        _owner.Text = owner;
        _owner.Visible = true;
        _number.Text = number.ToString("000 000", CultureInfo.InvariantCulture);
        _number.Visible = true;
    }

    /// <summary>
    /// A line under the owner, such as the salary and the next payday, or nothing.
    /// </summary>
    public void SetNote(string? text)
    {
        _note.Visible = text != null;
        if (text != null)
            _note.SetMessage(FormattedMessage.FromUnformatted(text), BlankietColors.BankCardMuted);
    }
}
