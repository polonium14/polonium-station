// SPDX-FileCopyrightText: 2025 beck <163376292+widgetbeck@users.noreply.github.com>
// SPDX-FileCopyrightText: 2026 ALooseGoose <ALooseGoosey@gmail.com>
// SPDX-FileCopyrightText: 2026 Damian Zieliński <zientasek.pl@gmail.com>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.Replicator; // POLONIUM
using Content.Shared._Polonium.Replicator.Components; // POLONIUM
using Content.Shared.Actions;
using Content.Shared.Chasm;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.StepTrigger.Systems;

namespace Content.Shared._Impstation.Replicator;

/// <summary>
/// Decides what falls into a nest. The fall itself is handled by <see cref="ChasmSystem"/>.
/// </summary>
public abstract partial class SharedReplicatorNestSystem : EntitySystem
{
    [Dependency] private PullingSystem _pulling = default!;
    [Dependency] private SharedReplicatorHiveSystem _hive = default!; // POLONIUM

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ReplicatorNestComponent, StepTriggerAttemptEvent>(OnStepTriggerAttempt);
        SubscribeLocalEvent<ReplicatorNestComponent, EntityStartFallingAttemptEvent>(OnStartFallingAttempt);
        SubscribeLocalEvent<ReplicatorNestComponent, EntityStartedFallingIntoChasmEvent>(OnStartedFalling);
    }

    // POLONIUM: printed sheets spawn on top of the nest and would fall straight back in
    private void OnStepTriggerAttempt(Entity<ReplicatorNestComponent> ent, ref StepTriggerAttemptEvent args)
    {
        if (HasComp<ReplicatorNestPrintComponent>(args.Tripper))
            args.Cancelled = true;
    }

    private void OnStartFallingAttempt(Entity<ReplicatorNestComponent> ent, ref EntityStartFallingAttemptEvent args)
    {
        if (!_hive.CanDigest(args.Faller))
            args.Cancelled = true;
    }

    private void OnStartedFalling(Entity<ReplicatorNestComponent> ent, ref EntityStartedFallingIntoChasmEvent args)
    {
        if (TryComp<PullableComponent>(args.Faller, out var pullable) && pullable.BeingPulled)
            _pulling.TryStopPull(args.Faller, pullable);
    }
}

public sealed partial class ReplicatorSpawnNestActionEvent : InstantActionEvent;

// POLONIUM
[ByRefEvent]
public readonly record struct ReplicatorNestLevelUpEvent(int Level);
