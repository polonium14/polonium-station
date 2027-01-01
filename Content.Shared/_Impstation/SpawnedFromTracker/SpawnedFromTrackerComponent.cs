// SPDX-FileCopyrightText: 2025 beck <163376292+widgetbeck@users.noreply.github.com>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.GameStates;

namespace Content.Shared._Impstation.SpawnedFromTracker;

/// <summary>
/// Remembers the entity this one was spawned by.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class SpawnedFromTrackerComponent : Component
{
    [ViewVariables]
    public EntityUid SpawnedFrom;
}
