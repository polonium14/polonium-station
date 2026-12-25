using System.Numerics;
using Content.Shared._Polonium.Meme;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Enums;

namespace Content.Client._Polonium.Meme;

public sealed partial class MemeListenersOverlay : Overlay
{
    private const float Pixel = 1f / EyeManager.PixelsPerMeter;
    private const float Step = 2f * Pixel;
    private static readonly Vector2 Size = new Vector2(2f, 1f) * Pixel;

    private static readonly Vector2 Place = new Vector2(6f, 7f) * Pixel;

    private static readonly Color Waiting = Color.FromHex("#2f9c93");
    private static readonly Color Outline = Color.FromHex("#0b1215");

    [Dependency] private IEntityManager _entity = default!;

    private readonly TransformSystem _transform;

    public MemePhrasesState? State;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    public MemeListenersOverlay()
    {
        IoCManager.InjectDependencies(this);
        _transform = _entity.System<TransformSystem>();
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (State == null)
            return;

        var handle = args.WorldHandle;
        var rotation = Matrix3Helpers.CreateRotation(-(args.Viewport.Eye?.Rotation ?? Angle.Zero));
        foreach (var person in State.Neighbours)
        {
            if (person.Heard is not { } heard
                || !_entity.TryGetEntity(person.Entity, out var uid)
                || !_entity.TryGetComponent<TransformComponent>(uid, out var xform)
                || xform.MapID != args.MapId)
                continue;

            handle.SetTransform(Matrix3x2.Multiply(rotation, Matrix3Helpers.CreateTranslation(_transform.GetWorldPosition(xform))));
            var border = new Vector2(Pixel, Pixel);
            handle.DrawRect(Box2.FromDimensions(Place - border, new Vector2(Size.X, Step * (State.PhrasesToOpen - 1) + Size.Y) + border * 2f), Outline);
            for (var i = 0; i < State.PhrasesToOpen; i++)
            {
                var color = i < heard ? MemeSystem.Turquoise
                    : i == heard && State.Waiting?.Listener == person.Entity ? Waiting
                    : MemeSystem.Dim;
                handle.DrawRect(Box2.FromDimensions(Place + new Vector2(0f, Step * i), Size), color);
            }
        }

        handle.SetTransform(Matrix3x2.Identity);
    }
}
