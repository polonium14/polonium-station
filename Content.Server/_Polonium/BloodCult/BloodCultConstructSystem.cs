// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Server._Polonium.BloodCult.Components;
using Content.Server.Actions;
using Content.Server.Administration.Logs;
using Content.Server.Ghost.Roles.Components;
using Content.Server.Mind;
using Content.Server.Popups;
using Content.Server.Roles;
using Content.Shared._Polonium.BloodCult;
using Content.Shared._Polonium.BloodCult.Components;
using Content.Shared._Polonium.BloodCult.Prototypes;
using Content.Shared.Bible.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Coordinates.Helpers;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.Interaction;
using Content.Shared.Maps;
using Content.Shared.Mind.Components;
using Content.Shared.Popups;
using Content.Shared.Weapons.Melee.Events;
using Robust.Server.Audio;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;

namespace Content.Server._Polonium.BloodCult;

/// <summary>
/// Soul shards, construct shells and what constructs can do.
/// </summary>
public sealed partial class BloodCultConstructSystem : EntitySystem
{
    [Dependency] private ActionsSystem _actions = default!;
    [Dependency] private AppearanceSystem _appearance = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private BloodCultRuleSystem _rule = default!;
    [Dependency] private BloodCultRuneSystem _runes = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private MindSystem _mind = default!;
    [Dependency] private PointLightSystem _light = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private RoleSystem _role = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private TileSystem _tile = default!;
    [Dependency] private TurfSystem _turf = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private static readonly Color BlessedLight = Color.FromHex("#7FD7FF");

    public override void Initialize()
    {
        base.Initialize();

        Subs.BuiEvents<SoulShardComponent>(BloodCultUiKey.Pick, subs =>
        {
            subs.Event<BloodCultPickMessage>(OnFormPicked);
        });
    }

    #region Shards

    [SubscribeLocalEvent]
    private void OnShardMindAdded(Entity<SoulShardComponent> ent, ref MindAddedMessage args)
    {
        _appearance.SetData(ent, SoulShardVisuals.HasMind, true);
        _light.SetEnabled(ent, true);
        GiveRole(ent, args.Mind);
    }

    [SubscribeLocalEvent]
    private void OnShardMindRemoved(Entity<SoulShardComponent> ent, ref MindRemovedMessage args)
    {
        if (TerminatingOrDeleted(ent))
            return;

        _appearance.SetData(ent, SoulShardVisuals.HasMind, false);
        _light.SetEnabled(ent, false);
    }

    private void GiveRole(Entity<SoulShardComponent> ent, EntityUid mind)
    {
        if (ent.Comp.Blessed)
        {
            _role.MindRemoveRole<BloodCultConstructRoleComponent>(mind);
            _role.MindAddRole(mind, ent.Comp.PurifiedRole, null, true);
        }
        else if (_rule.TryGetRule(ent, out var rule) && !_role.MindHasRole<BloodCultConstructRoleComponent>(mind))
        {
            _role.MindAddRole(mind, rule.Comp.ConstructRole, null, true);
        }
    }

    [SubscribeLocalEvent]
    private void OnShardInteract(Entity<SoulShardComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || ent.Comp.Blessed || !TryComp<BibleComponent>(args.Used, out var bible) || !HasComp<BibleUserComponent>(args.User))
            return;

