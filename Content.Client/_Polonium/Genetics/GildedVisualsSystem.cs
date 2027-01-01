using Content.Shared._Polonium.Genetics.Abilities;
using Robust.Client.GameObjects;

namespace Content.Client._Polonium.Genetics;

public sealed partial class GildedVisualsSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprite = default!;

    [SubscribeLocalEvent]
    private void OnStartup(Entity<GildedComponent> ent, ref ComponentStartup args)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        ent.Comp.OldColor = sprite.Color;
        _sprite.SetColor((ent, sprite), sprite.Color * ent.Comp.Color);
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<GildedComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.OldColor is { } color && TryComp<SpriteComponent>(ent, out var sprite))
            _sprite.SetColor((ent, sprite), color);
    }
}
