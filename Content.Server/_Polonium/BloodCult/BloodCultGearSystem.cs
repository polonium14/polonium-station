// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server.Actions;
using Content.Server.Administration.Logs;
using Content.Server.Chat.Systems;
using Content.Server.Popups;
using Content.Server.RoundEnd;
using Content.Server.Shuttles.Systems;
using Content.Shared._Polonium.BloodCult;
using Content.Shared._Polonium.BloodCult.Components;
using Content.Shared.Charges.Systems;
using Content.Shared.Coordinates.Helpers;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Database;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Maps;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Content.Shared.Random.Helpers;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Melee;
using Robust.Server.Audio;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Polonium.BloodCult;

/// <summary>
/// Items of the cult that do something when used: the veil shifter, the shuttle curse, the whetstone and the blood spear.
/// </summary>
public sealed partial class BloodCultGearSystem : EntitySystem
{
    [Dependency] private ActionsSystem _actions = default!;
    [Dependency] private AppearanceSystem _appearance = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private BloodCultRuleSystem _rule = default!;
    [Dependency] private BloodCultRuneSystem _runes = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private EmergencyShuttleSystem _shuttle = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private PullingSystem _pulling = default!;
    [Dependency] private RoundEndSystem _roundEnd = default!;
    [Dependency] private SharedBloodCultSystem _cult = default!;
    [Dependency] private SharedChargesSystem _charges = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private TurfSystem _turf = default!;

    private static readonly ProtoId<DamageTypePrototype>[] SharpDamage = ["Slash", "Piercing"];

    #region Veil shifter

    [SubscribeLocalEvent(after: [typeof(SharedBloodCultSystem)])]
    private void OnShifterUse(Entity<VeilShifterComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled || !_cult.IsMember(args.User))
            return;

        args.Handled = true;
        if (_charges.IsEmpty(ent.Owner))
        {
            _popup.PopupEntity(Loc.GetString("blood-cult-veil-shifter-empty"), args.User, args.User);
            return;
        }

        if (FindShiftTarget(ent, args.User) is not { } target)
        {
            _popup.PopupEntity(Loc.GetString("blood-cult-veil-shifter-blocked"), args.User, args.User);
            return;
        }

        _charges.TryUseCharge(ent.Owner);
        _audio.PlayPvs(ent.Comp.Sound, args.User);
        var pulled = CompOrNull<PullerComponent>(args.User)?.Pulling;
        var behind = target.Offset(-Transform(args.User).LocalRotation.GetCardinalDir().ToVec());
        _runes.Teleport(args.User, target);
        if (pulled is { } passenger)
        {
            _runes.Teleport(passenger, IsFree(behind) ? behind : target);
            _pulling.TryStartPull(args.User, passenger);
        }

