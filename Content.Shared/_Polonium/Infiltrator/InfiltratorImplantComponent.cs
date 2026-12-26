using Content.Shared.Actions;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared._Polonium.Infiltrator;

/// <summary>
/// The implant that gives an infiltrator the shared uplink, the locator and the remote control of the cruiser.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class InfiltratorImplantComponent : Component;

public sealed partial class OpenInfiltratorImplantEvent : InstantActionEvent;

[Serializable, NetSerializable]
public enum InfiltratorImplantUiKey : byte
{
    Key,
}

/// <summary>
/// Something the locator can point at. The key is what <see cref="InfiltratorLocatorComponent.Target"/> stores.
/// </summary>
[Serializable, NetSerializable]
public sealed record InfiltratorLocatorOption(int Key, string Name, SpriteSpecifier? Icon);

[Serializable, NetSerializable]
public sealed class InfiltratorImplantState(
    List<InfiltratorLocatorOption> targets,
    int target,
    bool canCallShuttle,
    bool canReturnShuttle,
    bool canFinish)
    : BoundUserInterfaceState
{
    public readonly List<InfiltratorLocatorOption> Targets = targets;
    public readonly int Target = target;
    public readonly bool CanCallShuttle = canCallShuttle;
    public readonly bool CanReturnShuttle = canReturnShuttle;
    public readonly bool CanFinish = canFinish;
}

[Serializable, NetSerializable]
public enum InfiltratorImplantAction : byte
{
    OpenUplink,
    CallShuttle,
    ReturnShuttle,
    FinishMission,
}

[Serializable, NetSerializable]
public sealed class InfiltratorImplantActionMessage(InfiltratorImplantAction action) : BoundUserInterfaceMessage
{
    public readonly InfiltratorImplantAction Action = action;
}

[Serializable, NetSerializable]
public sealed class InfiltratorLocatorMessage(int target) : BoundUserInterfaceMessage
{
    public readonly int Target = target;
}
