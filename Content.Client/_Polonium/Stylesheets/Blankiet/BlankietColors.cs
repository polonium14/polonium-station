namespace Content.Client._Polonium.Stylesheets.Blankiet;

/// <summary>
/// Colors of the Blankiet style: a dark service desk, with Nanotrasen paper forms where a document is made or shown.
/// </summary>
public static class BlankietColors
{
    /// <summary>Window background.</summary>
    public static readonly Color Desk = Color.FromHex("#1d1e20");

    /// <summary>Fields, cards and list stubs.</summary>
    public static readonly Color Card = Color.FromHex("#26282b");

    public static readonly Color CardHovered = Color.FromHex("#303236");
    public static readonly Color CardPressed = Color.FromHex("#383a3f");

    /// <summary>Borders of fields and section rules.</summary>
    public static readonly Color Border = Color.FromHex("#393b3f");

    /// <summary>Borders of secondary buttons and hovered fields, a step brighter than <see cref="Border"/>.</summary>
    public static readonly Color BorderStrong = Color.FromHex("#4a4c51");

    /// <summary>Border of the field that has keyboard focus.</summary>
    public static readonly Color BorderFocused = Color.FromHex("#d9d6cf");

    public static readonly Color Text = Color.FromHex("#eeeeea");
    public static readonly Color TextMuted = Color.FromHex("#9a9b9d");
    public static readonly Color Placeholder = Color.FromHex("#6f7073");

    public static readonly Color Positive = Color.FromHex("#7fbf8a");
    public static readonly Color Negative = Color.FromHex("#ff7b72");

    /// <summary>Paper forms and the primary button.</summary>
    public static readonly Color Paper = Color.FromHex("#efebe2");

    public static readonly Color PaperHovered = Color.FromHex("#ffffff");
    public static readonly Color PaperPressed = Color.FromHex("#d9d5cb");

    /// <summary>Text printed or typed on paper.</summary>
    public static readonly Color Ink = Color.FromHex("#1b1b1b");

    /// <summary>Captions of the fields printed on paper.</summary>
    public static readonly Color InkMuted = Color.FromHex("#66645e");

    /// <summary>Dotted lines under filled fields on paper.</summary>
    public static readonly Color InkDots = Color.FromHex("#a6a297");

    /// <summary>Stamps and the stripe of stubs that still need action.</summary>
    public static readonly Color Stamp = Color.FromHex("#c3262c");

    // Bank accents, for NanoBank: the same desk with deep blue in place of paper.

    /// <summary>The bank's main buttons, the open tab and the focused field.</summary>
    public static readonly Color Bank = Color.FromHex("#2753c4");

    public static readonly Color BankHovered = Color.FromHex("#3463da");
    public static readonly Color BankPressed = Color.FromHex("#1f44a3");

    /// <summary>Text on a deep blue button.</summary>
    public static readonly Color BankText = Color.FromHex("#f3f6ff");

    /// <summary>The Nanotrasen bank card: the one rich surface of the bank screens.</summary>
    public static readonly Color BankCard = Color.FromHex("#1c2b55");

    /// <summary>Hairline around the bank card.</summary>
    public static readonly Color BankCardBorder = Color.FromHex("#2f4378");

    /// <summary>Captions and the account number on the bank card.</summary>
    public static readonly Color BankCardMuted = Color.FromHex("#a9b6d8");

    /// <summary>Money coming in.</summary>
    public static readonly Color MoneyIn = Color.FromHex("#4fd187");

    /// <summary>Money going out.</summary>
    public static readonly Color MoneyOut = Color.FromHex("#ff6b62");
}
