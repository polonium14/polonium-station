using Content.Shared._Polonium.Restaurant;
using Content.Shared.Chemistry.Reagent;
using Robust.Client.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client._Polonium.Restaurant;

/// <summary>
/// Draws the order of a robot tourist in a thought bubble above its head.
/// </summary>
public sealed partial class RestaurantSystem : SharedRestaurantSystem
{
    [Dependency] private SpriteSystem _sprite = default!;

    /// <summary>
    /// Drawn for drinks that have no glass of their own.
    /// </summary>
    private static readonly SpriteSpecifier.Rsi DefaultGlass =
        new(new ResPath("/Textures/Objects/Consumable/Drinks/glass_clear.rsi"), "icon");

    private const string DefaultFillBaseName = "fill-";
    private const int DefaultFillLevels = 9;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RestaurantCustomerComponent, AfterAutoHandleStateEvent>(OnState);
        SubscribeLocalEvent<RestaurantCustomerComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnShutdown(Entity<RestaurantCustomerComponent> ent, ref ComponentShutdown args)
    {
        // The robot stays without the component when a player takes it over.
        if (TerminatingOrDeleted(ent) || !TryComp<SpriteComponent>(ent, out var sprite))
            return;

        foreach (var layer in Enum.GetValues<RestaurantCustomerVisualLayers>())
        {
            _sprite.LayerSetVisible((ent.Owner, sprite), layer, false);
        }
    }

    private void OnState(Entity<RestaurantCustomerComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (!TryComp<SpriteComponent>(ent, out var spriteComp))
            return;

        Entity<SpriteComponent?> sprite = (ent.Owner, spriteComp);

        _sprite.LayerSetVisible(sprite, RestaurantCustomerVisualLayers.Bubble, ent.Comp.Order != null);
        _sprite.LayerSetVisible(sprite, RestaurantCustomerVisualLayers.Order, ent.Comp.Order != null);
        _sprite.LayerSetVisible(sprite, RestaurantCustomerVisualLayers.OrderFill, false);

        if (ent.Comp.Order is not { } order)
            return;

        if (ent.Comp.OrderItem is { } item)
        {
            if (Proto.TryIndex(item, out var itemProto))
                _sprite.LayerSetTexture(sprite, RestaurantCustomerVisualLayers.Order, _sprite.Frame0(itemProto));

            return;
        }

        if (Proto.TryIndex(Proto.Index(order).Reagent, out var reagent))
            DrawDrink(sprite, reagent);
    }

    private void DrawDrink(Entity<SpriteComponent?> sprite, ReagentPrototype reagent)
    {
        var glass = reagent.MetamorphicSprite as SpriteSpecifier.Rsi ?? DefaultGlass;
        _sprite.LayerSetTexture(sprite, RestaurantCustomerVisualLayers.Order, _sprite.Frame0(glass));

        var ownGlass = reagent.MetamorphicSprite is SpriteSpecifier.Rsi;
        var fillBase = ownGlass ? reagent.MetamorphicFillBaseName : DefaultFillBaseName;
        var fillLevels = ownGlass ? reagent.MetamorphicMaxFillLevels : DefaultFillLevels;
        if (fillBase == null || fillLevels <= 0)
            return;

        var fill = new SpriteSpecifier.Rsi(glass.RsiPath, fillBase + fillLevels);
        _sprite.LayerSetTexture(sprite, RestaurantCustomerVisualLayers.OrderFill, _sprite.Frame0(fill));
        _sprite.LayerSetColor(sprite,
            RestaurantCustomerVisualLayers.OrderFill,
            !ownGlass || reagent.MetamorphicChangeColor ? reagent.SubstanceColor : Color.White);
        _sprite.LayerSetVisible(sprite, RestaurantCustomerVisualLayers.OrderFill, true);
    }
}
