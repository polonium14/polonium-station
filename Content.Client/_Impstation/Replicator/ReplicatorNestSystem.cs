// SPDX-FileCopyrightText: 2026 A-Loose-Goose <237446272+A-Loose-Goose@users.noreply.github.com>
// SPDX-FileCopyrightText: 2026 beck <163376292+widgetbeck@users.noreply.github.com>
// SPDX-FileCopyrightText: 2026 Damian Zieliński <zientasek.pl@gmail.com>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Impstation.Replicator;
using Robust.Client.GameObjects;

namespace Content.Client._Impstation.Replicator;

public sealed partial class ReplicatorNestSystem : SharedReplicatorNestSystem
{
    private static readonly ReplicatorNestVisuals[] LevelLayers =
        [ReplicatorNestVisuals.Level1, ReplicatorNestVisuals.Level2, ReplicatorNestVisuals.Level3];

    [Dependency] private SpriteSystem _sprite = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ReplicatorNestComponent, ComponentStartup>(OnNestStartup);
        SubscribeLocalEvent<ReplicatorNestComponent, AfterAutoHandleStateEvent>(OnNestState);
    }

    private void OnNestStartup(Entity<ReplicatorNestComponent> ent, ref ComponentStartup args)
    {
        UpdateNestVisuals(ent);
    }

    private void OnNestState(Entity<ReplicatorNestComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        UpdateNestVisuals(ent);
    }

    private void UpdateNestVisuals(Entity<ReplicatorNestComponent> ent)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        for (var i = 0; i < LevelLayers.Length; i++)
        {
            if (_sprite.LayerMapTryGet((ent.Owner, sprite), LevelLayers[i], out var layer, false))
                _sprite.LayerSetVisible((ent.Owner, sprite), layer, ent.Comp.CurrentLevel > i);
        }
    }
}
