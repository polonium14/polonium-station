using Robust.Shared.Containers;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.Horror.Components;

/// <summary>
/// A body with an eldritch horror in its head.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class EldritchHorrorInfestedComponent : Component
{
    public const string HorrorContainerId = "polonium_horror";

    [DataField]
    public EntityUid? Horror;

    [ViewVariables]
    public ContainerSlot HorrorContainer = default!;
}

/// <summary>
/// A body that already brought up a horror's egg. It has nothing left for another one.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentPause]
public sealed partial class HorrorSpentHostComponent : Component
{
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextWarning;
}
