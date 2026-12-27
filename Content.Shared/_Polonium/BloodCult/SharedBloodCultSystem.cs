// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.BloodCult.Components;
using Content.Shared.Antag;
using Content.Shared.Doors;
using Content.Shared.Examine;
using Content.Shared.Ghost.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction.Events;
using Content.Shared.Inventory.Events;
using Content.Shared.Popups;
using Content.Shared.Prying.Components;
using Content.Shared.Projectiles;
using Content.Shared.StatusIcon.Components;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;
using Content.Shared.UserInterface;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Weapons.Ranged.Systems;
using Content.Shared.Wieldable;
using Robust.Shared.GameStates;
using Robust.Shared.Physics.Events;
using Robust.Shared.Player;

namespace Content.Shared._Polonium.BloodCult;

/// <summary>
/// Things the client has to know about the cult: who belongs to it and what only its members can touch.
/// </summary>
public sealed partial class SharedBloodCultSystem : EntitySystem
{
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private EntityQuery<BloodCultMemberComponent> _memberQuery = default!;
    [Dependency] private EntityQuery<BloodCultistComponent> _cultistQuery = default!;
    [Dependency] private EntityQuery<GhostComponent> _ghostQuery = default!;
    [Dependency] private EntityQuery<ProjectileComponent> _projectileQuery = default!;
    [Dependency] private EntityQuery<ShowAntagIconsComponent> _iconsQuery = default!;

    /// <summary>
    /// Whether the entity serves the cult: a cultist, a construct or a soul shard.
    /// A client only gets a true answer when its own player belongs to the cult.
    /// </summary>
    public bool IsMember(EntityUid uid)
    {
        return _memberQuery.HasComp(uid);
    }

    /// <summary>
    /// Whether the entity is a cultist of flesh and blood.
    /// </summary>
    public bool IsCultist(EntityUid uid)
    {
        return _cultistQuery.HasComp(uid);
    }

    [SubscribeLocalEvent]
    private void OnMemberState(Entity<BloodCultMemberComponent> ent, ref ComponentGetStateAttemptEvent args)
    {
        args.Cancelled = !CanGetState(args.Player);
    }

    [SubscribeLocalEvent]
    private void OnCultistState(Entity<BloodCultistComponent> ent, ref ComponentGetStateAttemptEvent args)
    {
        args.Cancelled = !CanGetState(args.Player);
    }

    private bool CanGetState(ICommonSession? player)
    {
        // Replays have no player and get everything
        return player?.AttachedEntity is not { } uid || IsMember(uid) || _iconsQuery.HasComp(uid);
    }

    // A new member has to learn about everyone else, whose state was withheld until now
    [SubscribeLocalEvent]
    private void OnMemberStartup(Entity<BloodCultMemberComponent> ent, ref ComponentStartup args)
    {
        DirtyMembers();
    }

    // A soul gets its new body after the body joins the cult, so its player still knows nothing at the startup
    [SubscribeLocalEvent]
    private void OnMemberAttached(Entity<BloodCultMemberComponent> ent, ref PlayerAttachedEvent args)
    {
        DirtyMembers();
    }

    // Not the startup, because the revolution already listens to it
    [SubscribeLocalEvent]
    private void OnIconsInit(Entity<ShowAntagIconsComponent> ent, ref ComponentInit args)
    {
        DirtyMembers();
    }

    private void DirtyMembers()
    {
        var members = AllEntityQuery<BloodCultMemberComponent>();
        while (members.MoveNext(out var uid, out var member))
        {
            Dirty(uid, member);
        }

        var cultists = AllEntityQuery<BloodCultistComponent>();
        while (cultists.MoveNext(out var uid, out var cultist))
        {
            Dirty(uid, cultist);
        }
    }

    [SubscribeLocalEvent]
    private void OnGetIcons(Entity<BloodCultMemberComponent> ent, ref GetStatusIconsEvent args)
    {
        if (ProtoMan.Resolve(ent.Comp.StatusIcon, out var icon))
            args.StatusIcons.Add(icon);
    }

