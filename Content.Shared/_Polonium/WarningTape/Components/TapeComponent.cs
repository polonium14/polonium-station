using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.WarningTape.Components;

/// <summary>
/// lets you tear tape with an empty hand or tool doafter
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class TapeComponent : Component
{
    /// <summary>
    /// how long tearing the tape down with empty hands takes
    /// </summary>
    [DataField]
    public TimeSpan RemoveDelay = TimeSpan.FromSeconds(1.5);

    /// <summary>
    /// What stays on the floor with the traces of whoever took the tape down
    /// </summary>
    [DataField]
    public EntProtoId? Scrap;

    [DataField]
    public SoundSpecifier RemoveSound = new SoundPathSpecifier("/Audio/Effects/poster_broken.ogg");
}
