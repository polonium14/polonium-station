// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Damage;
using Content.Shared.Maps;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.BloodCult.Components;

/// <summary>
/// Crystal that heals the cult and spreads its floor while it is switched on.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class CultPylonComponent : Component
{
    /// <summary>
    /// Whether the pylon works.
    /// </summary>
    [DataField]
    public bool Active;

    /// <summary>
    /// How far the pylon reaches.
    /// </summary>
    [DataField]
    public float Range = 5f;

    /// <summary>
    /// How far away another working pylon has to be.
    /// </summary>
    [DataField]
    public float Spacing = 10f;

    /// <summary>
    /// Healing given to members of the cult.
    /// </summary>
    [DataField(required: true)]
    public DamageSpecifier Healing = default!;

    /// <summary>
    /// Damage dealt to anyone else who touches the crystal.
    /// </summary>
    [DataField]
    public DamageSpecifier? TouchDamage;

    /// <summary>
    /// How often it heals.
    /// </summary>
    [DataField]
    public TimeSpan HealInterval = TimeSpan.FromSeconds(7.5);

    /// <summary>
    /// How often it changes a tile.
    /// </summary>
    [DataField]
    public TimeSpan TileInterval = TimeSpan.FromSeconds(5);

    /// <summary>
    /// When it heals next.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextHeal;

    /// <summary>
    /// When it changes another tile.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextTile;

    /// <summary>
    /// The floor it lays.
    /// </summary>
    [DataField]
    public ProtoId<ContentTileDefinition> Tile = "CultFloor";

    /// <summary>
    /// Effect shown on a changed tile.
    /// </summary>
    [DataField]
    public EntProtoId TileEffect = "CultTileSpawnEffect";
}

/// <summary>
/// Structure that makes one chosen item every few minutes.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class CultFactoryComponent : Component
{
    /// <summary>
    /// Items to choose from.
    /// </summary>
    [DataField(required: true)]
    public List<EntProtoId> Items = new();

    /// <summary>
    /// Time between two items, also counted from the moment it was built.
    /// </summary>
    [DataField]
    public TimeSpan Cooldown = TimeSpan.FromMinutes(4);

    /// <summary>
    /// When the next item can be made.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextUse;

    /// <summary>
    /// Whether the last item was made and the next one can't be made yet.
    /// </summary>
    [DataField]
    public bool Cooling;
}

/// <summary>
/// Door that only opens for the cult and pushes others away.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class RunedDoorComponent : Component
{
    /// <summary>
    /// How hard others are pushed away.
    /// </summary>
    [DataField]
    public float ThrowSpeed = 6f;

    /// <summary>
    /// How far others are pushed away.
    /// </summary>
    [DataField]
    public float ThrowDistance = 2f;

    /// <summary>
    /// Sound of pushing somebody away.
    /// </summary>
    [DataField]
    public SoundSpecifier? RepelSound;
}

/// <summary>
/// Disappears when a cultist touches it with a ritual dagger.
/// </summary>
[RegisterComponent]
public sealed partial class CultDispelComponent : Component;

/// <summary>
/// Doesn't stop members of the cult: they walk through barriers and their bolts fly past each other.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CultPassableComponent : Component;

/// <summary>
/// Visuals of cult structures.
/// </summary>
[Serializable, NetSerializable]
public enum CultStructureVisuals : byte
{
    /// <summary>Whether the structure works.</summary>
    Active,

    /// <summary>Whether the structure pretends to be an ordinary one.</summary>
    Concealed,

    /// <summary>The sprite layer.</summary>
    Layer,
}
