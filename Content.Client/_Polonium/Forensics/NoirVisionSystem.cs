using System.Numerics;
using Content.Shared._Polonium.Forensics;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Enums;

namespace Content.Client._Polonium.Forensics;

/// <summary>
/// Paints the evidence around the player red while their noir vision is on.
/// </summary>
public sealed partial class NoirVisionSystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlays = default!;

    public override void Initialize()
    {
        base.Initialize();

        _overlays.AddOverlay(new NoirEvidenceOverlay(EntityManager));
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _overlays.RemoveOverlay<NoirEvidenceOverlay>();
    }
}

public sealed partial class NoirEvidenceOverlay : Overlay
{
    [Dependency] private IPlayerManager _player = default!;

    private readonly IEntityManager _entMan;
    private readonly SpriteSystem _sprite;
    private readonly TransformSystem _transform;

    private static readonly Color Highlight = Color.FromHex("#FF2020C8");

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    public NoirEvidenceOverlay(IEntityManager entMan)
    {
        IoCManager.InjectDependencies(this);
        _entMan = entMan;
        _sprite = entMan.System<SpriteSystem>();
        _transform = entMan.System<TransformSystem>();
        // Over the noir shader, which would turn the darker red to grey.
        ZIndex = 10;
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        return _entMan.HasComponent<NoirVisionComponent>(_player.LocalEntity);
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (!_entMan.TryGetComponent<NoirVisionComponent>(_player.LocalEntity, out var vision))
            return;

        var rotation = args.Viewport.Eye?.Rotation ?? Angle.Zero;
        foreach (var netEntity in vision.Evidence)
        {
            if (!_entMan.TryGetEntity(netEntity, out var uid)
                || !_entMan.TryGetComponent<SpriteComponent>(uid, out var sprite)
                || !_entMan.TryGetComponent<TransformComponent>(uid, out var xform)
                || xform.MapID != args.MapId
                || !sprite.Visible)
                continue;

            var (position, worldRotation) = _transform.GetWorldPositionRotation(xform);
            var color = sprite.Color;
            _sprite.SetColor((uid.Value, sprite), Highlight);
            _sprite.RenderSprite((uid.Value, sprite), args.WorldHandle, rotation, worldRotation, position);
            _sprite.SetColor((uid.Value, sprite), color);
        }

        args.WorldHandle.SetTransform(Matrix3x2.Identity);
    }
}
