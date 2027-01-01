using System.Numerics;
using Content.Shared._Polonium.PulseDemon;
using Content.Shared.Power;
using Content.Shared.Power.Components;
using Content.Shared.Wires;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Enums;
using Robust.Shared.Map.Components;

namespace Content.Client._Polonium.PulseDemon;

/// <summary>
/// Shows a pulse demon the power cables around it, even under floors and in walls, and the APCs it has hijacked.
/// </summary>
public sealed partial class PulseDemonCableOverlay : Overlay
{
    private const float Width = 0.07f;

    private static readonly Color HighVoltage = Color.FromHex("#ff9a1fb0");
    private static readonly Color MediumVoltage = Color.FromHex("#ffe44db0");
    private static readonly Color LowVoltage = Color.FromHex("#5dd65db0");
    private static readonly Color Hijacked = Color.FromHex("#4fc3ffd0");

    [Dependency] private IEntityManager _entity = default!;
    [Dependency] private IPlayerManager _player = default!;

    private readonly AppearanceSystem _appearance;
    private readonly TransformSystem _transform;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    public PulseDemonCableOverlay()
    {
        IoCManager.InjectDependencies(this);
        _appearance = _entity.System<AppearanceSystem>();
        _transform = _entity.System<TransformSystem>();
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (!_entity.TryGetComponent<PulseDemonComponent>(_player.LocalEntity, out var demon))
            return;

        var handle = args.WorldHandle;
        var bounds = args.WorldAABB.Enlarged(1f);

        var cables = _entity.EntityQueryEnumerator<CableComponent, AppearanceComponent, TransformComponent>();
        while (cables.MoveNext(out var uid, out var cable, out var appearance, out var xform))
        {
            if (xform.MapID != args.MapId || !_entity.HasComponent<MapGridComponent>(xform.ParentUid))
                continue;

            var matrix = _transform.GetWorldMatrix(xform.ParentUid);
            var center = xform.LocalPosition;
            if (!bounds.Contains(Vector2.Transform(center, matrix)))
                continue;

            _appearance.TryGetData<WireVisDirFlags>(uid, WireVisVisuals.ConnectedMask, out var mask, appearance);

            // Different voltages in one tile lie next to each other.
            var (color, offset) = cable.CableType switch
            {
                CableType.HighVoltage => (HighVoltage, -0.15f),
                CableType.MediumVoltage => (MediumVoltage, 0f),
                _ => (LowVoltage, 0.15f),
            };

            handle.SetTransform(matrix);
            DrawCable(handle, center + new Vector2(offset, offset), offset, mask, color);
        }

        foreach (var apc in demon.HijackedApcs)
        {
            if (!_entity.TryGetComponent<TransformComponent>(apc, out var xform) || xform.MapID != args.MapId)
                continue;

            handle.SetTransform(Matrix3x2.Identity);
            handle.DrawCircle(_transform.GetWorldPosition(xform), 0.45f, Hijacked, false);
        }

        handle.SetTransform(Matrix3x2.Identity);
    }

    private static void DrawCable(DrawingHandleWorld handle, Vector2 center, float offset, WireVisDirFlags mask, Color color)
    {
        handle.DrawRect(Box2.CenteredAround(center, new Vector2(Width * 2f, Width * 2f)), color);

        if ((mask & WireVisDirFlags.North) != 0)
            handle.DrawRect(new Box2(center.X - Width / 2f, center.Y, center.X + Width / 2f, center.Y - offset + 0.5f), color);
        if ((mask & WireVisDirFlags.South) != 0)
            handle.DrawRect(new Box2(center.X - Width / 2f, center.Y - offset - 0.5f, center.X + Width / 2f, center.Y), color);
        if ((mask & WireVisDirFlags.East) != 0)
            handle.DrawRect(new Box2(center.X, center.Y - Width / 2f, center.X - offset + 0.5f, center.Y + Width / 2f), color);
        if ((mask & WireVisDirFlags.West) != 0)
            handle.DrawRect(new Box2(center.X - offset - 0.5f, center.Y - Width / 2f, center.X, center.Y + Width / 2f), color);
    }
}
