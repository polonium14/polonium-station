using System.Linq;
using System.Numerics;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._Polonium.Replicator.UI;

/// <summary>
/// A horizontal box that measures its last child first. A regular box offers every child only the width
/// that the ones before it left, so wrapped text would leave nothing for the button behind it.
/// </summary>
public sealed class ReplicatorEvolutionRowContainer : BoxContainer
{
    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        var gaps = Math.Max(0, Children.Count(child => child.Visible) - 1);
        var desired = new Vector2((SeparationOverride ?? 0) * gaps, 0);

        for (var i = 0; i < ChildCount; i++)
        {
            var child = GetChild((i + ChildCount - 1) % ChildCount);
            if (!child.Visible)
                continue;

            child.Measure(new Vector2(Math.Max(0, availableSize.X - desired.X), availableSize.Y));
            desired.X += child.DesiredSize.X;
            desired.Y = Math.Max(desired.Y, child.DesiredSize.Y);
        }

        return desired;
    }
}
