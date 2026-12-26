// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Server._Polonium.Body;
using Content.Server._Polonium.Photography;
using Content.Server.Administration.Logs;
using Content.Server.Popups;
using Content.Shared._Polonium.Spy;
using Content.Shared._Shitmed.Medical.Surgery.Wounds.Components;
using Content.Shared.ActionBlocker;
using Content.Shared.Body;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Objectives.Components;
using Content.Shared.PDA;
using Content.Shared.Popups;
using Content.Shared.Roles;
using Content.Shared.Storage;
using Content.Shared.Storage.Components;
using Content.Shared.Stunnable;
using Content.Shared.Verbs;
using Robust.Server.Audio;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.GameStates;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Spy;

/// <summary>
/// The PDA side of the spy: scanning bounty targets, picking rewards up and moving the uplink to another PDA.
/// Runs only on the server, because the client must not know the bounties of others.
/// </summary>
public sealed partial class SpyUplinkSystem : EntitySystem
{
    [Dependency] private ActionBlockerSystem _blocker = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private BodyDebugSystem _bodyDebug = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ItemSlotsSystem _slots = default!;
    [Dependency] private OrganRelationSystem _organs = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedRoleSystem _role = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private SpyRuleSystem _rule = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private static readonly EntProtoId TakenEffect = "EffectFlashBluespace";

    #region Uplink

    /// <summary>
    /// Clients know the interfaces of every PDA they see, so an interface only on uplinks would give the spies away.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnPdaMapInit(Entity<PdaComponent> ent, ref MapInitEvent args)
    {
        _ui.SetUi(ent.Owner, SpyUplinkUiKey.Key, new InterfaceData("SpyUplinkBoundUserInterface"));
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<SpyUplinkComponent> ent, ref ComponentShutdown args)
    {
        _ui.CloseUi(ent.Owner, SpyUplinkUiKey.Key);
    }

    [SubscribeLocalEvent]
    private void OnGetStateAttempt(Entity<SpyUplinkComponent> ent, ref ComponentGetStateAttemptEvent args)
    {
        // No player means a replay.
        if (args.Player is { } player && !CanOpen(ent, player.AttachedEntity))
            args.Cancelled = true;
    }

    /// <summary>
    /// Spies can use any uplink. Others only find out about one that still holds a reward.
    /// </summary>
    private bool CanOpen(Entity<SpyUplinkComponent> ent, EntityUid? user)
    {
        return ent.Comp.Rewards.Count > 0 || user is { } uid && TryGetSpy(uid, out _, out _);
    }

