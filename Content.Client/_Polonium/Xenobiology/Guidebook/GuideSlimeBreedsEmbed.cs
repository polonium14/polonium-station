using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Numerics;
using Content.Client._Polonium.Xenobiology.UI;
using Content.Client.Guidebook.Controls;
using Content.Client.Guidebook.Richtext;
using Content.Client.UserInterface.ControlExtensions;
using Content.Shared._Polonium.Xenobiology;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client._Polonium.Xenobiology.Guidebook;

/// <summary>
/// Lists every slime breed of the given tier with its mutations and the reactions of its extract.
/// </summary>
[UsedImplicitly]
public sealed partial class GuideSlimeBreedsEmbed : BoxContainer, IDocumentTag
{
    [Dependency] private IComponentFactory _factory = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private ILogManager _log = default!;

    public GuideSlimeBreedsEmbed()
    {
        IoCManager.InjectDependencies(this);
        Orientation = LayoutOrientation.Vertical;
        SeparationOverride = 8;
        HorizontalExpand = true;
    }

    public bool TryParseTag(Dictionary<string, string> args, [NotNullWhen(true)] out Control? control)
    {
        control = null;
        if (!args.TryGetValue("Tier", out var text) || !int.TryParse(text, out var tier))
        {
            _log.GetSawmill("guidebook.slimes").Error("A list of slime breeds needs a Tier");
            return false;
        }

        foreach (var breed in _prototype.EnumeratePrototypes<SlimeBreedPrototype>()
                     .Where(breed => breed.Tier == tier)
                     .OrderBy(breed => Loc.GetString(breed.Name)))
        {
            AddChild(new SlimeBreedEntry(breed, _prototype, _factory));
        }

        control = this;
        return true;
    }

    private sealed class SlimeBreedEntry : BoxContainer, ISearchableControl
    {
        public SlimeBreedEntry(SlimeBreedPrototype breed, IPrototypeManager prototypes, IComponentFactory factory)
        {
            Orientation = LayoutOrientation.Horizontal;
            SeparationOverride = 8;
            HorizontalExpand = true;

            AddChild(new GuideEntityEmbed(breed.Extract, false, false)
            {
                Scale = new Vector2(2f, 2f),
                VerticalAlignment = VAlignment.Top,
            });

            var text = new BoxContainer { Orientation = LayoutOrientation.Vertical, HorizontalExpand = true };
            AddChild(text);
            text.AddChild(new Label { Text = Loc.GetString(breed.Name), StyleClasses = { "LabelHeading" } });

            var others = breed.Mutations.Where(id => id != breed.ID).ToList();
            var mutations = others.Count == 0
                ? Loc.GetString("slime-guide-no-mutations")
                : Loc.GetString(
                    "slime-guide-mutations",
                    ("breeds", string.Join(", ", others.Select(id => Loc.GetString(prototypes.Index(id).Name)))));
            text.AddChild(MakeLine(FormattedMessage.FromMarkupPermissive(mutations)));

            foreach (var parent in prototypes.EnumeratePrototypes<SlimeBreedPrototype>())
            {
                if (parent.Special is not { } special || special.Breed != breed.ID)
                    continue;

                text.AddChild(MakeLine(FormattedMessage.FromMarkupPermissive(Loc.GetString(
                    "slime-guide-special",
                    ("breed", Loc.GetString(parent.Name)),
                    ("hint", Loc.GetString(special.Hint))))));
            }

            if (!prototypes.Index(breed.Extract).TryGetComponent<SlimeExtractComponent>(out var extract, factory))
                return;

            foreach (var id in extract.Reactions)
            {
                text.AddChild(MakeLine(SlimeReactionText.Format(prototypes, prototypes.Index(id))));
            }
        }

        private static RichTextLabel MakeLine(FormattedMessage message)
        {
            var label = new RichTextLabel { HorizontalExpand = true };
            label.SetMessage(message);
            return label;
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
