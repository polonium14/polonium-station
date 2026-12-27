// SPDX-License-Identifier: AGPL-3.0-or-later
using Content.Shared.Alert;
using Content.Shared.Maps;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.BloodCult.Components;

/// <summary>
/// Given by the rune of empowerment: spells are cheaper, quicker to prepare and more of them can be held.
/// Lasts as long as the cultist stays close to a cult floor.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentPause]
public sealed partial class BloodCultEmpoweredComponent : Component
{
    /// <summary>
    /// How long the power stays after leaving the cult floor.
    /// </summary>
    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(20);

    /// <summary>
    /// When the power runs out.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan EndTime;

    /// <summary>
    /// How often to look for the cult floor.
    /// </summary>
    [DataField]
    public TimeSpan CheckInterval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// When to look for the cult floor again.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextCheck;

    /// <summary>
    /// Floor that keeps the power up.
    /// </summary>
    [DataField]
    public ProtoId<ContentTileDefinition> CultTile = "CultFloor";

    /// <summary>
    /// Alert shown while empowered.
    /// </summary>
    [DataField]
    public ProtoId<AlertPrototype> Alert = "CultEmpowered";
}
