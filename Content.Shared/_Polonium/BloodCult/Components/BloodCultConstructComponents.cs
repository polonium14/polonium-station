// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Damage;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.BloodCult.Components;

/// <summary>
/// Shard that holds the mind of a sacrificed person until it is put into a shell.
/// </summary>
[RegisterComponent]
public sealed partial class SoulShardComponent : Component
{
    /// <summary>
    /// Lets the soul pick its form again while it is in a shell.
    /// </summary>
    [DataField]
    public EntProtoId FormAction = "ActionSoulShardForm";

    /// <summary>
    /// Entity of <see cref="FormAction"/>.
    /// </summary>
    [ViewVariables]
    public EntityUid? FormActionEntity;

    /// <summary>
    /// Whether the shard was purified and no longer serves the cult.
    /// </summary>
    [DataField]
    public bool Blessed;

    /// <summary>
    /// Role given to a soul in a purified shard.
    /// </summary>
    [DataField]
    public EntProtoId PurifiedRole = "MindRolePurifiedConstruct";

    /// <summary>
    /// Name of the ghost role after the shard is purified.
    /// </summary>
    [DataField]
    public LocId PurifiedRoleName = "ghost-role-information-purified-shard-name";

    /// <summary>
    /// Description of the ghost role after the shard is purified.
    /// </summary>
    [DataField]
    public LocId PurifiedRoleDescription = "ghost-role-information-purified-shard-description";
}

/// <summary>
/// Shell that turns a soul shard into a construct of its choice.
/// </summary>
[RegisterComponent]
public sealed partial class ConstructShellComponent : Component
{
    /// <summary>
    /// Slot for the shard.
    /// </summary>
    [DataField]
    public string Slot = "shard";

    /// <summary>
    /// Constructs a cult shard can become.
    /// </summary>
    [DataField(required: true)]
    public List<EntProtoId> Forms = new();

    /// <summary>
    /// Constructs a purified shard can become.
    /// </summary>
    [DataField(required: true)]
    public List<EntProtoId> PurifiedForms = new();
}

/// <summary>
/// Body made of stone with a soul inside.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CultConstructComponent : Component;

/// <summary>
/// Mends other constructs instead of hitting them.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class ArtificerHealComponent : Component
{
    /// <summary>
    /// Healing given with each hit.
    /// </summary>
    [DataField(required: true)]
    public DamageSpecifier Damage = default!;
}

/// <summary>
/// Visuals of a soul shard.
/// </summary>
[Serializable, NetSerializable]
public enum SoulShardVisuals : byte
{
    /// <summary>Whether there is a mind inside.</summary>
    HasMind,

    /// <summary>Whether it was purified.</summary>
    Blessed,

    /// <summary>Layer of the shard.</summary>
    Sprite,

    /// <summary>Layer of the glow.</summary>
    Glow,
}
