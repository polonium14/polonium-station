using Content.Server.Popups;
using Content.Server.Store.Systems;
using Content.Shared._Polonium.Infiltrator;
using Content.Shared.ActionBlocker;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Implants.Components;
using Content.Shared.Objectives.Components;
using Content.Shared.Store.Components;
using Robust.Server.GameObjects;

namespace Content.Server._Polonium.Infiltrator;

/// <summary>
/// The menu of the infiltrator implant.
/// </summary>
public sealed partial class InfiltratorImplantSystem : EntitySystem
{
    [Dependency] private ActionBlockerSystem _blocker = default!;
    [Dependency] private InfiltratorLocatorSystem _locator = default!;
    [Dependency] private InfiltratorObjectiveSystem _objectives = default!;
    [Dependency] private InfiltratorRuleSystem _rule = default!;
    [Dependency] private InfiltratorShuttleSystem _shuttle = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private StoreSystem _store = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<InfiltratorImplantComponent, OpenInfiltratorImplantEvent>(OnOpen);
        SubscribeLocalEvent<InfiltratorImplantComponent, InfiltratorImplantActionMessage>(OnAction);
        SubscribeLocalEvent<InfiltratorImplantComponent, InfiltratorLocatorMessage>(OnLocator);
    }

    private void OnOpen(Entity<InfiltratorImplantComponent> ent, ref OpenInfiltratorImplantEvent args)
    {
        if (args.Handled || !TryUse(ent, args.Performer, out var rule))
            return;

        args.Handled = true;
        _ui.SetUiState(ent.Owner, InfiltratorImplantUiKey.Key, GetState(rule, args.Performer));
        _ui.TryToggleUi(ent.Owner, InfiltratorImplantUiKey.Key, args.Performer);
    }

    private void OnAction(Entity<InfiltratorImplantComponent> ent, ref InfiltratorImplantActionMessage args)
    {
        var user = args.Actor;
        if (!TryUse(ent, user, out var rule))
            return;

        switch (args.Action)
        {
            case InfiltratorImplantAction.OpenUplink:
                OpenUplink(ent, user);
                break;
            case InfiltratorImplantAction.CallShuttle:
                _shuttle.TryCall(rule, user);
                break;
            case InfiltratorImplantAction.ReturnShuttle:
                _shuttle.TryReturn(rule, user);
                break;
            case InfiltratorImplantAction.FinishMission:
                _rule.Finish(rule);
                break;
            default:
                Log.Warning($"{ToPrettyString(user):player} sent an invalid infiltrator implant action {args.Action}");
                break;
        }
    }

    private void OnLocator(Entity<InfiltratorImplantComponent> ent, ref InfiltratorLocatorMessage args)
    {
        if (!TryUse(ent, args.Actor, out var rule))
            return;

        if (args.Target != InfiltratorLocatorComponent.ShuttleTarget
            && (args.Target < 0
                || args.Target >= rule.Comp.Objectives.Count
                || !_objectives.IsLocatable(rule.Comp.Objectives[args.Target])))
        {
            return;
        }

        _locator.SetTarget(args.Actor, args.Target);
    }

    private bool TryUse(Entity<InfiltratorImplantComponent> ent, EntityUid user, out Entity<InfiltratorRuleComponent> rule)
    {
        rule = default;
        if (!TryComp<SubdermalImplantComponent>(ent, out var implant) || implant.ImplantedEntity != user)
            return false;

        if (!_blocker.CanConsciouslyPerformAction(user))
            return false;

        if (_rule.TryGetRule(user, out rule))
            return true;

        _popup.PopupEntity(Loc.GetString("infiltrator-implant-no-response"), user, user);
        return false;
    }

    private void OpenUplink(EntityUid implant, EntityUid user)
    {
        if (!TryComp<RemoteStoreComponent>(implant, out var remote) || _store.GetRemoteStore((implant, remote)) is not { } store)
            return;

        // The implant has nothing to insert telecrystals into, so it takes the ones in hand.
        if (_hands.TryGetActiveItem(user, out var held) && TryComp<CurrencyComponent>(held, out var currency))
            _store.TryAddCurrency((held.Value, currency), store.AsNullable());

        _store.ToggleUi(user, store, store.Comp, implant, remote);
    }

    private InfiltratorImplantState GetState(Entity<InfiltratorRuleComponent> rule, EntityUid user)
    {
        var targets = new List<InfiltratorLocatorOption>();
        for (var i = 0; i < rule.Comp.Objectives.Count; i++)
        {
            var objective = rule.Comp.Objectives[i];
            if (_objectives.IsLocatable(objective))
                targets.Add(new InfiltratorLocatorOption(i, Name(objective), CompOrNull<ObjectiveComponent>(objective)?.Icon));
        }

        return new InfiltratorImplantState(
            targets,
            CompOrNull<InfiltratorLocatorComponent>(user)?.Target ?? InfiltratorLocatorComponent.ShuttleTarget,
            _shuttle.CanCall(rule),
            _shuttle.CanReturn(rule),
            _rule.CanFinish(rule));
    }
}
