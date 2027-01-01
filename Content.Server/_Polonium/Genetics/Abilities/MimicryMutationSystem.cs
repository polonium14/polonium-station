using Content.Shared.Administration.Logs;
using Content.Shared.Cloning.Events;
using Content.Shared.Database;
using Content.Shared.Humanoid;
using Content.Shared.IdentityManagement;
using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Popups;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class MimicryMutationSystem : EntitySystem
{
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private UniqueEnzymesSystem _enzymes = default!;
    [Dependency] private EntityQuery<MutationComponent> _query = default!;

    [SubscribeLocalEvent]
    private void OnAction(Entity<MimicryMutationComponent> ent, ref MutationEntityActionEvent args)
    {
        if (args.Handled || !HasComp<HumanoidProfileComponent>(args.Target))
            return;

        var user = args.Performer;
        if (args.Target == user)
        {
            args.Handled = ent.Comp.Original != null;
            Revert(ent, user);
            return;
        }

        args.Handled = true;
        ent.Comp.Original ??= _enzymes.GetEnzymes(user);
        // it's only the look, the fingerprints stay so security has something to work with
        _enzymes.ChangeEnzymes(user, _enzymes.GetEnzymes(args.Target) with { Prints = null });
        _adminLog.Add(LogType.Genetics, LogImpact.Medium, $"{user:user} copied the look of {args.Target:target} using a mutation");
        ShowPopup(user);
    }

    [SubscribeLocalEvent]
    private void OnRemoved(Entity<MimicryMutationComponent> ent, ref MutationRemovedEvent args)
    {
        Revert(ent, args.Target);
    }

    /// <summary>
    /// The clone doesn't have the mutation, so it has to get the original look.
    /// The body is reverted as well, because its name is copied after this event.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnCloning(Entity<MimicryMutationComponent> ent, ref CloningEvent args)
    {
        if (ent.Comp.Original is not { } original || _query.CompOrNull(ent)?.Target is not { } body)
            return;

        _enzymes.ChangeEnzymes(args.CloneUid, original);
        Revert(ent, body);
    }

    private void Revert(Entity<MimicryMutationComponent> ent, EntityUid user)
    {
        if (ent.Comp.Original is not { } original)
            return;

        ent.Comp.Original = null;
        _enzymes.ChangeEnzymes(user, original);
        ShowPopup(user);
    }

    private void ShowPopup(EntityUid user)
    {
        var others = Loc.GetString("mutation-mimicry-others", ("user", Identity.Entity(user, EntityManager)));
        _popup.PopupEntity(Loc.GetString("mutation-mimicry-you"), others, user, user, PopupType.MediumCaution);
    }
}