    [SubscribeLocalEvent]
    private void OnExamined(Entity<BloodCultExamineComponent> ent, ref ExaminedEvent args)
    {
        if (CanRead(args.Examiner))
            args.PushMarkup(Loc.GetString(ent.Comp.Text));
    }

    /// <summary>
    /// Whether the entity can read things meant for the cult.
    /// </summary>
    public bool CanRead(EntityUid uid)
    {
        return IsMember(uid) || _ghostQuery.HasComp(uid);
    }

    #region Items

    [SubscribeLocalEvent(before: [typeof(SharedWieldableSystem)])]
    private void OnItemUse(Entity<CultItemComponent> ent, ref UseInHandEvent args)
    {
        if (!args.Handled)
            args.Handled = Reject(ent, args.User);
    }

    // Runic metal opens its building menu this way
    [SubscribeLocalEvent]
    private void OnItemOpen(Entity<CultItemComponent> ent, ref ActivatableUIOpenAttemptEvent args)
    {
        if (!CanHandle(args.User))
            args.Cancel();
    }

    [SubscribeLocalEvent]
    private void OnItemThrow(Entity<CultItemComponent> ent, ref ThrowItemAttemptEvent args)
    {
        args.Cancelled |= Reject(ent, args.User);
    }

    [SubscribeLocalEvent]
    private void OnItemMelee(Entity<CultItemComponent> ent, ref AttemptMeleeEvent args)
    {
        args.Cancelled |= Reject(ent, args.User);
    }

    [SubscribeLocalEvent]
    private void OnItemShoot(Entity<CultItemComponent> ent, ref AttemptShootEvent args)
    {
        args.Cancelled |= Reject(ent, args.User);
    }

    [SubscribeLocalEvent]
    private void OnItemEquip(Entity<CultItemComponent> ent, ref BeingEquippedAttemptEvent args)
    {
        if (args.Cancelled || CanHandle(args.EquipTarget) && CanHandle(args.User))
            return;

        args.Reason = "blood-cult-item-reject";
        args.Cancel();
    }

    private bool CanHandle(EntityUid user)
    {
        return IsMember(user) || _ghostQuery.HasComp(user);
    }

    private bool Reject(Entity<CultItemComponent> ent, EntityUid user)
    {
        if (CanHandle(user))
            return false;

        _popup.PopupEntity(Loc.GetString("blood-cult-item-reject"), user, user, PopupType.MediumCaution);
        _hands.TryDrop(user, ent.Owner);
        _stun.TryKnockdown(user, ent.Comp.KnockdownDuration);
        return true;
    }

    [SubscribeLocalEvent]
    private void OnSharpenedDamage(Entity<CultSharpenedComponent> ent, ref GetMeleeDamageEvent args)
    {
        args.Damage += ent.Comp.Bonus;
    }

    #endregion

    #region Structures

    [SubscribeLocalEvent]
    private void OnPreventCollide(Entity<CultPassableComponent> ent, ref PreventCollideEvent args)
    {
        if (IsMember(args.OtherEntity)
            || _projectileQuery.TryComp(args.OtherEntity, out var projectile) && projectile.Shooter is { } shooter && IsMember(shooter))
        {
            args.Cancelled = true;
        }
    }

    [SubscribeLocalEvent]
    private void OnDoorPry(Entity<RunedDoorComponent> ent, ref BeforePryEvent args)
    {
        args.Cancelled = true;
        args.Message = "blood-cult-door-pry";
    }

    [SubscribeLocalEvent]
    private void OnDoorOpen(Entity<RunedDoorComponent> ent, ref BeforeDoorOpenedEvent args)
    {
        if (args.User is not { } user || IsMember(user))
            return;

        args.Cancel();
        var ev = new RunedDoorRejectedEvent(user);
        RaiseLocalEvent(ent, ref ev);
    }

    #endregion
}
