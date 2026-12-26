using Content.Shared._Polonium.Voidwalker;
using Content.Shared._Polonium.Voidwalker.Components;
using Content.Shared.Stealth;
using Robust.Client.GameObjects;
using Robust.Client.Player;

namespace Content.Client._Polonium.Voidwalker;

public sealed partial class VoidwalkerSystem : SharedVoidwalkerSystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    /// <summary>
    /// How well a hidden walker sees itself, on top of being fully invisible to everybody else.
    /// </summary>
    private const float SelfVisibility = 1.3f;

    private static readonly Color DivingColor = Color.White.WithAlpha(0.45f);

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<VoidwalkerComponent, GetVisibilityModifiersEvent>(OnGetVisibility);
    }

    private void OnGetVisibility(Entity<VoidwalkerComponent> ent, ref GetVisibilityModifiersEvent args)
    {
        if (ent.Owner == _player.LocalEntity)
            args.FlatModifier += SelfVisibility;
    }

    protected override void DivingChanged(Entity<VoidwalkerComponent> ent)
    {
        base.DivingChanged(ent);

        if (HasComp<SpriteComponent>(ent))
            _sprite.SetColor(ent.Owner, ent.Comp.Diving ? DivingColor : Color.White);
    }
}
