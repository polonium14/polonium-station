using Content.Shared._Polonium.Voidwalker;
using Content.Shared._Polonium.Voidwalker.Components;
using Robust.Client.GameObjects;

namespace Content.Client._Polonium.Voidwalker;

public sealed partial class VoidGlassSystem : SharedVoidGlassSystem
{
    [Dependency] private SpriteSystem _sprite = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ShatteredGlassComponent, ComponentStartup>(OnShatteredStartup);
        SubscribeLocalEvent<ShatteredGlassComponent, ComponentShutdown>(OnShatteredShutdown);
    }

    private void OnShatteredStartup(Entity<ShatteredGlassComponent> ent, ref ComponentStartup args)
    {
        if (HasComp<SpriteComponent>(ent))
            _sprite.SetVisible(ent.Owner, false);
    }

    private void OnShatteredShutdown(Entity<ShatteredGlassComponent> ent, ref ComponentShutdown args)
    {
        if (!TerminatingOrDeleted(ent) && HasComp<SpriteComponent>(ent))
            _sprite.SetVisible(ent.Owner, true);
    }
}
