// SPDX-License-Identifier: AGPL-3.0-or-later
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.BloodCult;

/// <summary>
/// Windows used by the cult.
/// </summary>
[Serializable, NetSerializable]
public enum BloodCultUiKey : byte
{
    /// <summary>Radial menu with things to pick from.</summary>
    Pick,

    /// <summary>List of runes or cultists.</summary>
    Destination,

    /// <summary>Naming a teleport rune.</summary>
    Name,
}

/// <summary>
/// Sent to a radial menu to fill it with prototypes.
/// </summary>
[Serializable, NetSerializable]
public sealed class BloodCultPickState(List<BloodCultPickEntry> entries) : BoundUserInterfaceState
{
    /// <summary>Things to pick from.</summary>
    public readonly List<BloodCultPickEntry> Entries = entries;
}

/// <summary>
/// One button of the radial menu.
/// </summary>
/// <param name="Id">Value sent back when picked.</param>
/// <param name="Icon">Entity shown on the button, its name and description are the tooltip.</param>
/// <param name="Note">Additional line of the tooltip.</param>
[Serializable, NetSerializable]
public readonly record struct BloodCultPickEntry(string Id, EntProtoId Icon, string? Note = null);

/// <summary>
/// Something was picked in the radial menu.
/// </summary>
[Serializable, NetSerializable]
public sealed class BloodCultPickMessage(string id) : BoundUserInterfaceMessage
{
    /// <summary>The picked <see cref="BloodCultPickEntry.Id"/>.</summary>
    public readonly string Id = id;
}

/// <summary>
/// Fills the list of destinations.
/// </summary>
[Serializable, NetSerializable]
public sealed class BloodCultDestinationState(List<(NetEntity Entity, string Name)> entries) : BoundUserInterfaceState
{
    /// <summary>Destinations and their names.</summary>
    public readonly List<(NetEntity Entity, string Name)> Entries = entries;
}

/// <summary>
/// A destination was picked.
/// </summary>
[Serializable, NetSerializable]
public sealed class BloodCultDestinationMessage(NetEntity destination) : BoundUserInterfaceMessage
{
    /// <summary>The picked destination.</summary>
    public readonly NetEntity Destination = destination;
}

/// <summary>
/// A teleport rune was given a name.
/// </summary>
[Serializable, NetSerializable]
public sealed class BloodCultNameMessage(string name) : BoundUserInterfaceMessage
{
    /// <summary>The new name.</summary>
    public readonly string Name = name;
}
