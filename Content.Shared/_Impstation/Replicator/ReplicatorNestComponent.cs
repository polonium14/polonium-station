// SPDX-FileCopyrightText: 2025 beck <163376292+widgetbeck@users.noreply.github.com>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

// these are HEAVILY based on the Bingle free-agent ghostrole from GoobStation, but reflavored and reprogrammed to make them more Robust (and less of a meme.)
// all credit for the core gameplay concepts and a lot of the core functionality of the code goes to the folks over at Goob, but I re-wrote enough of it to justify putting it in our filestructure.
// the original Bingle PR can be found here: https://github.com/Goob-Station/Goob-Station/pull/1519

using Content.Shared.Whitelist;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._Impstation.Replicator;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(raiseAfterAutoHandleState: true)]
public sealed partial class ReplicatorNestComponent : Component
{
    /// <summary>
    /// Items containing components or tags on this list will not give any points when consumed.
    /// </summary>
    [DataField]
    public EntityWhitelist Blacklist = new();

    /// <summary>
    /// Total stored points. Points are acquired by putting things in the hole.
    /// </summary>
    [DataField(readOnly: true)]
    public int TotalPoints;

    /// <summary>
    /// The current level of the nest.
    /// </summary>
    [DataField(readOnly: true), AutoNetworkedField]
    public int CurrentLevel = 1;

    /// <summary>
    /// The number of additional points given for dead creatures. Is multiplied by the current level.
    /// </summary>
    [DataField]
    public int BonusPointsAlive = 1;

    /// <summary>
    /// The number of additional points given for humanoid targets. Is multiplied by the current level.
    /// </summary>
    [DataField]
    public int BonusPointsHumanoid = 2;

    /// <summary>
    /// The number of points required to upgrade the nest.
    /// Multiplied by current nest level.
    /// </summary>
    [DataField]
    public int UpgradeAt = 40;

    /// <summary>
    /// The level at which the upgrade threshold stops increasing and the nest starts ignoring weightlessness.
    /// </summary>
    [DataField]
    public int EndgameLevel = 3;

    [ViewVariables]
    public HashSet<EntityUid> SpawnedMinions = new();

    [ViewVariables]
    public HashSet<EntityUid> UnclaimedSpawners = new();

    [ViewVariables]
    public int NextUpgradeAt;
}

[Serializable, NetSerializable]
public enum ReplicatorNestVisuals : byte
{
    Level1,
    Level2,
    Level3
}
