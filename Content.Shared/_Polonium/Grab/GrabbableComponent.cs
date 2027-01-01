// Ported from Goob Station (https://github.com/Goob-Station/Goob-Station), reworked for Polonium.
// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.Grab;

/// <summary>
/// A mob that can be held firmly by somebody with <see cref="GrabIntentComponent"/> who pulls it.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
[Access(typeof(GrabSystem), Other = AccessPermissions.Read)]
public sealed partial class GrabbableComponent : Component
{
    /// <summary>
    /// How firmly this mob is held right now.
    /// </summary>
    [DataField, AutoNetworkedField]
    public GrabStage Stage = GrabStage.No;

    /// <summary>
    /// The time between two attempts to break free.
    /// </summary>
    [DataField]
    public TimeSpan EscapeCooldown = TimeSpan.FromSeconds(2);

    /// <summary>
    /// When this mob can try to break free again.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan NextEscapeAttempt;
}
