using System.Linq;
using Content.Server.Body.Systems;
using Content.Server.Power.EntitySystems;
using Content.Shared.ActionBlocker;
using Content.Shared.Administration.Logs;
using Content.Shared.Climbing.Systems;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.Destructible;
using Content.Shared.DragDrop;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Movement.Events;
using Content.Shared._Polonium.Genetics.Infusion;
using Content.Shared.Popups;
using Content.Shared.Power;
using Content.Shared.Verbs;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Genetics.Infusion;

public sealed partial class DnaInfuserSystem : SharedDnaInfuserSystem
{
    [Dependency] private ActionBlockerSystem _blocker = default!;
    [Dependency] private ClimbSystem _climb = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private InfusedOrganSystem _infused = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<DnaInfuserComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.EndTime is { } end && now >= end)
                Finish((uid, comp));
        }
    }

    [SubscribeLocalEvent]
    private void OnDragDrop(Entity<DnaInfuserComponent> ent, ref DragDropTargetEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = TryInsert(ent, args.Dragged, args.User);
    }

    // small animals can be carried, so there's no need to drag them
    [SubscribeLocalEvent]
    private void OnInteractUsing(Entity<DnaInfuserComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = TryInsert(ent, args.Used, args.User);
    }

    [SubscribeLocalEvent]
    private void OnActivate(Entity<DnaInfuserComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex)
            return;

        args.Handled = true;
        TryStart(ent, args.User);
    }

    [SubscribeLocalEvent]
    private void OnGetVerbs(Entity<DnaInfuserComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || ent.Comp.EndTime != null)
            return;

        var user = args.User;
        if (GetContained(ent, ent.Comp.OccupantContainer) is { } occupant)
        {
            args.Verbs.Add(new AlternativeVerb
            {
                Act = () => TryEject(ent, ent.Comp.OccupantContainer),
                Category = VerbCategory.Eject,
                Text = Name(occupant),
                Priority = 2,
            });
        }
        else if (TryGetSlot(ent, user, out _) && _blocker.CanMove(user))
        {
            args.Verbs.Add(new AlternativeVerb
            {
                Act = () => TryInsert(ent, user, user),
                Text = Loc.GetString("dna-infuser-verb-enter"),
            });
        }

        if (GetContained(ent, ent.Comp.SourceContainer) is { } source)
        {
            args.Verbs.Add(new AlternativeVerb
            {
                Act = () => TryEject(ent, ent.Comp.SourceContainer),
                Category = VerbCategory.Eject,
                Text = Name(source),
                Priority = 1,
            });
        }
    }

    [SubscribeLocalEvent]
    private void OnRelayMovement(Entity<DnaInfuserComponent> ent, ref ContainerRelayMovementEntityEvent args)
    {
        if (_blocker.CanInteract(args.Entity, ent))
            TryEject(ent, ent.Comp.OccupantContainer);
    }

    [SubscribeLocalEvent]
    private void OnDestroyed(Entity<DnaInfuserComponent> ent, ref DestructionEventArgs args)
    {
        Stop(ent);
        TryEject(ent, ent.Comp.OccupantContainer);
        TryEject(ent, ent.Comp.SourceContainer);
    }

    [SubscribeLocalEvent]
    private void OnPowerChanged(Entity<DnaInfuserComponent> ent, ref PowerChangedEvent args)
    {
        if (!args.Powered)
            Stop(ent);
    }

    [SubscribeLocalEvent]
    private void OnInserted(Entity<DnaInfuserComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        UpdateAppearance(ent);
    }

    [SubscribeLocalEvent]
    private void OnRemoved(Entity<DnaInfuserComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        // deconstruction empties the machine without asking
        if (args.Container.ID == ent.Comp.OccupantContainer)
            Stop(ent);

        UpdateAppearance(ent);
    }

    private void TryStart(Entity<DnaInfuserComponent> ent, EntityUid user)
    {
        if (ent.Comp.EndTime != null || !this.IsPowered(ent, EntityManager))
            return;

        if (GetContained(ent, ent.Comp.OccupantContainer) is not { } occupant)
        {
            _popup.PopupEntity(Loc.GetString("dna-infuser-no-occupant"), ent, user);
            return;
        }

        if (GetContained(ent, ent.Comp.SourceContainer) is not { } source)
        {
            _popup.PopupEntity(Loc.GetString("dna-infuser-no-source"), ent, user);
            return;
        }

        ent.Comp.EndTime = _timing.CurTime + ent.Comp.Duration;
        ent.Comp.User = user;
        Dirty(ent);
        UpdateAppearance(ent);
        _audio.PlayPvs(ent.Comp.StartSound, ent);
        _popup.PopupEntity(Loc.GetString("dna-infuser-started"), ent, PopupType.Medium);
        _adminLog.Add(LogType.Genetics, LogImpact.Medium, $"{user:user} started infusing {occupant:target} with the DNA of {source:source} using {ent.Owner:infuser}");
    }

    private void Stop(Entity<DnaInfuserComponent> ent)
    {
        if (ent.Comp.EndTime == null)
            return;

        ent.Comp.EndTime = null;
        ent.Comp.User = null;
        Dirty(ent);
        UpdateAppearance(ent);
    }

    private void Finish(Entity<DnaInfuserComponent> ent)
    {
        var user = ent.Comp.User;
        Stop(ent);
        if (GetContained(ent, ent.Comp.OccupantContainer) is not { } occupant || GetContained(ent, ent.Comp.SourceContainer) is not { } source)
            return;

        var infusion = GetInfusion(ent, source);
        if (_infused.TryInfuse(occupant, infusion) is not { } organ)
        {
            _popup.PopupEntity(Loc.GetString("dna-infuser-failed"), ent, PopupType.Medium);
            TryEject(ent, ent.Comp.OccupantContainer);
            return;
        }

        ConsumeSource(ent, source);
        _damageable.ChangeDamage(occupant, ent.Comp.Damage, ignoreResistances: true, origin: ent);
        _audio.PlayPvs(ent.Comp.EndSound, ent);
        _popup.PopupEntity(Loc.GetString("dna-infuser-finished", ("organ", organ)), occupant, occupant, PopupType.LargeCaution);
        _adminLog.Add(LogType.Genetics, LogImpact.High, $"{occupant:target} got {organ:organ} from an infusion started by {user:user}");

        if (infusion.Tier == ent.Comp.Tier && ent.Comp.Tier < ent.Comp.MaxTier && _infused.HasBonus(occupant, infusion.ID))
        {
            ent.Comp.Tier++;
            Dirty(ent);
            _popup.PopupEntity(Loc.GetString("dna-infuser-tier-up"), ent, PopupType.Large);
        }

        TryEject(ent, ent.Comp.OccupantContainer);
    }

    private InfusionPrototype GetInfusion(Entity<DnaInfuserComponent> ent, EntityUid source)
    {
        if (Prototype(source) is { } proto)
        {
            foreach (var infusion in ProtoMan.EnumeratePrototypes<InfusionPrototype>())
            {
                if (infusion.Tier <= ent.Comp.Tier && IsSource(infusion, proto))
                    return infusion;
            }
        }

        return ProtoMan.Index(ent.Comp.Fallback);
    }

    private bool IsSource(InfusionPrototype infusion, EntityPrototype proto)
    {
        foreach (var (id, _) in ProtoMan.EnumerateAllParents<EntityPrototype>(proto.ID, includeSelf: true))
        {
            if (infusion.Sources.Contains(id))
                return true;
        }

        return false;
    }

    // anything the animal had is left on the floor
    private void ConsumeSource(EntityUid infuser, EntityUid source)
    {
        if (_inventory.TryGetContainerSlotEnumerator(source, out var slots))
        {
            while (slots.NextItem(out var item))
            {
                _transform.DropNextTo(item, infuser);
            }
        }

        foreach (var held in _hands.EnumerateHeld(source).ToArray())
        {
            _transform.DropNextTo(held, infuser);
        }
        QueueDel(source);
    }

    private bool TryInsert(Entity<DnaInfuserComponent> ent, EntityUid mob, EntityUid user)
    {
        if (!TryGetSlot(ent, mob, out var slot) || !Container.Insert(mob, slot))
            return false;

        _adminLog.Add(LogType.Genetics, LogImpact.Low, $"{user:user} put {mob:target} into {ent.Owner:infuser}");
        return true;
    }

    private void TryEject(Entity<DnaInfuserComponent> ent, string id)
    {
        if (ent.Comp.EndTime != null || GetContained(ent, id) is not { } mob || !Container.TryRemoveFromContainer(mob))
            return;

        _climb.ForciblySetClimbing(mob, ent);
    }

    private void UpdateAppearance(Entity<DnaInfuserComponent> ent)
    {
        var state = DnaInfuserState.Open;
        if (ent.Comp.EndTime != null)
            state = DnaInfuserState.Running;
        else if (GetContained(ent, ent.Comp.OccupantContainer) != null)
            state = DnaInfuserState.Closed;

        _appearance.SetData(ent, DnaInfuserVisuals.State, state);
    }
}
