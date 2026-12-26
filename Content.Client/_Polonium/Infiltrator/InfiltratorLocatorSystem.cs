using System.Linq;
using Content.Client.Alerts;
using Content.Shared._Polonium.Infiltrator;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;

namespace Content.Client._Polonium.Infiltrator;

/// <summary>
/// Turns the arrow of <see cref="InfiltratorLocatorComponent"/> the way the server says, corrected for the camera.
/// </summary>
public sealed partial class InfiltratorLocatorSystem : EntitySystem
{
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    private static readonly RSI.StateId Here = "shuttle-here";
    private static readonly RSI.StateId Lost = "shuttle-lost";

    private static readonly RSI.StateId[] Arrows = Enumerable.Range(0, InfiltratorLocatorComponent.Directions)
        .Select(i => new RSI.StateId($"shuttle{i}"))
        .ToArray();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<InfiltratorLocatorComponent, UpdateAlertSpriteEvent>(OnUpdateAlertSprite);
    }

    private void OnUpdateAlertSprite(Entity<InfiltratorLocatorComponent> ent, ref UpdateAlertSpriteEvent args)
    {
        if (args.Alert.ID != ent.Comp.Alert)
            return;

        _sprite.LayerSetRsiState(args.SpriteViewEnt.AsNullable(), InfiltratorLocatorLayers.Arrow, GetState(ent.Comp));
    }

    private RSI.StateId GetState(InfiltratorLocatorComponent comp)
    {
        switch (comp.State)
        {
            case InfiltratorLocatorState.Here:
                return Here;
            case InfiltratorLocatorState.Direction:
                var step = Math.Tau / InfiltratorLocatorComponent.Directions;
                var angle = (new Angle(comp.Direction * step) + _eye.CurrentEye.Rotation).Reduced().FlipPositive();
                return Arrows[(int) Math.Round(angle.Theta / step) % InfiltratorLocatorComponent.Directions];
            default:
                return Lost;
        }
    }
}

public enum InfiltratorLocatorLayers : byte
{
    Arrow,
}
