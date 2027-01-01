// SPDX-FileCopyrightText: 2025 beck <163376292+widgetbeck@users.noreply.github.com>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

// these are HEAVILY based on the Bingle free-agent ghostrole from GoobStation, but reflavored and reprogrammed to make them more Robust (and less of a meme.)
// all credit for the core gameplay concepts and a lot of the core functionality of the code goes to the folks over at Goob, but I re-wrote enough of it to justify putting it in our filestructure.
// the original Bingle PR can be found here: https://github.com/Goob-Station/Goob-Station/pull/1519

using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Impstation.Replicator;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState] // POLONIUM: state
public sealed partial class ReplicatorComponent : Component
{
    /// <summary>
    /// The queen gets the action that founds a nest for a hive without one.
    /// </summary>
    [DataField, AutoNetworkedField] // POLONIUM: networked, the crown passes on
    public bool Queen;

    /// <summary>
    /// The queen's surviving subjects after the nest is destroyed, they move to the nest she founds next.
    /// </summary>
    [ViewVariables]
    public HashSet<EntityUid> RelatedReplicators = new();

    /// <summary>
    /// The nest this replicator belongs to. It may already be gone, its id still groups the hive.
    /// </summary>
    [ViewVariables]
    public EntityUid? MyNest;

    [DataField]
    public EntProtoId Nest = "ReplicatorNest";

    /// <summary>
    /// The action to spawn a new nest.
    /// </summary>
    [DataField]
    public EntProtoId SpawnNewNestAction = "ActionReplicatorSpawnNest";

    // POLONIUM
    [ViewVariables]
    public EntityUid? NestAction;

    [DataField]
    public EntProtoId? StunRayProto = "ReplicatorStunRay";

    [DataField]
    public string StunRayHandId = "stun_ray";

    [DataField]
    public TimeSpan AttackFailPopupCooldown = TimeSpan.FromSeconds(2);

    [ViewVariables]
    public TimeSpan NextAttackFailPopup;

    /// <summary>
    /// How long a queen whose player has disconnected keeps the crown.
    /// </summary>
    [DataField]
    public TimeSpan QueenAbsenceGrace = TimeSpan.FromMinutes(3);
    // POLONIUM end
}

[Serializable, NetSerializable]
public enum ReplicatorVisuals : byte
{
    Combat,
    Thrust // POLONIUM
}
