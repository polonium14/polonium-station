using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Client.Guidebook.Controls;
using Content.Client.Guidebook.Richtext;
using Content.Client.UserInterface.ControlExtensions;
using Content.Shared._Polonium.Xenobiology;
using Content.Shared._Polonium.Xenobiology.Crossbreeds;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client._Polonium.Xenobiology.Guidebook;

/// <summary>
/// Shows how to make and use one family of slime crossbreeds and what each colour of it does.
/// </summary>
[UsedImplicitly]
public sealed partial class GuideSlimeCrossesEmbed : BoxContainer, IDocumentTag
{
    [Dependency] private ILogManager _log = default!;
    [Dependency] private IPrototypeManager _prototype = default!;

    public GuideSlimeCrossesEmbed()
    {
        IoCManager.InjectDependencies(this);
        Orientation = LayoutOrientation.Vertical;
        SeparationOverride = 4;
        HorizontalExpand = true;
    }

    public bool TryParseTag(Dictionary<string, string> args, [NotNullWhen(true)] out Control? control)
    {
        control = null;
        if (!args.TryGetValue("Family", out var id) || !_prototype.TryIndex<SlimeCrossFamilyPrototype>(id, out var family))
        {
            _log.GetSawmill("guidebook.slimes").Error("A list of slime crossbreeds needs a Family");
            return false;
        }

        AddChild(MakeText(Loc.GetString(
            "slime-guide-cross-recipe",
            ("breed", Loc.GetString(_prototype.Index(family.Breed).Name)))));
        AddChild(MakeText(Loc.GetString(family.Usage)));

        foreach (var (breed, cross) in family.Crosses.OrderBy(pair => _prototype.Index(pair.Key).Tier))
        {
            AddChild(new SlimeCrossEntry(_prototype.Index(breed), _prototype.Index(cross)));
        }

        control = this;
        return true;
    }

    private static RichTextLabel MakeText(string text)
    {
        var label = new RichTextLabel { HorizontalExpand = true };
        label.SetMessage(FormattedMessage.FromMarkupPermissive(text));
        return label;
    }

    private sealed class SlimeCrossEntry : BoxContainer, ISearchableControl
    {
        public SlimeCrossEntry(SlimeBreedPrototype breed, EntityPrototype cross)
        {
            Orientation = LayoutOrientation.Horizontal;
            SeparationOverride = 8;
            HorizontalExpand = true;

            AddChild(new GuideEntityEmbed(cross.ID, false, false) { VerticalAlignment = VAlignment.Top });

            var text = new BoxContainer { Orientation = LayoutOrientation.Vertical, HorizontalExpand = true };
            AddChild(text);
            text.AddChild(new Label { Text = Loc.GetString(breed.Name), StyleClasses = { "LabelHeading" } });
            text.AddChild(MakeText(cross.Description));
        }

        public bool CheckMatchesSearch(string query)
        {
            return this.ChildrenContainText(query);
        }

        public void SetHiddenState(bool state, string query)
        {
            Visible = CheckMatchesSearch(query) ? state : !state;
        }
    }
}