        _adminLog.Add(LogType.Teleport, LogImpact.Low, $"{ToPrettyString(args.User):player} teleported with {ToPrettyString(ent):item} to {target}");
        if (_charges.IsEmpty(ent.Owner))
            _appearance.SetData(ent, CultItemVisuals.Used, true);
    }

    private EntityCoordinates? FindShiftTarget(Entity<VeilShifterComponent> ent, EntityUid user)
    {
        var coords = Transform(user).Coordinates;
        var direction = Transform(user).LocalRotation.GetCardinalDir().ToVec();
        var targets = new List<EntityCoordinates>();
        for (var distance = ent.Comp.MinDistance; distance <= ent.Comp.MaxDistance; distance++)
        {
            var target = coords.Offset(direction * distance).SnapToGrid(EntityManager);
            if (IsFree(target))
                targets.Add(target);
        }

        return targets.Count == 0 ? null : _random.Pick(targets);
    }

    private bool IsFree(EntityCoordinates coords)
    {
        return _turf.TryGetTileRef(coords, out var tile) && !tile.Value.Tile.IsEmpty && !_turf.IsTileBlocked(tile.Value, CollisionGroup.MobMask);
    }

    #endregion

    #region Shuttle curse

    [SubscribeLocalEvent(after: [typeof(SharedBloodCultSystem)])]
    private void OnCurseUse(Entity<ShuttleCurseComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled || !_rule.TryGetRule(args.User, out var rule))
            return;

        args.Handled = true;
        if (rule.Comp.ShuttleCurses >= ent.Comp.Limit)
        {
            _popup.PopupEntity(Loc.GetString("blood-cult-shuttle-curse-limit"), args.User, args.User, PopupType.MediumCaution);
            return;
        }

        if (_shuttle.EmergencyShuttleArrived || !_roundEnd.TryDelayShuttle(ent.Comp.Delay))
        {
            _popup.PopupEntity(Loc.GetString("blood-cult-shuttle-curse-no-shuttle"), args.User, args.User, PopupType.MediumCaution);
            return;
        }

        rule.Comp.ShuttleCurses++;
        var reason = _random.Pick(ProtoMan.Index(ent.Comp.Messages));
        _chat.DispatchGlobalAnnouncement(
            Loc.GetString("blood-cult-shuttle-curse-announcement", ("reason", reason), ("minutes", (int) ent.Comp.Delay.TotalMinutes)),
            Loc.GetString("blood-cult-shuttle-curse-sender"),
            colorOverride: Color.Gold);
        _audio.PlayPvs(ent.Comp.Sound, Transform(ent).Coordinates);
        _adminLog.Add(LogType.EmergencyShuttle, LogImpact.High, $"{ToPrettyString(args.User):player} delayed the emergency shuttle with {ToPrettyString(ent):item}");
        QueueDel(ent);
    }

    #endregion

    #region Whetstone

    [SubscribeLocalEvent]
    private void OnWhetstoneInteract(Entity<CultWhetstoneComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !TryComp<MeleeWeaponComponent>(args.Used, out var weapon))
            return;

        args.Handled = true;
        if (!_cult.IsMember(args.User) || ent.Comp.Used)
        {
            _popup.PopupEntity(Loc.GetString("blood-cult-whetstone-used"), ent, args.User);
            return;
        }

        var sharp = FixedPoint2.Zero;
        foreach (var type in SharpDamage)
        {
            sharp += weapon.Damage.DamageDict.GetValueOrDefault(type);
        }

        if (sharp <= 0 || HasComp<CultSharpenedComponent>(args.Used))
        {
            _popup.PopupEntity(Loc.GetString("blood-cult-whetstone-invalid"), ent, args.User);
            return;
        }

        // Strong weapons gain the most, but never more than a part of what they already deal
        var part = sharp.Float() * ent.Comp.MaxPart / Math.Max(ent.Comp.Bonus.GetTotal().Float(), 1f);
        var sharpened = EnsureComp<CultSharpenedComponent>(args.Used);
        sharpened.Bonus = ent.Comp.Bonus * Math.Min(part, 1f);
        Dirty(args.Used, sharpened);

        ent.Comp.Used = true;
        _appearance.SetData(ent, CultItemVisuals.Used, true);
        _audio.PlayPvs(ent.Comp.Sound, ent);
        _popup.PopupEntity(Loc.GetString("blood-cult-whetstone-done", ("item", Name(args.Used))), ent, args.User);
    }

    #endregion

    #region Blood spear

    /// <summary>
    /// Makes the spear answer to its maker.
    /// </summary>
    public void BindSpear(EntityUid uid, EntityUid user)
    {
        if (!TryComp<BloodSpearComponent>(uid, out var spear))
            return;

        spear.Maker = user;
        _actions.AddAction(user, ref spear.RecallActionEntity, spear.RecallAction);
    }

    [SubscribeLocalEvent]
    private void OnSpearShutdown(Entity<BloodSpearComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.Maker is { } owner && !TerminatingOrDeleted(owner))
            _actions.RemoveAction(owner, ent.Comp.RecallActionEntity);
    }

    [SubscribeLocalEvent]
    private void OnSpearHit(Entity<BloodSpearComponent> ent, ref ThrowDoHitEvent args)
    {
        if (!HasComp<MobStateComponent>(args.Target) || _cult.IsMember(args.Target))
            return;

        _stun.TryUpdateParalyzeDuration(args.Target, ent.Comp.Paralysis);
        _audio.PlayPvs(ent.Comp.BreakSound, Transform(ent).Coordinates);
        QueueDel(ent);
    }

    [SubscribeLocalEvent]
    private void OnSpearRecall(Entity<BloodCultMemberComponent> ent, ref BloodSpearRecallEvent args)
    {
        if (args.Handled)
            return;

        var query = EntityQueryEnumerator<BloodSpearComponent>();
        while (query.MoveNext(out var uid, out var spear))
        {
            if (spear.Maker != ent.Owner || spear.RecallActionEntity != args.Action.Owner)
                continue;

            if (_hands.IsHolding(ent.Owner, uid))
                return;

            if (!_transform.InRange(ent.Owner, uid, spear.RecallRange))
            {
                _popup.PopupEntity(Loc.GetString("blood-cult-spear-far"), ent, ent);
                return;
            }

            args.Handled = true;
            _container.TryRemoveFromContainer(uid, true);
            _transform.SetCoordinates(uid, Transform(ent).Coordinates);
            _hands.PickupOrDrop(ent, uid);
            return;
        }
    }

    #endregion
}
