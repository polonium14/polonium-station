using Content.Client.Resources;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._Polonium.PdaApps;

/// <summary>
/// A background of one colour with the same cut corners as the game's buttons.
/// </summary>
public sealed class PdaCutPanel : PanelContainer
{
    private const string TexturePath = "/Textures/Interface/Nano/button.svg.96dpi.png";
    private const float CornerSize = 10;

    private readonly StyleBoxTexture _style;

    public Color Color
    {
        get => _style.Modulate;
        set => _style.Modulate = value;
    }

    public PdaCutPanel()
    {
        _style = new StyleBoxTexture { Texture = IoCManager.Resolve<IResourceCache>().GetTexture(TexturePath) };
        _style.SetPatchMargin(StyleBox.Margin.All, CornerSize);
        PanelOverride = _style;
    }
}
