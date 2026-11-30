using Content.Shared._Polonium.Economy;
using Content.Shared.Power;
using Robust.Client.GameObjects;

namespace Content.Client._Polonium.Economy;

/// <summary>
/// Lights the ATM screen only while it has power and works, and shows the broken sprite once it breaks.
/// </summary>
public sealed class AtmVisualizerSystem : VisualizerSystem<AtmComponent>
{
    protected override void OnAppearanceChange(EntityUid uid, AtmComponent component, ref AppearanceChangeEvent args)
    {
        if (args.Sprite == null)
            return;

        AppearanceSystem.TryGetData<bool>(uid, PowerDeviceVisuals.Powered, out var powered, args.Component);
        AppearanceSystem.TryGetData<bool>(uid, AtmVisuals.Broken, out var broken, args.Component);

        var sprite = (uid, args.Sprite);
        SpriteSystem.LayerSetVisible(sprite, AtmVisualLayers.Screen, powered && !broken);
        SpriteSystem.LayerSetVisible(sprite, AtmVisualLayers.Broken, broken);
    }
}
