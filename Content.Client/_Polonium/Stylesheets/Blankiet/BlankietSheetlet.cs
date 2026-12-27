using Content.Client._Polonium.UserInterface.Controls;
using Content.Client.Stylesheets;
using Content.Client.Stylesheets.Stylesheets;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using static Content.Client.Stylesheets.StylesheetHelpers;

namespace Content.Client._Polonium.Stylesheets.Blankiet;

/// <summary>
/// The Blankiet style, applied only to controls with its <see cref="BlankietStyleClass"/> classes.
/// </summary>
[CommonSheetlet]
public sealed class BlankietSheetlet : Sheetlet<NanotrasenStylesheet>
{
    private const float ControlHeight = 30;
    private const float StubStripe = 3;

    public override StyleRule[] GetRules(NanotrasenStylesheet sheet, object config)
    {
        var rules = new List<StyleRule>
        {
            // Panels
            E<PanelContainer>().Class(BlankietStyleClass.Desk).Panel(new StyleBoxFlat(BlankietColors.Desk)),
            E<PanelContainer>().Class(BlankietStyleClass.Rule).Panel(Line(BlankietColors.Border)).MinHeight(1),
            E<PanelContainer>().Class(BlankietStyleClass.Stub).Panel(StubBox(BlankietColors.Stamp)),
            E<PanelContainer>().Class(BlankietStyleClass.Paper).Panel(PaperBox()),
            E<PanelContainer>().Class(BlankietStyleClass.PaperRule).Panel(Line(BlankietColors.Ink)).MinHeight(2),
            E<PanelContainer>().Class(BlankietStyleClass.PaperDots).Panel(new StyleBoxDotted { DotColor = BlankietColors.InkDots }).MinHeight(1),
            E<PanelContainer>().Class(BlankietStyleClass.BankCard).Panel(BankCardBox()),
            E<PanelContainer>().Class(BlankietStyleClass.BankRule).Panel(Line(BlankietColors.Border)).MinHeight(2),
        };

        // Labels on the desk
        AddTextRules(rules, BlankietStyleClass.Heading, BlankietFonts.Strong(ResCache), BlankietColors.Text);
        AddTextRules(rules, BlankietStyleClass.Muted, BlankietFonts.Text(ResCache, BlankietFonts.SmallSize), BlankietColors.TextMuted);
        AddTextRules(rules, BlankietStyleClass.Positive, BlankietFonts.Text(ResCache), BlankietColors.Positive);
        AddTextRules(rules, BlankietStyleClass.Negative, BlankietFonts.Text(ResCache), BlankietColors.Negative);
        AddTextRules(rules, BlankietStyleClass.Mono, BlankietFonts.Mono(ResCache), BlankietColors.Text);
        AddTextRules(rules, BlankietStyleClass.Body, BlankietFonts.Text(ResCache), BlankietColors.Text);

        // Labels on paper
        AddTextRules(rules, BlankietStyleClass.PaperTitle, BlankietFonts.Heavy(ResCache, BlankietFonts.TitleSize), BlankietColors.Ink);
        AddTextRules(rules, BlankietStyleClass.PaperCaption, BlankietFonts.Text(ResCache, BlankietFonts.SmallSize), BlankietColors.InkMuted);
        AddTextRules(rules, BlankietStyleClass.PaperTyped, BlankietFonts.Mono(ResCache), BlankietColors.Ink);
        AddTextRules(rules, BlankietStyleClass.PaperFigure, BlankietFonts.Heavy(ResCache, BlankietFonts.AmountSize), BlankietColors.Ink);

        // Bank labels
        AddTextRules(rules, BlankietStyleClass.Balance, BlankietFonts.Heavy(ResCache, BlankietFonts.AmountSize), BlankietColors.BankText);
        AddTextRules(rules, BlankietStyleClass.BankCardCaption, BlankietFonts.Text(ResCache, BlankietFonts.SmallSize), BlankietColors.BankCardMuted);
        AddTextRules(rules, BlankietStyleClass.BankCardNumber, BlankietFonts.Figures(ResCache), BlankietColors.BankCardMuted);
        AddTextRules(rules, BlankietStyleClass.BankCardName, BlankietFonts.Strong(ResCache), BlankietColors.BankText);
        AddTextRules(rules, BlankietStyleClass.BankFigure, BlankietFonts.Figures(ResCache), BlankietColors.Text);
        AddTextRules(rules, BlankietStyleClass.MoneyIn, BlankietFonts.Figures(ResCache), BlankietColors.MoneyIn);
        AddTextRules(rules, BlankietStyleClass.MoneyOut, BlankietFonts.Figures(ResCache), BlankietColors.MoneyOut);

        AddFieldRules(rules);
        AddButtonRules(rules, BlankietStyleClass.ButtonPrimary, BlankietColors.Ink,
            Rounded(BlankietColors.Paper),
            Rounded(BlankietColors.PaperHovered),
            Rounded(BlankietColors.PaperPressed),
            Rounded(Color.InterpolateBetween(BlankietColors.Desk, BlankietColors.Paper, 0.35f)));
        AddButtonRules(rules, BlankietStyleClass.ButtonSecondary, BlankietColors.Text,
            Rounded(BlankietColors.Card, BlankietColors.BorderStrong),
            Rounded(BlankietColors.CardHovered, BlankietColors.BorderStrong),
            Rounded(BlankietColors.CardPressed, BlankietColors.BorderStrong),
            Rounded(BlankietColors.Desk, BlankietColors.Border));
        AddButtonRules(rules, BlankietStyleClass.ButtonBank, BlankietColors.BankText,
            Rounded(BlankietColors.Bank),
            Rounded(BlankietColors.BankHovered),
            Rounded(BlankietColors.BankPressed),
            Rounded(Color.InterpolateBetween(BlankietColors.Desk, BlankietColors.Bank, 0.35f)));
        AddRowRules(rules);
        AddTabRules(rules);

        return rules.ToArray();
    }

