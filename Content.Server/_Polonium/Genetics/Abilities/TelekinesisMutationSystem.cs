using Content.Shared.Administration.Logs;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Item;
using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Popups;
using Content.Shared.Throwing;
using Content.Shared.Whitelist;
using Robust.Server.Containers;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class TelekinesisMutationSystem : EntitySystem
{
    [Dependency] private ContainerSystem _container = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStaminaSystem _stamina = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private ThrowingSystem _throwing = default!;

    [SubscribeLocalEvent]
    private void OnAction(Entity<TelekinesisMutationComponent> ent, ref MutationEntityActionEvent args)
    {
        if (args.Handled || args.Target == args.Performer)
            return;

        var user = args.Performer;
        var target = args.Target;
        if (_container.IsEntityInContainer(target) || _whitelist.IsWhitelistPass(ent.Comp.Blacklist, target))
        {
            _popup.PopupEntity(Loc.GetString("mutation-telekinesis-failed"), user, user);
            return;
        }

        args.Handled = true;
        _adminLog.Add(LogType.Genetics, LogImpact.Low, $"{user:user} used telekinesis on {target:target}");

        // machines, doors, lights and so on
        if (Transform(target).Anchored)
        {
            _interaction.InteractionActivate(user, target, checkAccess: false, complexInteractions: true);
            return;
        }

        if (!HasComp<ItemComponent>(target))
        {
            var you = Loc.GetString("mutation-telekinesis-heavy-you", ("target", Identity.Entity(target, EntityManager)));
            var others = Loc.GetString("mutation-telekinesis-heavy-others", ("target", Identity.Entity(target, EntityManager)));
            _popup.PopupEntity(you, others, target, user, PopupType.MediumCaution);
            _stamina.TakeStaminaDamage(user, ent.Comp.HeavyStaminaCost);
        }
        else if (_interaction.InRangeUnobstructed(user, target) && _hands.TryPickupAnyHand(user, target))
        {
            return;
        }

        var direction = _transform.GetMapCoordinates(user).Position - _transform.GetMapCoordinates(target).Position;
        _throwing.TryThrow(target, direction, ent.Comp.ThrowSpeed, user);
    }
}
