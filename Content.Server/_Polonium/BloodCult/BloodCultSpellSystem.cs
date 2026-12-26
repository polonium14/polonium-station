// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server.Actions;
using Content.Server.Administration.Logs;
using Content.Server.Chat.Systems;
using Content.Server.Popups;
using Content.Shared._Polonium.BloodCult;
using Content.Shared._Polonium.BloodCult.Components;
using Content.Shared._Polonium.BloodCult.Prototypes;
using Content.Shared.ActionBlocker;
using Content.Shared.Actions.Events;
using Content.Shared.Alert;
using Content.Shared.Bible.Components;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Charges.Systems;
using Content.Shared.Chat;
using Content.Shared.Cuffs;
using Content.Shared.Cuffs.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Emp;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.Maps;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Stacks;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stunnable;
using Content.Shared.SurveillanceCamera.Components;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Whitelist;
using Robust.Server.Audio;
using Robust.Server.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.BloodCult;

/// <summary>
/// Blood magic: preparing single-use spells and casting them.
/// </summary>
public sealed partial class BloodCultSpellSystem : EntitySystem
{
    [Dependency] private ActionBlockerSystem _blocker = default!;
    [Dependency] private ActionsSystem _actions = default!;
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private BloodCultRuleSystem _rule = default!;
    [Dependency] private BloodCultRuneSystem _runes = default!;
    [Dependency] private BloodstreamSystem _bloodstream = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private SharedBloodCultSystem _cult = default!;
    [Dependency] private SharedChargesSystem _charges = default!;
    [Dependency] private SharedCuffableSystem _cuffable = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedEmpSystem _emp = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedStackSystem _stack = default!;
    [Dependency] private SharedStaminaSystem _stamina = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private StatusEffectsSystem _status = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private TurfSystem _turf = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private const string PickInterface = "BloodCultPickBoundUserInterface";
    private const string DestinationInterface = "BloodCultDestinationBoundUserInterface";

    private static readonly EntProtoId Muted = "StatusEffectMuted";

    /// <summary>
    /// Stamina damage of a marked victim hit with a cult weapon.
    /// </summary>
    private const float MarkStamina = 60f;

    /// <summary>
    /// How long a marked victim hit with a cult weapon can't speak.
    /// </summary>
    private static readonly TimeSpan MarkMute = TimeSpan.FromSeconds(16);

    /// <summary>
    /// How far from an empowered cultist the cult floor can be.
    /// </summary>
    private const float EmpowerRange = 1f;

    private readonly HashSet<Entity<SurveillanceCameraComponent>> _cameras = new();
    private readonly List<(EntityUid User, EntityUid Action)> _spent = new();

    public override void Initialize()
    {
        base.Initialize();

        Subs.BuiEvents<BloodCultSpellsComponent>(BloodCultUiKey.Pick, subs =>
        {
            subs.Event<BloodCultPickMessage>(OnSpellPicked);
        });
        Subs.BuiEvents<BloodCultSpellsComponent>(BloodCultUiKey.Destination, subs =>
        {
            subs.Event<BloodCultDestinationMessage>(OnDestinationPicked);
        });
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        foreach (var (user, action) in _spent)
        {
            RemoveSpell(user, action);
        }

        _spent.Clear();

        var marks = EntityQueryEnumerator<BloodCultCombatMarkComponent>();
        while (marks.MoveNext(out var uid, out var mark))
        {
            if (_timing.CurTime >= mark.EndTime)
                RemCompDeferred(uid, mark);
        }

        var empowered = EntityQueryEnumerator<BloodCultEmpoweredComponent>();
        while (empowered.MoveNext(out var uid, out var comp))
        {
            if (_timing.CurTime < comp.NextCheck)
                continue;

            comp.NextCheck = _timing.CurTime + comp.CheckInterval;
            if (IsNearTile(uid, comp.CultTile))
                comp.EndTime = _timing.CurTime + comp.Duration;
            else if (_timing.CurTime >= comp.EndTime)
                RemCompDeferred(uid, comp);
        }
    }

