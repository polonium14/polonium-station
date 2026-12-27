using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.Voidwalker.Components;

/// <summary>
/// Glass or a grille a voidwalker went through a moment ago. Anyone can pass, but it still holds the air.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentPause]
public sealed partial class SoftGlassComponent : Component
{
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan Until;
}

/// <summary>
/// A grille with power in it, which even a voidwalker can't pass. Only set near a voidwalker, so its client knows.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class LiveGrilleComponent : Component;

/// <summary>
/// Glass or a grille broken by a void eater: it lets people and air through until it grows back.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentPause]
public sealed partial class ShatteredGlassComponent : Component
{
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan Until;

    /// <summary>
    /// The glass held the air before it was broken.
    /// </summary>
    [ViewVariables]
    public bool WasAirtight;
}