    // Rich text labels get the same font, for text that has to wrap. They ignore the font color from styles,
    // so their color is passed to RichTextLabel.SetMessage.
    private static void AddTextRules(List<StyleRule> rules, string styleClass, Font font, Color color)
    {
        rules.AddRange([
            E<Label>().Class(styleClass).Font(font).FontColor(color),
            E<RichTextLabel>().Class(styleClass).Font(font),
        ]);
    }

    private void AddFieldRules(List<StyleRule> rules)
    {
        rules.AddRange([
            E<LineEdit>().Class(BlankietStyleClass.Field)
                .Prop(LineEdit.StylePropertyStyleBox, Rounded(BlankietColors.Card, BlankietColors.Border, 8))
                .Font(BlankietFonts.Text(ResCache))
                .FontColor(BlankietColors.Text)
                .MinHeight(ControlHeight),
            E<LineEdit>().Class(BlankietStyleClass.Field).Pseudo(BlankietLineEdit.StylePseudoClassFocus)
                .Prop(LineEdit.StylePropertyStyleBox, Rounded(BlankietColors.Card, BlankietColors.BorderFocused, 8)),
            E<LineEdit>().Class(BlankietStyleClass.Field).Pseudo(LineEdit.StylePseudoClassPlaceholder)
                .FontColor(BlankietColors.Placeholder),
            E<LineEdit>().Class(BlankietStyleClass.Field).Class(BlankietStyleClass.BankField).Pseudo(BlankietLineEdit.StylePseudoClassFocus)
                .Prop(LineEdit.StylePropertyStyleBox, Rounded(BlankietColors.Card, BlankietColors.Bank, 8)),
        ]);
    }

    private void AddRowRules(List<StyleRule> rules)
    {
        // A plain container button has no "button" class, unlike Button, so these rules don't ask for it.
        rules.AddRange([
            RowRule().PseudoNormal().Box(Row(BlankietColors.Card)),
            RowRule().PseudoHovered().Box(Row(BlankietColors.CardHovered, BlankietColors.Bank)),
            RowRule().PseudoPressed().Box(Row(BlankietColors.CardPressed, BlankietColors.Bank)),
            RowRule().PseudoDisabled().Box(Row(BlankietColors.Desk)),
        ]);
    }

    private void AddTabRules(List<StyleRule> rules)
    {
        var idle = TabBox(Color.Transparent);
        var open = TabBox(BlankietColors.Bank);

        rules.AddRange([
            TabRule(false).MinHeight(ControlHeight),
            TabRule(false).PseudoNormal().Box(idle).Modulate(Color.White),
            TabRule(false).PseudoHovered().Box(idle).Modulate(Color.White),
            TabRule(false).PseudoPressed().Box(idle).Modulate(Color.White),
            TabRule(false).ParentOf(E<Label>()).Font(BlankietFonts.Strong(ResCache)).FontColor(BlankietColors.TextMuted),
            TabRule(false).PseudoHovered().ParentOf(E<Label>()).FontColor(BlankietColors.Text),
            TabRule(true).PseudoNormal().Box(open),
            TabRule(true).PseudoHovered().Box(open),
            TabRule(true).PseudoPressed().Box(open),
            TabRule(true).ParentOf(E<Label>()).FontColor(BlankietColors.Text),
        ]);
    }

    private static MutableSelectorElement TabRule(bool open)
    {
        var rule = E<Button>().Class(ContainerButton.StyleClassButton).Class(BlankietStyleClass.BankTab);
        return open ? rule.Class(BlankietStyleClass.BankTabOpen) : rule;
    }

