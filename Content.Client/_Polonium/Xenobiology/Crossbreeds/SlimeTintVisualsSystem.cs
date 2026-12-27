using Content.Shared._Polonium.Xenobiology.Crossbreeds;
using Robust.Client.GameObjects;

namespace Content.Client._Polonium.Xenobiology.Crossbreeds;

/// <summary>
/// Draws things in the colour of the slime paint on them.
/// </summary>
public sealed partial class SlimeTintVisualsSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprite = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SlimeTintComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<SlimeTintComponent, AfterAutoHandleStateEvent>(OnState);
        SubscribeLocalEvent<SlimeTintComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnStartup(Entity<SlimeTintComponent> ent, ref ComponentStartup args)
    {
        UpdateColor(ent);
    }

    private void OnState(Entity<SlimeTintComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        UpdateColor(ent);
    }

    private void UpdateColor(Entity<SlimeTintComponent> ent)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        ent.Comp.Original ??= sprite.Color;
        _sprite.SetColor((ent, sprite), ent.Comp.Original.Value * ent.Comp.Color);
    }

    private void OnShutdown(Entity<SlimeTintComponent> ent, ref ComponentShutdown args)
    {
        if (!TerminatingOrDeleted(ent) && ent.Comp.Original is { } original && TryComp<SpriteComponent>(ent, out var sprite))
            _sprite.SetColor((ent, sprite), original);
    }
}