    private bool IsNearTile(EntityUid uid, ProtoId<ContentTileDefinition> tile)
    {
        var id = ProtoMan.Index(tile).TileId;
        var coords = Transform(uid).Coordinates;
        for (var x = -EmpowerRange; x <= EmpowerRange; x++)
        {
            for (var y = -EmpowerRange; y <= EmpowerRange; y++)
            {
                if (_turf.TryGetTileRef(coords.Offset(new System.Numerics.Vector2(x, y)), out var found) && found.Value.Tile.TypeId == id)
                    return true;
            }
        }

        return false;
    }

    #region Preparing

    [SubscribeLocalEvent]
    private void OnSpellsInit(Entity<BloodCultSpellsComponent> ent, ref ComponentStartup args)
    {
        _actions.AddAction(ent, ref ent.Comp.MenuActionEntity, ent.Comp.MenuAction);
        _ui.SetUi(ent.Owner, BloodCultUiKey.Pick, new InterfaceData(PickInterface, requireInputValidation: false));
        _ui.SetUi(ent.Owner, BloodCultUiKey.Destination, new InterfaceData(DestinationInterface, requireInputValidation: false));
    }

    [SubscribeLocalEvent]
    private void OnSpellsShutdown(Entity<BloodCultSpellsComponent> ent, ref ComponentShutdown args)
    {
        if (TerminatingOrDeleted(ent))
            return;

        _ui.CloseUi(ent.Owner, BloodCultUiKey.Pick);
        _ui.CloseUi(ent.Owner, BloodCultUiKey.Destination);
        _actions.RemoveAction(ent.Owner, ent.Comp.MenuActionEntity);
        foreach (var action in ent.Comp.Prepared.ToArray())
        {
            RemoveSpell(ent, action);
        }

        // The aura can't be dropped, so it would block the hand forever
        foreach (var held in _hands.EnumerateHeld(ent.Owner))
        {
            if (HasComp<BloodRitesAuraComponent>(held))
                QueueDel(held);
        }
    }

    [SubscribeLocalEvent]
    private void OnEmpoweredShutdown(Entity<BloodCultEmpoweredComponent> ent, ref ComponentShutdown args)
    {
        _alerts.ClearAlert(ent.Owner, ent.Comp.Alert);
    }

    [SubscribeLocalEvent]
    private void OnSpellMenu(Entity<BloodCultSpellsComponent> ent, ref BloodCultSpellMenuEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        var entries = new List<BloodCultPickEntry>();
        // Picking a spell that is already prepared lets go of it
        foreach (var action in ent.Comp.Prepared)
        {
            if (Prototype(action) is { } prepared)
                entries.Add(new BloodCultPickEntry(GetNetEntity(action).ToString(), prepared.ID, Loc.GetString("blood-cult-spell-forget")));
        }

        foreach (var spell in ent.Comp.Available)
        {
            if (!IsPrepared(ent, spell))
                entries.Add(new BloodCultPickEntry(spell, spell));
        }

        _ui.SetUiState(ent.Owner, BloodCultUiKey.Pick, new BloodCultPickState(entries));
        _ui.OpenUi(ent.Owner, BloodCultUiKey.Pick, ent.Owner);
    }

    private void OnSpellPicked(Entity<BloodCultSpellsComponent> ent, ref BloodCultPickMessage args)
    {
        _ui.CloseUi(ent.Owner, BloodCultUiKey.Pick);
        if (args.Actor != ent.Owner)
            return;

        foreach (var action in ent.Comp.Prepared)
        {
            if (GetNetEntity(action).ToString() != args.Id)
                continue;

            RemoveSpell(ent, action);
            return;
        }

        foreach (var spell in ent.Comp.Available)
        {
            if (spell.Id == args.Id)
            {
                TryPrepare(ent, spell);
                return;
            }
        }
    }

