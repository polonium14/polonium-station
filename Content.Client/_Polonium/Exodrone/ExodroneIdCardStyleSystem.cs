using System.Linq;
using Content.Shared._Polonium.Exodrone;
using Robust.Client.GameObjects;
using Robust.Shared.Utility;

namespace Content.Client._Polonium.Exodrone;

/// <summary>
/// Draws <see cref="ExodroneIdCardStyleComponent"/> right above the base of an ID card, below the icon of the job.
/// </summary>
public sealed partial class ExodroneIdCardStyleSystem : EntitySystem
{
    private const string Layer = "exodrone_style";
    private static readonly ResPath Rsi = new("/Textures/_Polonium/Objects/Exodrone/id_card_styles.rsi");

    [Dependency] private SpriteSystem _sprite = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ExodroneIdCardStyleComponent, AfterAutoHandleStateEvent>(OnState);
    }

    private void OnState(Entity<ExodroneIdCardStyleComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        var specifier = new SpriteSpecifier.Rsi(Rsi, ent.Comp.State);
        if (_sprite.LayerMapTryGet((ent, sprite), Layer, out var index, false))
        {
            _sprite.LayerSetSprite((ent, sprite), index, specifier);
            return;
        }

        // The last layer of a card is the icon of the job.
        index = _sprite.AddLayer((ent, sprite), specifier, Math.Max(sprite.AllLayers.Count() - 1, 1));
        _sprite.LayerMapSet((ent, sprite), Layer, index);
    }
}
