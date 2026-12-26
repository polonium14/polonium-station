using System.Numerics;
using Content.Shared._Polonium.Horror.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Standing;
using Content.Shared.Throwing;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Physics.Components;
using Robust.Shared.Random;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Client._Polonium.Horror;

/// <summary>
/// Draws eldritch horrors alive, every frame anew.
/// </summary>
public sealed partial class HorrorVisualsSystem : EntitySystem
{
    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private StandingStateSystem _standing = default!;

    [Dependency] private EntityQuery<EldritchHorrorComponent> _horrorQuery = default!;

    private const float SlideRate = 18f;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HorrorVisualsComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<HorrorRigComponent, ComponentShutdown>(OnRigShutdown);
    }

    private void OnStartup(Entity<HorrorVisualsComponent> ent, ref ComponentStartup args)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        var rig = EnsureComp<HorrorRigComponent>(ent);
        rig.Rig = new HorrorRig(GetNetEntity(ent).Id % 64);
        rig.Painter = new HorrorPainter(ent.Comp.Skin, ent.Comp.Gloss, ent.Comp.Suckers);
        rig.NextDrop = ent.Comp.DropDistance;
        rig.Texture = _clyde.CreateBlankTexture<Rgba32>(new Vector2i(HorrorPainter.Size, HorrorPainter.Size), "horror");
        _sprite.LayerSetTexture((ent, sprite), HorrorVisualLayers.Body, rig.Texture);
    }

    private void OnRigShutdown(Entity<HorrorRigComponent> ent, ref ComponentShutdown args)
    {
        ent.Comp.Texture?.Dispose();
        ent.Comp.Texture = null;
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var viewedMap = _eye.CurrentEye.Position.MapId;
        var query = EntityQueryEnumerator<HorrorRigComponent, HorrorVisualsComponent, SpriteComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var rig, out var visuals, out var sprite, out var xform))
        {
            if (rig.Painted && (xform.MapID != viewedMap || _container.IsEntityInContainer(uid)))
            {
                rig.Rig.Reset();
                continue;
            }

            Paint((uid, rig, visuals, sprite, xform), frameTime);
            LeaveDrop((uid, rig, visuals, xform));
        }
    }

    private void Paint(Entity<HorrorRigComponent, HorrorVisualsComponent, SpriteComponent, TransformComponent> ent, float frameTime)
    {
        var (uid, rig, visuals, sprite, xform) = ent;
        if (rig.Texture == null)
            return;

        _horrorQuery.TryComp(uid, out var horror);
        var face = horror?.Face;
        var world = _transform.GetWorldPosition(xform);
        if (rig.Ground != xform.ParentUid)
        {
            if (face != null && rig.Painted)
                rig.Slide = rig.LastPosition - world;

            rig.Ground = xform.ParentUid;
            rig.Rig.Reset();
        }

        rig.LastPosition = world;
        rig.Slide *= MathF.Exp(-SlideRate * frameTime);

        var position = xform.LocalPosition;
        if (!Fly(ent, horror, frameTime))
        {
            var low = IsLow(uid) || face != null || horror is { Coiled: true };
            rig.Rig.Update(frameTime, position, _mobState.IsDead(uid), low ? visuals.LowReach : null);
            rig.Rig.Settle(frameTime, face is { } person && !_standing.IsDown(person) ? visuals.FaceHeight : 0f);
        }

        var rotation = rig.Ground.IsValid() && face == null ? _transform.GetWorldRotation(rig.Ground) + _eye.CurrentEye.Rotation : Angle.Zero;
        rig.Painter.Paint(rig.Rig, position, (float) rotation.Theta, face == null);
        rig.Texture.SetSubImage(Vector2i.Zero, new Vector2i(HorrorPainter.Size, HorrorPainter.Size), new ReadOnlySpan<Rgba32>(rig.Painter.Pixels));
        _sprite.LayerSetOffset((uid, sprite), HorrorVisualLayers.Body, rig.Painter.Offset + _eye.CurrentEye.Rotation.RotateVec(rig.Slide));
        rig.Painted = true;
    }

    private bool Fly(Entity<HorrorRigComponent, HorrorVisualsComponent, SpriteComponent, TransformComponent> ent, EldritchHorrorComponent? horror, float frameTime)
    {
        var (uid, rig, visuals, _, xform) = ent;
        if (horror?.Face != null
            || !TryComp<ThrownItemComponent>(uid, out var thrown)
            || thrown.LandTime - thrown.ThrownTime is not { } length
            || length <= TimeSpan.Zero
            || !TryComp<PhysicsComponent>(uid, out var physics)
            || physics.LinearVelocity.LengthSquared() < 0.01f)
        {
            rig.Flight = null;
            return false;
        }

        rig.Flight = (rig.Flight ?? 0f) + frameTime;
        var progress = MathF.Min(1f, rig.Flight.Value / (float) length.TotalSeconds);
        var end = horror is { Leaping: true } ? progress : 1f - progress;
        var arc = visuals.LeapHeight * MathF.Min(1f, (float) length.TotalSeconds * 2f);
        var height = visuals.FaceHeight * end + arc * 4f * progress * (1f - progress);

        var direction = (-_transform.GetWorldRotation(rig.Ground)).RotateVec(physics.LinearVelocity.Normalized());
        rig.Rig.Fly(frameTime, xform.LocalPosition, direction, progress, height);
        return true;
    }

    private bool IsLow(EntityUid uid)
    {
        return _horrorQuery.TryComp(uid, out var horror) && horror.Hiding;
    }

    private void LeaveDrop(Entity<HorrorRigComponent, HorrorVisualsComponent, TransformComponent> ent)
    {
        var (uid, rig, visuals, xform) = ent;
        if (rig.Flight != null || visuals.Drop is not { } drop || rig.Rig.Crawled < rig.NextDrop)
            return;

        rig.NextDrop = rig.Rig.Crawled + visuals.DropDistance;

        if (IsLow(uid))
            return;

        SpawnAtPosition(drop, new EntityCoordinates(rig.Ground, xform.LocalPosition + _random.NextVector2(visuals.DropSpread)));
    }
}