    /// <summary>
    /// Starts carving a spell into the cultist's own flesh.
    /// </summary>
    public bool TryPrepare(Entity<BloodCultSpellsComponent> ent, EntProtoId spell)
    {
        if (IsPrepared(ent, spell) || !_blocker.CanInteract(ent, null))
            return false;

        var empowered = HasComp<BloodCultEmpoweredComponent>(ent);
        if (ent.Comp.Prepared.Count >= GetLimit(ent))
        {
            _popup.PopupEntity(Loc.GetString(empowered ? "blood-cult-spell-limit-empowered" : "blood-cult-spell-limit"), ent, ent, PopupType.MediumCaution);
            return false;
        }

        var time = empowered ? ent.Comp.EmpoweredPrepareTime : ent.Comp.PrepareTime;
        var started = _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, ent, time, new BloodCultPrepareDoAfterEvent(spell), ent, ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
        });
        if (started)
            _popup.PopupEntity(Loc.GetString("blood-cult-spell-prepare"), ent, ent);

        return started;
    }

    [SubscribeLocalEvent]
    private void OnPrepared(Entity<BloodCultSpellsComponent> ent, ref BloodCultPrepareDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || !ent.Comp.Available.Contains(args.Spell) || IsPrepared(ent, args.Spell) || ent.Comp.Prepared.Count >= GetLimit(ent))
            return;

        args.Handled = true;
        var cost = HasComp<BloodCultEmpoweredComponent>(ent) ? ent.Comp.EmpoweredBloodCost : ent.Comp.BloodCost;
        if (HasComp<BloodstreamComponent>(ent))
            _bloodstream.TryModifyBloodLevel(ent.Owner, -cost);

        if (_actions.AddAction(ent, args.Spell) is not { } action)
            return;

        ent.Comp.Prepared.Add(action);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(ent):player} prepared the blood cult spell {args.Spell}");
    }

    private int GetLimit(Entity<BloodCultSpellsComponent> ent)
    {
        return HasComp<BloodCultEmpoweredComponent>(ent) ? ent.Comp.EmpoweredLimit : ent.Comp.Limit;
    }

    private bool IsPrepared(Entity<BloodCultSpellsComponent> ent, EntProtoId spell)
    {
        foreach (var action in ent.Comp.Prepared)
        {
            if (Prototype(action)?.ID == spell.Id)
                return true;
        }

        return false;
    }

    private void RemoveSpell(EntityUid user, EntityUid action)
    {
        if (TryComp<BloodCultSpellsComponent>(user, out var spells))
            spells.Prepared.Remove(action);

        if (!TerminatingOrDeleted(action))
            _actions.RemoveAction(action);
    }

    #endregion

    #region Casting

    [SubscribeLocalEvent(after: [typeof(SharedChargesSystem)])]
    private void OnSpellPerformed(Entity<BloodCultSpellComponent> ent, ref ActionPerformedEvent args)
    {
        PayForSpell(ent, args.Performer);
    }

    /// <summary>
    /// Everything that follows a spell that worked: the words, the wound, and forgetting a spell without charges.
    /// </summary>
    private void PayForSpell(Entity<BloodCultSpellComponent> spell, EntityUid user)
    {
        if (spell.Comp.Incantation is { } words)
            _chat.TrySendInGameICMessage(user, Loc.GetString(words), InGameICChatType.Whisper, false, checkRadioPrefix: false);

        if (spell.Comp.Cost is { } cost)
            _damageable.TryChangeDamage(user, cost, true, false);

        _audio.PlayPvs(spell.Comp.Sound, user);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(user):player} cast {ToPrettyString(spell):spell}");

        // The action is still being used, so it can't be removed right away
        if (_charges.IsEmpty(spell.Owner))
            _spent.Add((user, spell));
    }

    /// <summary>
    /// Whether a spell can hit the target at all.
    /// </summary>
    private bool CanCurse(EntityUid user, EntityUid target)
    {
        if (_cult.IsMember(target) || !HasComp<MobStateComponent>(target))
            return false;

        if (!HasComp<BibleUserComponent>(target))
            return true;

        _popup.PopupEntity(Loc.GetString("blood-cult-spell-holy", ("name", Name(target))), target, user, PopupType.MediumCaution);
        return false;
    }

    private bool IsPerson(EntityUid uid)
    {
        return HasComp<HumanoidProfileComponent>(uid) || HasComp<BorgChassisComponent>(uid);
    }

    [SubscribeLocalEvent]
    private void OnStun(Entity<BloodCultSpellComponent> ent, ref BloodCultStunEvent args)
    {
        var target = args.Target;
        if (args.Handled || _mobState.IsDead(target) || !CanCurse(args.Performer, target))
            return;

        args.Handled = true;
        _status.TryUpdateStatusEffectDuration(target, Muted, args.MuteTime);
        if (HasComp<BorgChassisComponent>(target))
        {
            _stun.TryUpdateParalyzeDuration(target, args.SiliconStunTime);
        }
        else
        {
            _stun.TryKnockdown(target, args.KnockdownTime, force: true);
            _stamina.TakeStaminaDamage(target, args.StaminaDamage, source: args.Performer);
            EnsureComp<BloodCultCombatMarkComponent>(target).EndTime = _timing.CurTime + args.MarkTime;
            _popup.PopupEntity(Loc.GetString("blood-cult-spell-stun-mark"), target, args.Performer, PopupType.Medium);
        }

        _popup.PopupEntity(Loc.GetString("blood-cult-spell-stun"), target, target, PopupType.LargeCaution);
        _adminLog.Add(LogType.Stamina, LogImpact.Medium, $"{ToPrettyString(args.Performer):player} stunned {ToPrettyString(target):target} with blood magic");
        if (IsPerson(target))
            _rule.AddDeed(args.Performer, CultDeed.Stunned, target.ToString());
    }

    [SubscribeLocalEvent]
    private void OnWeaponHit(Entity<CultItemComponent> ent, ref MeleeHitEvent args)
    {
        if (!ent.Comp.Weapon || !args.IsHit || !_cult.IsMember(args.User))
            return;

        foreach (var target in args.HitEntities)
        {
            if (_cult.IsMember(target) || !HasComp<MobStateComponent>(target) || _mobState.IsDead(target))
                continue;

            if (IsPerson(target))
                _rule.AddDeed(args.User, CultDeed.WeaponHit, target.ToString());

            if (!RemComp<BloodCultCombatMarkComponent>(target))
                continue;

            _stamina.TakeStaminaDamage(target, MarkStamina, source: args.User);
            _status.TryUpdateStatusEffectDuration(target, Muted, MarkMute);
            _popup.PopupEntity(Loc.GetString("blood-cult-spell-mark-hit", ("name", Name(target))), target, PopupType.MediumCaution);
        }
    }

    [SubscribeLocalEvent]
    private void OnEmp(Entity<BloodCultSpellComponent> ent, ref BloodCultEmpEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        var coords = _transform.GetMapCoordinates(args.Performer);
        var blinded = 0;
        _cameras.Clear();
        _lookup.GetEntitiesInRange(coords, args.Range, _cameras);
        foreach (var camera in _cameras)
        {
            if (camera.Comp.Active)
                blinded++;
        }

        _emp.EmpPulse(coords, args.Range, args.Energy, args.Duration, args.Performer);
        if (blinded > 0)
            _rule.AddDeed(args.Performer, CultDeed.CameraBlinded, amount: blinded);
    }

    [SubscribeLocalEvent]
    private void OnShackles(Entity<BloodCultSpellComponent> ent, ref BloodCultShacklesEvent args)
    {
        var target = args.Target;
        if (args.Handled || !CanCurse(args.Performer, target))
            return;

        if (!HasComp<CuffableComponent>(target) || _cuffable.IsCuffed(target))
        {
            _popup.PopupEntity(Loc.GetString("blood-cult-spell-shackles-cuffed"), target, args.Performer);
            return;
        }

        if (!HasComp<StunnedComponent>(target) && !HasComp<KnockedDownComponent>(target) && _mobState.IsAlive(target))
        {
            _popup.PopupEntity(Loc.GetString("blood-cult-spell-shackles-standing"), target, args.Performer);
            return;
        }

        var shackles = Spawn(args.Shackles, Transform(target).Coordinates);
        if (!_cuffable.TryAddNewCuffs(target, args.Performer, shackles))
        {
            Del(shackles);
            return;
        }

        args.Handled = true;
        _status.TryUpdateStatusEffectDuration(target, Muted, args.MuteTime);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(args.Performer):player} shackled {ToPrettyString(target):target} with blood magic");
    }

    [SubscribeLocalEvent]
    private void OnHallucinations(Entity<BloodCultSpellComponent> ent, ref BloodCultHallucinationsEvent args)
    {
        var target = args.Target;
        if (args.Handled || _mobState.IsDead(target) || !CanCurse(args.Performer, target))
            return;

        args.Handled = true;
        foreach (var effect in args.Effects)
        {
            _status.TryUpdateStatusEffectDuration(target, effect, args.Duration);
        }

        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(args.Performer):player} made {ToPrettyString(target):target} hallucinate with blood magic");
        if (IsPerson(target))
            _rule.AddDeed(args.Performer, CultDeed.Hallucination, target.ToString());
    }

    [SubscribeLocalEvent]
    private void OnSummonItem(Entity<BloodCultSpellComponent> ent, ref BloodCultSummonItemEvent args)
    {
        if (args.Handled)
            return;

        var user = args.Performer;
        TryComp<BloodCultSpellsComponent>(user, out var spells);
        foreach (var held in _hands.EnumerateHeld(user))
        {
            // Casting it again puts the aura away and keeps the blood
            if (!args.RequireHand || Prototype(held)?.ID != args.Item.Id)
                continue;

            if (spells != null && TryComp<BloodRitesAuraComponent>(held, out var aura))
                spells.StoredBlood += aura.StoredBlood;

            QueueDel(held);
            return;
        }

        if (args.RequireHand && !_hands.TryGetEmptyHand(user, out _))
        {
            _popup.PopupEntity(Loc.GetString("blood-cult-spell-no-hand"), user, user);
            return;
        }

        args.Handled = true;
        var item = Spawn(args.Item, Transform(user).Coordinates);
        if (spells != null && TryComp<BloodRitesAuraComponent>(item, out var newAura))
        {
            newAura.StoredBlood = spells.StoredBlood;
            spells.StoredBlood = 0;
            Dirty(item, newAura);
        }

        _hands.PickupOrDrop(user, item);
    }

    #endregion

    #region Teleport

    [SubscribeLocalEvent]
    private void OnTeleport(Entity<BloodCultSpellComponent> ent, ref BloodCultTeleportEvent args)
    {
        // The spell is only used up after the destination is picked
        if (args.Handled || !_cult.IsMember(args.Target) || !TryComp<BloodCultSpellsComponent>(args.Performer, out var spells))
            return;

        var runes = _runes.GetTeleportRunes(args.Performer);
        if (runes.Count == 0)
        {
            _popup.PopupEntity(Loc.GetString("blood-cult-teleport-no-runes"), args.Performer, args.Performer, PopupType.MediumCaution);
            return;
        }

        spells.TeleportTarget = args.Target;
        spells.TeleportAction = ent;
        _ui.SetUiState(args.Performer, BloodCultUiKey.Destination, new BloodCultDestinationState(runes));
        _ui.OpenUi(args.Performer, BloodCultUiKey.Destination, args.Performer);
    }

    private void OnDestinationPicked(Entity<BloodCultSpellsComponent> ent, ref BloodCultDestinationMessage args)
    {
        _ui.CloseUi(ent.Owner, BloodCultUiKey.Destination);
        var target = ent.Comp.TeleportTarget;
        var action = ent.Comp.TeleportAction;
        ent.Comp.TeleportTarget = null;
        ent.Comp.TeleportAction = null;

        if (args.Actor != ent.Owner
            || target is not { } passenger
            || action is not { } spell
            || !TryComp<BloodCultSpellComponent>(spell, out var spellComp)
            || !ent.Comp.Prepared.Contains(spell)
            || !TryGetEntity(args.Destination, out var rune)
            || !_runes.IsOwnTeleportRune(ent, rune.Value)
            || !_cult.IsMember(passenger)
            || !_blocker.CanInteract(ent, null))
        {
            return;
        }

        if (!_transform.InRange(ent.Owner, passenger, ent.Comp.TeleportRange))
        {
            _popup.PopupEntity(Loc.GetString("blood-cult-teleport-moved"), ent, ent);
            return;
        }

        if (!_charges.TryUseCharge(spell))
            return;

        _runes.Teleport(passenger, Transform(rune.Value).Coordinates);
        _adminLog.Add(LogType.Teleport, LogImpact.Medium, $"{ToPrettyString(ent):player} teleported {ToPrettyString(passenger):target} to {ToPrettyString(rune.Value):rune}");
        PayForSpell((spell, spellComp), ent);
    }

    #endregion

    #region Twisted construction

    [SubscribeLocalEvent]
    private void OnTransmute(Entity<BloodCultTransmuteComponent> ent, ref BloodCultTransmuteEvent args)
    {
        if (args.Handled)
            return;

        if (FindEntry(ent, args.Target) is not { } entry)
        {
            _popup.PopupEntity(Loc.GetString("blood-cult-spell-transmute-invalid"), args.Target, args.Performer);
            return;
        }

        // The spell is only used up once the change is finished
        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, args.Performer, entry.Time, new BloodCultTransmuteDoAfterEvent(entry.Result), ent, args.Target)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
        });
    }

    [SubscribeLocalEvent]
    private void OnTransmuted(Entity<BloodCultTransmuteComponent> ent, ref BloodCultTransmuteDoAfterEvent args)
    {
        if (args.Handled
            || args.Cancelled
            || args.Target is not { } target
            || FindEntry(ent, target) is not { } entry
            || entry.Result != args.Result
            || !TryComp<BloodCultSpellComponent>(ent, out var spell)
            || !_charges.TryUseCharge(ent.Owner))
        {
            return;
        }

        args.Handled = true;
        var coords = _transform.GetMoverCoordinates(target);
        var amount = 1;
        if (TryComp<StackComponent>(target, out var stack))
        {
            amount = entry.Count == null ? stack.Count : 1;
            _stack.TryUse((target, stack), entry.Count ?? stack.Count);
        }
        else
        {
            QueueDel(target);
        }

        var result = Spawn(entry.Result, coords);
        if (HasComp<StackComponent>(result))
            _stack.SetCount(result, amount);

        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(args.User):player} turned {ToPrettyString(target):target} into {ToPrettyString(result):result}");
        PayForSpell((ent, spell), args.User);
    }

    private BloodCultTransmuteEntry? FindEntry(Entity<BloodCultTransmuteComponent> ent, EntityUid target)
    {
        foreach (var entry in ent.Comp.Entries)
        {
            if (entry.Stack is { } stackId)
            {
                if (TryComp<StackComponent>(target, out var stack) && stack.StackTypeId == stackId && stack.Count >= (entry.Count ?? 1))
                    return entry;

                continue;
            }

            if (entry.Prototype is { } prototype && Prototype(target)?.ID == prototype.Id)
                return entry;

            if (entry.Whitelist != null && _whitelist.IsWhitelistPass(entry.Whitelist, target))
                return entry;
        }

        return null;
    }

    #endregion
}