    public void DirtyUplinks()
    {
        var query = EntityQueryEnumerator<SpyUplinkComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            Dirty(uid, comp);
        }
    }

    /// <summary>
    /// Makes a PDA the uplink of a spy. Their previous one stops working, but keeps rewards that were not picked up.
    /// </summary>
    public bool TryMakeUplink(EntityUid pda, EntityUid mind)
    {
        if (!HasComp<PdaComponent>(pda) ||
            HasComp<SpyUplinkComponent>(pda) ||
            !_role.MindHasRole<SpyRoleComponent>(mind, out var role))
            return false;

        if (TryComp<SpyUplinkComponent>(role.Value.Comp2.Uplink, out var old))
        {
            old.OwnerMind = null;
            if (old.Rewards.Count == 0)
                RemComp(role.Value.Comp2.Uplink.Value, old);
        }

        role.Value.Comp2.Uplink = pda;
        var uplink = EnsureComp<SpyUplinkComponent>(pda);
        uplink.OwnerMind = mind;
        Dirty(pda, uplink);
        return true;
    }

    [SubscribeLocalEvent]
    private void OnGetPdaVerbs(Entity<PdaComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanComplexInteract || !args.CanAccess || HasComp<SpyUplinkComponent>(ent) || !TryGetSpy(args.User, out _, out var rule))
            return;

        var user = args.User;
        var time = rule.Value.Comp.MakeUplinkTime;
        args.Verbs.Add(new Verb
        {
            Text = Loc.GetString("spy-uplink-verb-make"),
            Act = () => _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, user, time, new SpyMakeUplinkDoAfterEvent(), ent, ent)
            {
                BreakOnMove = true,
                BreakOnDamage = true,
                NeedHand = true,
            }),
        });
    }

    [SubscribeLocalEvent]
    private void OnUplinkMade(Entity<PdaComponent> ent, ref SpyMakeUplinkDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || !_mind.TryGetMind(args.User, out var mind, out _) || !TryMakeUplink(ent, mind))
            return;

        args.Handled = true;
        _popup.PopupEntity(Loc.GetString("spy-uplink-made"), ent, args.User);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(args.User):player} turned {ToPrettyString(ent):entity} into a spy uplink");
    }

    [SubscribeLocalEvent]
    private void OnExamined(Entity<SpyUplinkComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.OwnerMind is { } owner && _mind.TryGetMind(args.Examiner, out var mind, out _) && mind == owner)
            args.PushMarkup(Loc.GetString("spy-uplink-examine"));
    }

    public bool TryGetSpy(
        EntityUid user,
        [NotNullWhen(true)] out Entity<SpyRoleComponent>? spy,
        [NotNullWhen(true)] out Entity<SpyRuleComponent>? rule)
    {
        spy = null;
        rule = null;
        if (!_mind.TryGetMind(user, out var mind, out _) ||
            !_role.MindHasRole<SpyRoleComponent>(mind, out var role) ||
            role.Value.Comp2.Rule is not { } ruleUid ||
            !TryComp<SpyRuleComponent>(ruleUid, out var ruleComp))
            return false;

        spy = (role.Value.Owner, role.Value.Comp2);
        rule = (ruleUid, ruleComp);
        return true;
    }

    #endregion

    #region Window

    [SubscribeLocalEvent]
    private void OnShowUplink(Entity<SpyUplinkComponent> ent, ref PdaShowSpyUplinkMessage args)
    {
        if (CanOpen(ent, args.Actor))
            _ui.OpenUi(ent.Owner, SpyUplinkUiKey.Key, args.Actor);
    }

    [SubscribeLocalEvent]
    private void OnQuery(Entity<SpyUplinkComponent> ent, ref SpyUplinkQueryMessage args)
    {
        UpdateWindow(ent, args.Actor);
    }

    public void UpdateAllWindows()
    {
        var query = EntityQueryEnumerator<SpyUplinkComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            UpdateWindows((uid, comp));
        }
    }

    private void UpdateWindows(Entity<SpyUplinkComponent> ent)
    {
        foreach (var actor in _ui.GetActors(ent.Owner, SpyUplinkUiKey.Key).ToArray())
        {
            UpdateWindow(ent, actor);
        }
    }

    private void UpdateWindow(Entity<SpyUplinkComponent> ent, EntityUid viewer)
    {
        List<SpyBountyInfo>? bounties = null;
        var nextRefresh = TimeSpan.Zero;
        if (TryGetSpy(viewer, out _, out var rule) && _mind.TryGetMind(viewer, out var mind, out _))
        {
            nextRefresh = rule.Value.Comp.NextRefresh;
            bounties = rule.Value.Comp.Bounties
                .Select(bounty => new SpyBountyInfo(
                    bounty.Proto.Difficulty,
                    bounty.Claimed ? SpyBountyStatus.Claimed :
                    _rule.IsBlocked(bounty, mind) ? SpyBountyStatus.Blocked : SpyBountyStatus.Available,
                    bounty.Name,
                    bounty.Description,
                    bounty.Icon,
                    bounty.IconEntity,
                    bounty.Reward))
                .ToList();
        }

        _ui.ServerSendUiMessage(ent.Owner, SpyUplinkUiKey.Key, new SpyUplinkContentsMessage(bounties, nextRefresh, ent.Comp.Rewards.ToList()), viewer);
    }

    [SubscribeLocalEvent]
    private void OnCollect(Entity<SpyUplinkComponent> ent, ref SpyUplinkCollectMessage args)
    {
        // The client names the reward, so only what is really waiting here may be given out.
        if (!ent.Comp.Rewards.Contains(args.Reward) ||
            !ProtoMan.TryIndex(args.Reward, out var listing) ||
            listing.ProductEntity is not { } product ||
            !ent.Comp.Rewards.Remove(args.Reward))
            return;

        var item = SpawnAtPosition(product, Transform(args.Actor).Coordinates);
        _hands.PickupOrDrop(args.Actor, item);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(args.Actor):player} took {ToPrettyString(item):entity} from the spy uplink {ToPrettyString(ent):entity}");

        UpdateWindows(ent);

        // Kept only because of the reward after the spy moved to another PDA.
        if (ent.Comp.OwnerMind == null && ent.Comp.Rewards.Count == 0)
            RemCompDeferred(ent, ent.Comp);
    }

    #endregion

    #region Scanning

    /// <summary>
    /// Clipboards, belts and other containers use up the click before <see cref="OnAfterInteract"/>, so a target that fits comes first.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnBeforeInteract(Entity<SpyUplinkComponent> ent, ref BeforeRangedInteractEvent args)
    {
        if (args.Handled ||
            !args.CanReach ||
            args.Target is not { } target ||
            !TryGetSpy(args.User, out _, out var rule) ||
            FindBounty(rule.Value, args.User, target, out _) == null)
            return;

        // Also when a scan is already running, or a second click would put the PDA away.
        args.Handled = true;
        TryScan(ent, args.User, target);
    }

    [SubscribeLocalEvent]
    private void OnAfterInteract(Entity<SpyUplinkComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target || !TryGetSpy(args.User, out _, out _))
            return;

        // Anything else is left to the cartridges, like the log probe.
        args.Handled = TryScan(ent, args.User, target);
    }

    /// <summary>
    /// Photographs are smaller than a PDA, so showing one to the uplink works as well.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnInteractUsing(Entity<SpyUplinkComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !HasComp<PhotographSubjectComponent>(args.Used) || !TryGetSpy(args.User, out _, out _))
            return;

        args.Handled = true;
        TryScan(ent, args.User, args.Used);
    }

    [SubscribeLocalEvent]
    private void OnGetUtilityVerbs(Entity<SpyUplinkComponent> ent, ref GetVerbsEvent<UtilityVerb> args)
    {
        if (!args.CanComplexInteract || !args.CanAccess || args.Target == ent.Owner || !TryGetSpy(args.User, out _, out _))
            return;

        var user = args.User;
        var target = args.Target;
        args.Verbs.Add(new UtilityVerb
        {
            Text = Loc.GetString("spy-uplink-verb-scan"),
            Act = () => TryScan(ent, user, target),
        });
    }

    private SpyBounty? FindBounty(Entity<SpyRuleComponent> rule, EntityUid user, EntityUid target, out LocId failure)
    {
        failure = "spy-uplink-scan-wrong-target";
        foreach (var candidate in rule.Comp.Bounties)
        {
            if (CanClaim(candidate, user, target, out _, out var reason))
                return candidate;

            failure = reason ?? failure;
        }

        return null;
    }

    /// <summary>
    /// Starts scanning if the target fits a bounty this spy can claim. Otherwise tells them why not.
    /// </summary>
    public bool TryScan(Entity<SpyUplinkComponent> ent, EntityUid user, EntityUid target)
    {
        // A scan whose user was deleted never reports its end, so the component alone does not mean that one is running.
        if (TryComp<SpyScannerComponent>(ent, out var running) && _timing.CurTime < running.EndTime ||
            !TryGetSpy(user, out _, out var rule))
            return false;

        if (FindBounty(rule.Value, user, target, out var failure) is not { } bounty)
        {
            _popup.PopupEntity(Loc.GetString(failure, ("target", Identity.Entity(target, EntityManager))), target, user, PopupType.MediumCaution);
            return false;
        }

        var time = bounty.Proto.ScanTime;
        if (!_doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, user, time, new SpyScanDoAfterEvent(bounty.Id), ent, target, ent)
            {
                BreakOnMove = true,
                BreakOnDamage = true,
                NeedHand = true,
            }))
            return false;

        _audio.PlayPvs(ent.Comp.ScanStartSound, ent);

        var scanner = EnsureComp<SpyScannerComponent>(ent);
        scanner.Target = target;
        scanner.StartTime = _timing.CurTime;
        scanner.EndTime = _timing.CurTime + time;
        Dirty(ent, scanner);
        return true;
    }

    [SubscribeLocalEvent]
    private void OnScanned(Entity<SpyUplinkComponent> ent, ref SpyScanDoAfterEvent args)
    {
        RemCompDeferred<SpyScannerComponent>(ent);

        if (args.Cancelled || args.Handled || args.Target is not { } target || !TryGetSpy(args.User, out var spy, out var rule))
            return;

        args.Handled = true;

        // Another spy may have been faster and the list may have changed in the meantime.
        var id = args.Bounty;
        if (rule.Value.Comp.Bounties.FirstOrDefault(bounty => bounty.Id == id) is not { } bounty)
        {
            _popup.PopupEntity(Loc.GetString("spy-uplink-scan-expired"), ent, args.User, PopupType.MediumCaution);
            return;
        }

        if (!CanClaim(bounty, args.User, target, out var item, out var reason) ||
            !TryTake(bounty, item.Value, target, rule.Value.Comp.VictimStunTime))
        {
            _popup.PopupEntity(Loc.GetString(reason ?? "spy-uplink-scan-wrong-target", ("target", Identity.Entity(target, EntityManager))),
                target, args.User, PopupType.MediumCaution);
            return;
        }

        _rule.Claim(rule.Value, bounty, spy.Value);
        ent.Comp.Rewards.Add(bounty.Reward);
        Dirty(ent);

        _audio.PlayPvs(ent.Comp.ScanEndSound, ent);
        _popup.PopupEntity(Loc.GetString("spy-uplink-scan-done", ("reward", _rule.GetRewardName(bounty.Reward))), ent, args.User);
        UpdateAllWindows();
    }

    /// <summary>
    /// Whether scanning the target would claim this bounty.
    /// </summary>
    /// <param name="item">What would be taken away.</param>
    /// <param name="reason">Set when the target is right, but something else stands in the way.</param>
    private bool CanClaim(SpyBounty bounty, EntityUid user, EntityUid target, [NotNullWhen(true)] out EntityUid? item, out LocId? reason)
    {
        reason = null;
        if (!TryMatch(bounty, target, out item, out reason))
            return false;

        if (bounty.Claimed)
            reason = "spy-uplink-scan-claimed";
        else if (!_mind.TryGetMind(user, out var mind, out _) || _rule.IsBlocked(bounty, mind))
            reason = "spy-uplink-scan-blocked";
        else if (TryComp<MindContainerComponent>(item, out var container) && container.HasMind)
            reason = "spy-uplink-scan-has-mind";
        else if (target == bounty.Person && !IsHelpless(target))
            reason = "spy-uplink-scan-not-helpless";

        return reason == null;
    }

    private bool TryMatch(SpyBounty bounty, EntityUid target, [NotNullWhen(true)] out EntityUid? item, out LocId? reason)
    {
        item = null;
        reason = null;
        if (TerminatingOrDeleted(target) || EntityManager.IsQueuedForDeletion(target))
            return false;

        if (bounty.IsPhoto)
        {
            if (!TryComp<PhotographSubjectComponent>(target, out var photo) || photo.Subject != bounty.Person)
                return false;

            if (!photo.Alive)
                reason = "spy-uplink-scan-photo-dead";
            else if (bounty.PhotoBeacon is { } beacon && !_rule.IsBeacon(photo.Beacon, beacon))
                reason = "spy-uplink-scan-photo-place";

            item = target;
            return reason == null;
        }

        if (bounty.Group is { } group)
        {
            if (!TryComp<StealTargetComponent>(target, out var steal) || !steal.StealGroup.Contains(group))
                return false;

            item = target;
            return true;
        }

        foreach (var entity in bounty.Entities)
        {
            if (TerminatingOrDeleted(entity))
                continue;

            // The person it belongs to, or a PDA with the wanted card in it.
            if (entity == target ||
                (target == bounty.Person || HasComp<PdaComponent>(target)) && IsInside(entity, target))
            {
                item = entity;
                return true;
            }
        }

        return false;
    }

    private bool IsInside(EntityUid item, EntityUid holder)
    {
        return _container.GetContainingContainers(item).Any(container => container.Owner == holder);
    }

    private bool IsHelpless(EntityUid person)
    {
        return !_blocker.CanInteract(person, null);
    }

    /// <summary>
    /// Takes the item away for good. Whatever was inside stays.
    /// </summary>
    private bool TryTake(SpyBounty bounty, EntityUid item, EntityUid target, TimeSpan stunTime)
    {
        var name = Name(item);
        var isVictim = target == bounty.Person;
        List<EntityUid> taken = [item];

        if (isVictim && HasComp<OrganComponent>(item))
        {
            // The hand goes together with the arm.
            taken.AddRange(_organs.AllChildren(item).Select(child => child.Owner));
            var removed = HasComp<WoundableComponent>(item)
                ? _bodyDebug.TryAmputate(target, item)
                : _bodyDebug.TryRemoveOrgan(target, item);
            if (!removed)
                return false;
        }

        _adminLog.Add(LogType.EntityDelete, LogImpact.High, $"Spy bounty '{bounty.Proto.ID}' took {ToPrettyString(item):entity} (scanned {ToPrettyString(target):target})");

        SpawnAtPosition(TakenEffect, Transform(target).Coordinates);
        foreach (var uid in taken)
        {
            if (TerminatingOrDeleted(uid))
                continue;

            DropContents(uid);
            QueueDel(uid);
        }

        if (isVictim)
        {
            _stun.TryUpdateParalyzeDuration(target, stunTime);
            _popup.PopupEntity(Loc.GetString("spy-uplink-victim", ("item", name)), target, target, PopupType.LargeCaution);
        }

        return true;
    }

    /// <summary>
    /// Leaves cards, stored items and people behind, but not the parts something is made of.
    /// </summary>
    private void DropContents(EntityUid uid)
    {
        if (!TryComp<ContainerManagerComponent>(uid, out var manager))
            return;

        foreach (var container in _container.GetAllContainers(uid, manager).ToArray())
        {
            var isStorage = container.ID == StorageComponent.ContainerId ||
                            container == CompOrNull<EntityStorageComponent>(uid)?.Contents ||
                            HasComp<ItemSlotsComponent>(uid) && _slots.TryGetSlot(uid, container.ID, out _);

            foreach (var contained in container.ContainedEntities.ToArray())
            {
                if (isStorage || HasComp<MindContainerComponent>(contained))
                    _container.Remove(contained, container, force: true);
            }
        }
    }

    #endregion
}
