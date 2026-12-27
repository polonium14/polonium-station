// SPDX-License-Identifier: AGPL-3.0-or-later
using Content.Shared.StatusIcon;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.BloodCult.Components;

/// <summary>
/// Marks the body of anyone who serves the blood cult: cultists, constructs and soul shards.
/// Only networked to other members of the cult.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class BloodCultMemberComponent : Component
{
    /// <summary>
    /// Game rule of the cult this member belongs to. Only known to the server.
    /// </summary>
    [DataField(serverOnly: true)]
    public EntityUid Rule;

    /// <summary>
    /// Icon other members of the cult see.
    /// </summary>
    [DataField]
    public ProtoId<StatusIconPrototype> StatusIcon = "BloodCultMember";

    /// <inheritdoc/>
    public override bool SessionSpecific => true;
}

/// <summary>
/// Marks a flesh and blood cultist, who counts against the cult's limit and can use blood magic.
/// Only networked to other members of the cult.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class BloodCultistComponent : Component
{
    /// <inheritdoc/>
    public override bool SessionSpecific => true;
}
