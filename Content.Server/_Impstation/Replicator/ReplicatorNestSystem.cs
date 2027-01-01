// SPDX-FileCopyrightText: 2025 ALooseGoose <ALooseGoosey@gmail.com>
// SPDX-FileCopyrightText: 2025 beck <163376292+widgetbeck@users.noreply.github.com>
// SPDX-FileCopyrightText: 2026 Damian Zieliński <zientasek.pl@gmail.com>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server._Polonium.Replicator; // POLONIUM
using Content.Server.Storage.EntitySystems;
using Content.Shared._Impstation.Replicator;
using Content.Shared._Polonium.Replicator.Components; // POLONIUM
using Content.Shared.Chasm;
using Content.Shared.Construction.Components;
using Content.Shared.Destructible;
using Content.Shared.GameTicking;
using Content.Shared.Humanoid;
using Content.Shared.Item;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Pinpointer;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Content.Shared.StepTrigger.Components;
using Content.Shared.StepTrigger.Systems;
using Content.Shared.Storage;
using Content.Shared.Storage.Components;
using Content.Shared.Whitelist;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Server._Impstation.Replicator;

public sealed partial class ReplicatorNestSystem : SharedReplicatorNestSystem
{
    private static readonly ProtoId<ItemSizePrototype> LargeSize = "Large";
    private static readonly ProtoId<ItemSizePrototype> HugeSize = "Huge";
    private static readonly ProtoId<ItemSizePrototype> GinormousSize = "Ginormous";

    [Dependency] private EntityStorageSystem _entityStorage = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private NavMapSystem _navMap = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedItemSystem _item = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private StepTriggerSystem _stepTrigger = default!;
    [Dependency] private ReplicatorHiveSystem _hive = default!; // POLONIUM
    [Dependency] private ReplicatorQueenSystem _queen = default!; // POLONIUM

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ReplicatorNestComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<ReplicatorNestComponent, EntityCompletedFallingIntoChasmEvent>(OnCompletedFalling);
        SubscribeLocalEvent<ReplicatorNestComponent, DestructionEventArgs>(OnDestruction);
        SubscribeLocalEvent<RoundEndTextAppendEvent>(OnRoundEndTextAppend);
    }

    private void OnMapInit(Entity<ReplicatorNestComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.NextUpgradeAt = ent.Comp.UpgradeAt;
    }

    private void OnCompletedFalling(Entity<ReplicatorNestComponent> ent, ref EntityCompletedFallingIntoChasmEvent args)
    {
        var uid = args.Faller.Owner;

        if (TryComp<EntityStorageComponent>(uid, out var entityStorage))
            _entityStorage.EmptyContents(uid, entityStorage);

        if (TryComp<StorageComponent>(uid, out var storage))
            _container.EmptyContainer(storage.Container, true);

        Digest(ent, uid);
    }

    private void Digest(Entity<ReplicatorNestComponent> ent, EntityUid uid)
    {
        if (_whitelist.IsWhitelistPass(ent.Comp.Blacklist, uid))
            return;

        var points = GetPoints(ent.Comp, uid);

        // POLONIUM
        if (TryComp<ReplicatorHiveComponent>(ent, out var hive))
        {
            // Replisteel only refunds the budget, or printed sheets could be fed back to grow the nest.
            if (_hive.GetStoredBudget((ent, hive), uid) is > 0 and var refund)
            {
                _hive.AddBudget((ent, hive), refund);
                return;
            }

            _hive.AddPoints((ent, hive), HasComp<ReplicatorComponent>(uid) ? points + hive.DeadReplicatorPoints : points);
        }
        // POLONIUM end

        ent.Comp.TotalPoints += points;
        if (ent.Comp.TotalPoints >= ent.Comp.NextUpgradeAt)
            LevelUp(ent);
    }

    private int GetPoints(ReplicatorNestComponent nest, EntityUid uid)
    {
        if (TryComp<StackComponent>(uid, out var stack))
            return stack.Count;

        if (TryComp<ItemComponent>(uid, out var item))
            return 1 + GetSizeBonus(_item.GetSizePrototype(item.Size));

        if (HasComp<AnchorableComponent>(uid))
            return 4;

        if (HasComp<ReplicatorComponent>(uid) || !HasComp<MobStateComponent>(uid))
            return 1;

        var bonus = HasComp<HumanoidProfileComponent>(uid) ? nest.BonusPointsHumanoid : nest.BonusPointsAlive;
        return 1 + bonus * nest.CurrentLevel;
    }

    private int GetSizeBonus(ItemSizePrototype size)
    {
        if (size >= _item.GetSizePrototype(GinormousSize))
            return 3;

        if (size == _item.GetSizePrototype(HugeSize))
            return 2;

        return size == _item.GetSizePrototype(LargeSize) ? 1 : 0;
    }

    private void LevelUp(Entity<ReplicatorNestComponent> ent)
    {
        ent.Comp.CurrentLevel++;
        ent.Comp.NextUpgradeAt += ent.Comp.UpgradeAt * Math.Min(ent.Comp.CurrentLevel, ent.Comp.EndgameLevel);
        Dirty(ent);

        if (!Loc.TryGetString($"replicator-nest-level{ent.Comp.CurrentLevel}", out var message))
            message = Loc.GetString("replicator-nest-levelup");

        _popup.PopupEntity(message, ent);

        if (ent.Comp.CurrentLevel == ent.Comp.EndgameLevel && TryComp<StepTriggerComponent>(ent, out var stepTrigger))
            _stepTrigger.SetIgnoreWeightless((ent, stepTrigger), true);

        // POLONIUM
        var ev = new ReplicatorNestLevelUpEvent(ent.Comp.CurrentLevel);
        RaiseLocalEvent(ent, ref ev);
    }

    private void OnDestruction(Entity<ReplicatorNestComponent> ent, ref DestructionEventArgs args)
    {
        foreach (var spawner in ent.Comp.UnclaimedSpawners)
        {
            QueueDel(spawner);
        }

        ent.Comp.UnclaimedSpawners.Clear();

        foreach (var replicator in ent.Comp.SpawnedMinions)
        {
            if (HasComp<ReplicatorComponent>(replicator) && _mobState.IsAlive(replicator))
                _popup.PopupEntity(Loc.GetString("replicator-nest-destroyed"), replicator, replicator);
        }

        _queen.UpdateHive(ent, nestLost: true); // POLONIUM: the queen and her nest action are picked there
    }

    private void OnRoundEndTextAppend(ref RoundEndTextAppendEvent args)
    {
        var any = false;
        var query = AllEntityQuery<ReplicatorNestComponent>();
        while (query.MoveNext(out var uid, out var nest))
        {
            if (!any)
                args.AddLine("");

            any = true;
            args.AddLine(Loc.GetString(
                "replicator-nest-end-of-round",
                ("location", _navMap.GetNearestBeaconString(uid, onlyName: true)),
                ("level", nest.CurrentLevel),
                ("points", nest.TotalPoints),
                ("replicators", nest.SpawnedMinions.Count)));
        }

        if (any)
            args.AddLine("");
    }
}
