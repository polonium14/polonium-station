using System.Numerics;
using Content.Shared._Polonium.Replicator;
using Robust.Client.GameObjects;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Utility;

namespace Content.Client._Polonium.Replicator.UI;

/// <summary>
/// One of the bodies that a class grows into. Those the replicator has not reached yet are dimmed.
/// </summary>
public sealed class ReplicatorFormIcon : TextureRect
{
    private static readonly Color DimColor = Color.White.WithAlpha(0.3f);

    public ReplicatorFormIcon(ReplicatorClassPrototype prototype, int index, bool reached = true)
    {
        var form = prototype.Forms[index];

        Texture = IoCManager.Resolve<IEntityManager>()
            .System<SpriteSystem>()
            .Frame0(new SpriteSpecifier.Rsi(prototype.Sprite, form.State));
        TextureScale = new Vector2(2, 2);
        Stretch = StretchMode.KeepCentered;
        MinSize = new Vector2(64, 64);
        VerticalAlignment = VAlignment.Center;
        Modulate = reached ? Color.White : DimColor;
        MouseFilter = MouseFilterMode.Pass;
        ToolTip = Loc.GetString("replicator-evolution-form", ("number", index + 1), ("stages", form.Stages));
    }
}
