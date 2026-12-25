using Content.Server.Salvage.Magnet;

namespace Content.Server._Polonium.Salvage;

/// <summary>
/// Raised on the station when its salvage magnet lets go of its objects.
/// Grids removed from <see cref="SalvageMagnetDataComponent.ActiveEntities"/> here are not deleted by the magnet.
/// </summary>
[ByRefEvent]
public record struct SalvageMagnetReleaseEvent;
