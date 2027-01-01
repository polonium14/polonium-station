// SPDX-FileCopyrightText: 2025 beck <163376292+widgetbeck@users.noreply.github.com>
// SPDX-FileCopyrightText: 2026 Damian Zieliński <zientasek.pl@gmail.com>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.Replicator; // POLONIUM
using Content.Shared.CombatMode;
using Content.Shared.Interaction.Events;
using Content.Shared.Popups;
using Content.Shared.Tag; // POLONIUM
using Robust.Shared.Timing;

namespace Content.Shared._Impstation.Replicator;

/// <summary>
/// Shared replicator interactions that can run under prediction.
/// </summary>
public abstract partial class SharedReplicatorSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private TagSystem _tag = default!; // POLONIUM

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ReplicatorComponent, AttackAttemptEvent>(OnAttackAttempt);
        SubscribeLocalEvent<ReplicatorComponent, ToggleCombatActionEvent>(OnCombatToggle);
    }

    private void OnAttackAttempt(Entity<ReplicatorComponent> ent, ref AttackAttemptEvent args)
    {
        if (args.Target is not { } target || GetAttackBlocker(target) is not { } blocker)
            return;

        args.Cancel();

        // POLONIUM: CanAttack is also checked without a swing, e.g. for the execution verb in the context menu
        if (args.Weapon == null || !_timing.IsFirstTimePredicted || _timing.CurTime < ent.Comp.NextAttackFailPopup)
            return;

        ent.Comp.NextAttackFailPopup = _timing.CurTime + ent.Comp.AttackFailPopupCooldown;
        _popup.PopupEntity(Loc.GetString(blocker), ent, ent, PopupType.MediumCaution);
        // POLONIUM end
    }

    private LocId? GetAttackBlocker(EntityUid target)
    {
        if (HasComp<ReplicatorComponent>(target))
            return "replicator-on-replicator-attack-fail";

        if (HasComp<ReplicatorNestComponent>(target))
            return "replicator-on-nest-attack-fail";

        // POLONIUM
        if (_tag.HasTag(target, SharedReplicatorHiveSystem.StructureTag))
            return "replicator-on-structure-attack-fail";

        return null;
    }

    private void OnCombatToggle(Entity<ReplicatorComponent> ent, ref ToggleCombatActionEvent args)
    {
        if (!TryComp<CombatModeComponent>(ent, out var combat))
            return;

        _appearance.SetData(ent, ReplicatorVisuals.Combat, combat.IsInCombatMode);
    }
}
