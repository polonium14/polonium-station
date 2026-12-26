using Content.Client.Alerts;
using Content.Shared._Polonium.Horror.Components;
using Content.Shared.ActionBlocker;
using Content.Shared.Alert.Components;
using Robust.Client.GameObjects;
using DrawDepth = Content.Shared.DrawDepth.DrawDepth;

namespace Content.Client._Polonium.Horror;

public sealed partial class EldritchHorrorSystem : EntitySystem
{
    [Dependency] private ActionBlockerSystem _blocker = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<EldritchHorrorComponent, GetGenericAlertCounterAmountEvent>(OnGetCounterAmount);
        SubscribeLocalEvent<EldritchHorrorComponent, AfterAutoHandleStateEvent>(OnHandleState);
    }

    private void OnGetCounterAmount(Entity<EldritchHorrorComponent> ent, ref GetGenericAlertCounterAmountEvent args)
    {
        if (!args.Handled && args.Alert.ID == ent.Comp.ChemicalAlert)
            args.Amount = ent.Comp.Chemicals;
    }

    private void OnHandleState(Entity<EldritchHorrorComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        _blocker.UpdateCanMove(ent);
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        var depth = ent.Comp.Face != null ? DrawDepth.OverMobs
            : ent.Comp.Hiding ? DrawDepth.FloorObjects
            : DrawDepth.SmallMobs;
        _sprite.SetDrawDepth((ent, sprite), (int) depth);
    }
}