        args.Handled = true;
        ent.Comp.Blessed = true;
        _rule.RemoveMember(ent);
        _appearance.SetData(ent, SoulShardVisuals.Blessed, true);
        _light.SetColor(ent, BlessedLight);
        _audio.PlayPvs(bible.HealSound, ent);
        _popup.PopupEntity(Loc.GetString("blood-cult-shard-blessed"), ent, PopupType.Medium);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(args.User):player} purified {ToPrettyString(ent):shard}");

        if (_mind.TryGetMind(ent, out var mindId, out _))
            GiveRole(ent, mindId);

        if (TryComp<GhostRoleComponent>(ent, out var ghostRole))
        {
            ghostRole.RoleName = ent.Comp.PurifiedRoleName;
            ghostRole.RoleDescription = ent.Comp.PurifiedRoleDescription;
        }
    }

    #endregion

    #region Shells

    [SubscribeLocalEvent]
    private void OnShardInsertAttempt(Entity<ConstructShellComponent> ent, ref ItemSlotInsertAttemptEvent args)
    {
        if (args.Cancelled || args.Slot.ID != ent.Comp.Slot || _mind.TryGetMind(args.Item, out _, out _))
            return;

        args.Cancelled = true;
        // The slot is also checked for verbs and by smart equip, and only a real attempt should be answered
        if (args.ShowPopup && args.User is { } user)
            _popup.PopupEntity(Loc.GetString("blood-cult-shell-no-soul"), ent, user);
    }

    [SubscribeLocalEvent]
    private void OnShardInserted(Entity<ConstructShellComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID != ent.Comp.Slot || !TryComp<SoulShardComponent>(args.Entity, out var shard))
            return;

        _actions.AddAction(args.Entity, ref shard.FormActionEntity, shard.FormAction);
        OpenForms((args.Entity, shard));
    }

    [SubscribeLocalEvent]
    private void OnShardRemoved(Entity<ConstructShellComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID != ent.Comp.Slot || TerminatingOrDeleted(args.Entity) || !TryComp<SoulShardComponent>(args.Entity, out var shard))
            return;

        _ui.CloseUi(args.Entity, BloodCultUiKey.Pick);
        _actions.RemoveAction(args.Entity, shard.FormActionEntity);
    }

    [SubscribeLocalEvent]
    private void OnFormAction(Entity<SoulShardComponent> ent, ref BloodCultSpellMenuEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        OpenForms(ent);
    }

    private void OpenForms(Entity<SoulShardComponent> ent)
    {
        if (GetShell(ent) is not { } shell)
            return;

        var entries = GetForms(ent, shell).Select(form => new BloodCultPickEntry(form, form)).ToList();
        _ui.SetUiState(ent.Owner, BloodCultUiKey.Pick, new BloodCultPickState(entries));
        _ui.OpenUi(ent.Owner, BloodCultUiKey.Pick, ent.Owner);
    }

    private Entity<ConstructShellComponent>? GetShell(EntityUid shard)
    {
        return _container.TryGetContainingContainer((shard, null, null), out var container)
            && TryComp<ConstructShellComponent>(container.Owner, out var shell)
            && container.ID == shell.Slot
                ? (container.Owner, shell)
                : null;
    }

    private List<Robust.Shared.Prototypes.EntProtoId> GetForms(Entity<SoulShardComponent> shard, Entity<ConstructShellComponent> shell)
    {
        return shard.Comp.Blessed ? shell.Comp.PurifiedForms : shell.Comp.Forms;
    }

    private void OnFormPicked(Entity<SoulShardComponent> ent, ref BloodCultPickMessage args)
    {
        _ui.CloseUi(ent.Owner, BloodCultUiKey.Pick);
        if (args.Actor != ent.Owner
            || GetShell(ent) is not { } shell
            || !GetForms(ent, shell).Contains(args.Id)
            || !_mind.TryGetMind(ent, out var mindId, out var mind))
        {
            return;
        }

        var construct = Spawn(args.Id, Transform(shell).Coordinates.SnapToGrid(EntityManager));
        if (_rule.TryGetRule(ent, out var rule))
        {
            _rule.AddMember(construct, rule);
            _rule.AddDeed(rule, CultDeed.ConstructMade, args.Id);
        }

        _mind.TransferTo(mindId, construct, mind: mind);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(construct):player} became a construct");
        // The shard is inside, so it goes away together with the shell
        QueueDel(shell);
    }

    #endregion

    #region Abilities

    [SubscribeLocalEvent]
    private void OnArtificerHit(Entity<ArtificerHealComponent> ent, ref MeleeHitEvent args)
    {
        if (!args.IsHit || args.HitEntities.Count == 0 || !args.HitEntities.All(HasComp<CultConstructComponent>))
            return;

        args.Handled = true;
        foreach (var target in args.HitEntities)
        {
            _damageable.TryChangeDamage(target, ent.Comp.Damage, true, false, ent);
            _popup.PopupEntity(Loc.GetString("blood-cult-construct-mended"), target, ent);
        }
    }

    [SubscribeLocalEvent]
    private void OnConjure(Entity<CultConstructComponent> ent, ref BloodCultConjureEvent args)
    {
        if (args.Handled || !_rule.TryGetRule(ent, out var rule))
            return;

        var coords = Transform(ent).Coordinates.SnapToGrid(EntityManager);
        if (ProtoMan.TryIndex(args.Rune, out var rune))
        {
            if (_runes.GetDrawProblem(ent, rule, rune) is { } problem)
            {
                _popup.PopupEntity(problem, ent, ent, PopupType.MediumCaution);
                return;
            }

            _runes.SpawnRune(ent, coords, rune, rule);
        }

        if (args.Entity is { } proto)
        {
            var conjured = Spawn(proto, coords);
            if (HasComp<SoulShardComponent>(conjured))
                _rule.AddMember(conjured, rule);
        }

        if (args.Tile is { } tileId)
        {
            if (!_turf.TryGetTileRef(coords, out var tile) || tile.Value.Tile.TypeId == ProtoMan.Index(tileId).TileId)
                return;

            _tile.ReplaceTile(tile.Value, ProtoMan.Index(tileId));
        }

        args.Handled = true;
    }

    #endregion
}
