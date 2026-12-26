using Content.Shared._Polonium.Horror;
using Content.Shared._Polonium.Horror.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Tag;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Horror;

public sealed partial class EldritchHorrorSystem
{
    [Dependency] private MovementSpeedModifierSystem _speed = default!;
    [Dependency] private TagSystem _tag = default!;

    private static readonly ProtoId<TagPrototype> FootstepSound = "FootstepSound";

    private void InitializeFree()
    {
        SubscribeLocalEvent<EldritchHorrorComponent, HorrorHideActionEvent>(OnHide);
    }

    private void OnHide(Entity<EldritchHorrorComponent> ent, ref HorrorHideActionEvent args)
    {
        if (args.Handled || ent.Comp.Host != null)
            return;

        args.Handled = true;
        SetHiding(ent, !ent.Comp.Hiding);
        _actions.SetToggled(args.Action.AsNullable(), ent.Comp.Hiding);
        Tell(ent, ent.Comp.Hiding ? "horror-hide-on" : "horror-hide-off");
    }

    private void SetHiding(Entity<EldritchHorrorComponent> ent, bool hiding)
    {
        if (ent.Comp.Hiding == hiding)
            return;

        ent.Comp.Hiding = hiding;
        Dirty(ent);
        _speed.RefreshMovementSpeedModifiers(ent.Owner);

        if (hiding)
            _tag.RemoveTag(ent, FootstepSound);
        else
            _tag.AddTag(ent, FootstepSound);
    }
}
