// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Numerics;
using Content.Shared._Polonium.Spy;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client._Polonium.Spy;

/// <summary>
/// Draws a beam from each scanning spy uplink that sweeps over whatever it scans.
/// </summary>
public sealed class SpyScannerOverlay : Overlay
{
    private static readonly ProtoId<ShaderPrototype> Unshaded = "unshaded";
    private static readonly Color BeamColor = Color.Red.WithAlpha(0.15f);

    private readonly IEntityManager _entity;
    private readonly IGameTiming _timing;
    private readonly ShaderInstance _shader;
    private readonly SpriteSystem _sprite;
    private readonly TransformSystem _transform;
    private readonly Vector2[] _vertices = new Vector2[3];

    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowFOV;

    public SpyScannerOverlay(IEntityManager entity, IPrototypeManager proto, IGameTiming timing)
    {
        _entity = entity;
        _timing = timing;
        _shader = proto.Index(Unshaded).Instance();
        _sprite = entity.System<SpriteSystem>();
        _transform = entity.System<TransformSystem>();
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var handle = args.WorldHandle;
        handle.UseShader(_shader);

        var query = _entity.EntityQueryEnumerator<SpyScannerComponent, TransformComponent>();
        while (query.MoveNext(out var scanner, out var xform))
        {
            // The component stays behind if the spy was deleted in the middle of a scan.
            if (_timing.CurTime > scanner.EndTime ||
                xform.MapID != args.MapId ||
                !_entity.TryGetComponent(scanner.Target, out SpriteComponent? sprite) ||
                !_entity.TryGetComponent(scanner.Target, out TransformComponent? targetXform) ||
                targetXform.MapID != args.MapId)
                continue;

            var duration = scanner.EndTime - scanner.StartTime;
            var progress = duration <= TimeSpan.Zero
                ? 1f
                : (float) Math.Clamp((_timing.CurTime - scanner.StartTime) / duration, 0, 1);

            var (position, rotation) = _transform.GetWorldPositionRotation(targetXform);
            var bounds = _sprite.CalculateBounds((scanner.Target, sprite), position, rotation, args.Viewport.Eye?.Rotation ?? Angle.Zero);

            _vertices[0] = _transform.GetWorldPosition(xform);
            _vertices[1] = Vector2.Lerp(bounds.TopLeft, bounds.TopRight, progress);
            _vertices[2] = Vector2.Lerp(bounds.BottomLeft, bounds.BottomRight, progress);
            handle.DrawPrimitives(DrawPrimitiveTopology.TriangleList, _vertices, BeamColor);
        }

        handle.UseShader(null);
    }
}
