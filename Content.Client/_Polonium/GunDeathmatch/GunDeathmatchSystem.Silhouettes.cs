using Content.Client._Polonium.GunDeathmatch.UI;
using Content.Client.Clickable;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Client._Polonium.GunDeathmatch;

public sealed partial class GunDeathmatchSystem
{
    [Dependency] private IClickMapManager _clickMaps = default!;

    private const string BladeLayer = "blade";

    // A click map also covers the pixels this close to the sprite.
    private const int ClickMargin = 2;

    private readonly Dictionary<string, WeaponSilhouette> _silhouettes = [];

    /// <summary>
    /// Lights up an energy weapon that is switched off, because without its blade it is hardly more than a dot.
    /// </summary>
    public void ShowBlade(Entity<SpriteComponent> weapon)
    {
        if (_sprite.LayerMapTryGet(weapon.AsNullable(), BladeLayer, out var layer, false))
            _sprite.LayerSetVisible(weapon.AsNullable(), layer, true);
    }

    public WeaponSilhouette GetSilhouette(EntityPrototype weapon)
    {
        if (_silhouettes.TryGetValue(weapon.ID, out var known))
            return known;

        var layers = new List<Texture>();
        Box2i? filled = null;
        var dummy = Spawn(weapon.ID, MapCoordinates.Nullspace);
        if (TryComp<SpriteComponent>(dummy, out var sprite))
        {
            ShowBlade((dummy, sprite));
            foreach (var layer in sprite.AllLayers)
            {
                if (!layer.Visible || layer.ActualRsi is not { } rsi || !rsi.TryGetState(layer.RsiState, out var state))
                    continue;

                layers.Add(state.Frame0);
                filled = AddFilled(filled, rsi, layer.RsiState);
            }
        }

        Del(dummy);

        var size = layers.Count > 0 ? layers[0].Size : Vector2i.One;
        var crop = filled is { } box
            ? new UIBox2i(Tighten(box.Left), Tighten(box.Bottom), size.X - Tighten(size.X - box.Right), size.Y - Tighten(size.Y - box.Top))
            : new UIBox2i(Vector2i.Zero, size);

        return _silhouettes[weapon.ID] = new WeaponSilhouette(layers, crop);
    }

    // The picture is counted from the top, so the bottom of the box is its upper edge.
    private Box2i? AddFilled(Box2i? filled, RSI rsi, RSI.StateId state)
    {
        for (var x = 0; x < rsi.Size.X; x++)
        {
            for (var y = 0; y < rsi.Size.Y; y++)
            {
                if (!_clickMaps.IsOccluding(rsi, state, RsiDirection.South, 0, new Vector2i(x, y)))
                    continue;

                var pixel = new Box2i(x, y, x + 1, y + 1);
                filled = filled?.Union(pixel) ?? pixel;
            }
        }

        return filled;
    }

    private static int Tighten(int margin)
    {
        return margin > 0 ? margin + ClickMargin : 0;
    }
}
