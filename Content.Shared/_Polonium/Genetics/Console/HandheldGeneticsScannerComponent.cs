// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.Genetics.Console;

/// <summary>
/// Links a clicked mob to a <see cref="GeneticsScannerComponent"/>.
/// </summary>
[RegisterComponent, NetworkedComponent, Access(typeof(SharedGeneticsConsoleSystem))]
[AutoGenerateComponentPause]
public sealed partial class HandheldGeneticsScannerComponent : Component
{
    /// <summary>
    /// How long the mob linking doafter is.
    /// </summary>
    [DataField]
    public TimeSpan LinkTime = TimeSpan.FromSeconds(0.5);

    /// <summary>
    /// The mob is unlinked if it gets further than this.
    /// </summary>
    [DataField]
    public float Range = 5f;

    /// <summary>
    /// How often to check <see cref="Range"/>.
    /// </summary>
    [DataField]
    public TimeSpan CheckInterval = TimeSpan.FromSeconds(1);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextCheck;
}
