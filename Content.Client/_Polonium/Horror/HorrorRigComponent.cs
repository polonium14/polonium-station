using System.Numerics;
using Robust.Client.Graphics;

namespace Content.Client._Polonium.Horror;

[RegisterComponent, Access(typeof(HorrorVisualsSystem))]
public sealed partial class HorrorRigComponent : Component
{
    public HorrorRig Rig = default!;

    public HorrorPainter Painter = default!;

    public OwnedTexture? Texture;

    public EntityUid Ground;

    public bool Painted;

    public float? Flight;

    public Vector2 LastPosition;
    public Vector2 Slide;

    public float NextDrop;
}