    private static MutableSelectorElement RowRule()
    {
        return E<ContainerButton>().Class(BlankietStyleClass.BankRow);
    }

    private void AddButtonRules(
        List<StyleRule> rules,
        string styleClass,
        Color textColor,
        StyleBox normal,
        StyleBox hovered,
        StyleBox pressed,
        StyleBox disabled)
    {
        var disabledText = textColor.WithAlpha(0.5f);

        // The "button" class keeps these rules more specific than the Nano ones, which tint every button.
        // Option buttons get the same look, for dropdowns next to Blankiet buttons.
        // Selectors change in place, so every rule builds its own.
        foreach (var button in new Func<MutableSelectorElement>[] { () => ButtonRule<Button>(styleClass), () => ButtonRule<OptionButton>(styleClass) })
        {
            rules.AddRange([
                button().MinHeight(ControlHeight),
                button().PseudoNormal().Box(normal).Modulate(Color.White),
                button().PseudoHovered().Box(hovered).Modulate(Color.White),
                button().PseudoPressed().Box(pressed).Modulate(Color.White),
                button().PseudoDisabled().Box(disabled).Modulate(Color.White),
                button().ParentOf(E<Label>()).Font(BlankietFonts.Strong(ResCache)).FontColor(textColor),
                button().PseudoDisabled().ParentOf(E<Label>()).FontColor(disabledText),
            ]);
        }
    }

    private static MutableSelectorElement ButtonRule<T>(string styleClass) where T : ContainerButton
    {
        return E<T>().Class(ContainerButton.StyleClassButton).Class(styleClass);
    }

    private static StyleBoxRounded Rounded(Color background, Color? border = null, float horizontalMargin = 12)
    {
        var box = new StyleBoxRounded
        {
            BackgroundColor = background,
            BorderColor = border ?? background,
            BorderThickness = border == null ? 0 : 1,
        };
        box.SetContentMarginOverride(StyleBox.Margin.Horizontal, horizontalMargin);
        box.SetContentMarginOverride(StyleBox.Margin.Vertical, 4);
        return box;
    }

    private static StyleBoxRounded BankCardBox()
    {
        var box = new StyleBoxRounded
        {
            BackgroundColor = BlankietColors.BankCard,
            BorderColor = BlankietColors.BankCardBorder,
            BorderThickness = 1,
            Radius = 8,
        };
        box.SetContentMarginOverride(StyleBox.Margin.Horizontal, 16);
        box.SetContentMarginOverride(StyleBox.Margin.Vertical, 12);
        return box;
    }

    /// <summary>
    /// A tab: no background, a 2 px line along the bottom, transparent unless the tab is open.
    /// </summary>
    private static StyleBoxFlat TabBox(Color underline)
    {
        var box = new StyleBoxFlat
        {
            BackgroundColor = Color.Transparent,
            BorderColor = underline,
            BorderThickness = new Thickness(0, 0, 0, 2),
        };
        box.SetContentMarginOverride(StyleBox.Margin.Horizontal, 8);
        box.SetContentMarginOverride(StyleBox.Margin.Vertical, 4);
        return box;
    }

    private static StyleBoxFlat Row(Color background, Color? border = null)
    {
        var box = new StyleBoxFlat
        {
            BackgroundColor = background,
            BorderColor = border ?? background,
            BorderThickness = new Thickness(border == null ? 0 : 1),
        };
        box.SetContentMarginOverride(StyleBox.Margin.Horizontal, 8);
        box.SetContentMarginOverride(StyleBox.Margin.Vertical, 4);
        return box;
    }

    private static StyleBoxFlat Line(Color color)
    {
        return new StyleBoxFlat(color);
    }

    private static StyleBoxFlat StubBox(Color stripe)
    {
        var box = new StyleBoxFlat
        {
            BackgroundColor = BlankietColors.Card,
            BorderColor = stripe,
            BorderThickness = new Thickness(StubStripe, 0, 0, 0),
        };
        box.SetContentMarginOverride(StyleBox.Margin.Left, StubStripe + 7);
        box.SetContentMarginOverride(StyleBox.Margin.Right, 8);
        box.SetContentMarginOverride(StyleBox.Margin.Vertical, 5);
        return box;
    }

    private static StyleBoxPaper PaperBox()
    {
        var box = new StyleBoxPaper
        {
            PaperColor = BlankietColors.Paper,
            HoleColor = BlankietColors.Desk,
        };
        box.SetContentMarginOverride(StyleBox.Margin.Top, 16);
        box.SetContentMarginOverride(StyleBox.Margin.Horizontal, 14);
        box.SetContentMarginOverride(StyleBox.Margin.Bottom, 12);
        return box;
    }
}
