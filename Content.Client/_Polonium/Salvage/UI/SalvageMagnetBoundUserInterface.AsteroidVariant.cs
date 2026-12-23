// ReSharper disable CheckNamespace
using Content.Client.Message;
using Content.Shared.Salvage.Magnet;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;

namespace Content.Client.Salvage.UI;

public sealed partial class SalvageMagnetBoundUserInterface
{
    [Dependency] private IPrototypeManager _protoManager = default!;

    private void AddAsteroidVariantRow(OfferingWindowOption option, AsteroidOffering asteroid)
    {
        if (!_protoManager.TryIndex(asteroid.Variant, out var variant) || variant.Label is not { } label)
            return;

        var container = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            HorizontalExpand = true,
        };

        var nameLabel = new Label
        {
            Text = Loc.GetString("salvage-magnet-asteroid-variant"),
            HorizontalAlignment = Control.HAlignment.Left,
        };

        var valueLabel = new RichTextLabel
        {
            HorizontalAlignment = Control.HAlignment.Right,
            HorizontalExpand = true,
        };
        valueLabel.SetMarkup(Loc.GetString(label));

        container.AddChild(nameLabel);
        container.AddChild(valueLabel);

        option.AddContent(container);
    }
}
