using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Voidwalker.Components;

/// <summary>
/// A voidwalker's skull. Looking into it makes the void accept you, and looking again gives you a void eater.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class CosmicSkullComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Drained;

    [DataField]
    public TimeSpan StareTime = TimeSpan.FromSeconds(10);

    [DataField]
    public EntProtoId VoidEater = "PoloniumVoidEater";

    [DataField]
    public SoundSpecifier? UseSound;
}

[Serializable, NetSerializable]
public enum CosmicSkullVisuals : byte
{
    Drained,
}

/// <summary>
/// An arm of the void. Breaks windows and grilles for a moment, unless there is power in them.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class VoidEaterComponent : Component
{
    [DataField]
    public TimeSpan ShatterTime = TimeSpan.FromSeconds(10);

    [DataField]
    public SoundSpecifier? ShatterSound;
}

/// <summary>
/// A nebula coughed up on the floor. A voidwalker can dive into it and come out of it.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class NebulaVomitComponent : Component
{
    /// <summary>
    /// How long a mop needs to clean it. Soap uses its own time.
    /// </summary>
    [DataField]
    public TimeSpan MopTime = TimeSpan.FromSeconds(2);
}
