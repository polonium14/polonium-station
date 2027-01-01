using Content.Client.Stylesheets;
using Content.Shared._Polonium.Exodrone;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._Polonium.Exodrone;

/// <summary>
/// Parts shared by the consoles of exploration drones and scanner dishes.
/// </summary>
public static class ExodroneUiHelpers
{
    public static string FormatTime(TimeSpan time)
    {
        var seconds = Math.Max((int) Math.Ceiling(time.TotalSeconds), 0);
        return $"{seconds / 60}:{seconds % 60:00}";
    }

    public static void UpdateProgress(ProgressBar bar, Label label, TimeSpan start, TimeSpan end, TimeSpan now)
    {
        var length = (end - start).TotalSeconds;
        bar.Value = length <= 0 ? 1f : Math.Clamp((float) ((now - start).TotalSeconds / length), 0f, 1f);
        label.Text = Loc.GetString("exodrone-ui-time-left", ("time", FormatTime(end - now)));
    }

    public static string GetSiteText(ExodroneSiteInfo site)
    {
        var text = $"{site.Coordinates}, {Loc.GetString("exodrone-ui-distance", ("distance", site.Distance))}\n{site.Description}";
        return site.PointScanned ? $"{text}\n{GetBandText(site)}" : text;
    }

    public static string GetBandText(ExodroneSiteInfo site)
    {
        var lines = new List<string>();
        for (var i = 0; i < site.Bands.Length; i++)
        {
            if (site.Bands[i] <= 0)
                continue;

            var key = (ExodroneBand) i switch
            {
                ExodroneBand.Plasma => "exodrone-ui-band-plasma",
                ExodroneBand.Life => "exodrone-ui-band-life",
                ExodroneBand.Technology => "exodrone-ui-band-technology",
                ExodroneBand.Radiation => "exodrone-ui-band-radiation",
                _ => "exodrone-ui-band-density",
            };
            lines.Add(Loc.GetString(key, ("value", site.Bands[i])));
        }

        return lines.Count == 0 ? Loc.GetString("exodrone-ui-band-none") : string.Join('\n', lines);
    }

    /// <summary>
    /// A framed title with a text below it and a button on the right.
    /// </summary>
    public static Control MakeRow(string title, string text, Button? button)
    {
        var texts = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, HorizontalExpand = true };
        var titleLabel = new RichTextLabel { HorizontalExpand = true, StyleClasses = { StyleClass.LabelKeyText } };
        titleLabel.SetMessage(title);
        texts.AddChild(titleLabel);
        if (text != string.Empty)
        {
            var label = new RichTextLabel { HorizontalExpand = true };
            label.SetMessage(text);
            texts.AddChild(label);
        }

        var row = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal, Margin = new Thickness(6), SeparationOverride = 6 };
        row.AddChild(texts);
        if (button != null)
        {
            button.VerticalAlignment = Control.VAlignment.Center;
            row.AddChild(button);
        }

        var panel = new PanelContainer { StyleClasses = { StyleClass.PanelLight } };
        panel.AddChild(row);
        return panel;
    }
}
