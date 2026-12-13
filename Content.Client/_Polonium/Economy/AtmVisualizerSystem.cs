using Content.Shared._Polonium.Economy;
using Content.Shared.Power;
using Robust.Client.GameObjects;

namespace Content.Client._Polonium.Economy;

/// <summary>
/// Lights the ATM screen only while it has power and works, and runs the printing animation while cash comes out.
/// </summary>
public sealed class AtmVisualizerSystem : VisualizerSystem<AtmComponent>
{
    protected override void OnAppearanceChange(EntityUid uid, AtmComponent component, ref AppearanceChangeEvent args)
    {
        if (args.Sprite == null)
            return;

        AppearanceSystem.TryGetData<bool>(uid, PowerDeviceVisuals.Powered, out var powered, args.Component);
        AppearanceSystem.TryGetData<bool>(uid, AtmVisuals.Broken, out var broken, args.Component);
        AppearanceSystem.TryGetData<bool>(uid, AtmVisuals.Printing, out var printing, args.Component);

        var sprite = (uid, args.Sprite);
        SpriteSystem.LayerSetVisible(sprite, AtmVisualLayers.Screen, powered && !broken);

        if (!SpriteSystem.LayerMapTryGet(sprite, AtmVisualLayers.Printing, out var layer, false))
            return;

        // Start from the first frame, so every withdrawal shows the whole animation.
        if (printing && !args.Sprite[layer].Visible)
            SpriteSystem.LayerSetAnimationTime(sprite, layer, 0f);

        SpriteSystem.LayerSetVisible(sprite, layer, printing);
    }
}
