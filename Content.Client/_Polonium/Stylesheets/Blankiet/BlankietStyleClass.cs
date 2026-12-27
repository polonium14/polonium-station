namespace Content.Client._Polonium.Stylesheets.Blankiet;

/// <summary>
/// Style classes of the Blankiet style. Controls get its look only through these, so windows without them keep the Nano look.
/// </summary>
public static class BlankietStyleClass
{
    // Panels
    /// <summary>Window background. Put it as the first child of the window's root.</summary>
    public const string Desk = "BlankietDesk";

    /// <summary>1 px rule under a section heading.</summary>
    public const string Rule = "BlankietRule";

    /// <summary>List entry of a document that still needs action, with a red stripe on the left.</summary>
    public const string Stub = "BlankietStub";

    /// <summary>A paper form with holes along its top edge.</summary>
    public const string Paper = "BlankietPaper";

    /// <summary>2 px ink rule under the header of a paper form.</summary>
    public const string PaperRule = "BlankietPaperRule";

    /// <summary>Dotted line under a filled field of a paper form.</summary>
    public const string PaperDots = "BlankietPaperDots";

    // Buttons and fields
    /// <summary>The main action: a light button like paper.</summary>
    public const string ButtonPrimary = "BlankietButtonPrimary";

    /// <summary>Other actions: a dark button with an outline.</summary>
    public const string ButtonSecondary = "BlankietButtonSecondary";

    /// <summary>Text field. Use it on a <see cref="UserInterface.Controls.BlankietLineEdit"/> to show focus.</summary>
    public const string Field = "BlankietField";

    // Labels on the desk
    public const string Heading = "BlankietHeading";

    /// <summary>Field captions, hints and details.</summary>
    public const string Muted = "BlankietMuted";

    public const string Positive = "BlankietPositive";
    public const string Negative = "BlankietNegative";

    /// <summary>Numbers and amounts.</summary>
    public const string Mono = "BlankietMono";

    /// <summary>Running text, such as a history entry, in the interface font.</summary>
    public const string Body = "BlankietBody";

    // Labels on paper
    public const string PaperTitle = "BlankietPaperTitle";
    public const string PaperCaption = "BlankietPaperCaption";

    /// <summary>What was typed into the form.</summary>
    public const string PaperTyped = "BlankietPaperTyped";

    /// <summary>The one large figure of the form, such as the amount due.</summary>
    public const string PaperFigure = "BlankietPaperFigure";

    // Bank accents (NanoBank)
    /// <summary>The Nanotrasen bank card with the balance, see <see cref="Economy.UI.BankBalanceCard"/>.</summary>
    public const string BankCard = "BlankietBankCard";

    /// <summary>Captions on the bank card.</summary>
    public const string BankCardCaption = "BlankietBankCardCaption";

    /// <summary>The account number on the bank card.</summary>
    public const string BankCardNumber = "BlankietBankCardNumber";

    /// <summary>The owner's name on the bank card.</summary>
    public const string BankCardName = "BlankietBankCardName";

    /// <summary>A quiet rule under a section heading or the tabs of the bank, 2 px so it survives a UI scale below 1.</summary>
    public const string BankRule = "BlankietBankRule";

    /// <summary>A tab of the bank: plain text, underlined in deep blue when open. Add <see cref="BankTabOpen"/> to the open one.</summary>
    public const string BankTab = "BlankietBankTab";

    public const string BankTabOpen = "BlankietBankTabOpen";

    /// <summary>The main action of the bank: a deep blue button.</summary>
    public const string ButtonBank = "BlankietButtonBank";

    /// <summary>A clickable list entry, such as a product in the shop, outlined in deep blue under the mouse. Use it on a plain container button.</summary>
    public const string BankRow = "BlankietBankRow";

    /// <summary>Add to <see cref="Field"/> to get a deep blue outline while typing.</summary>
    public const string BankField = "BlankietBankField";

    /// <summary>The large balance on the bank card.</summary>
    public const string Balance = "BlankietBalance";

    /// <summary>An amount or account number of the bank, in figures of equal width.</summary>
    public const string BankFigure = "BlankietBankFigure";

    /// <summary>Money coming in, green.</summary>
    public const string MoneyIn = "BlankietMoneyIn";

    /// <summary>Money going out, red.</summary>
    public const string MoneyOut = "BlankietMoneyOut";
}
