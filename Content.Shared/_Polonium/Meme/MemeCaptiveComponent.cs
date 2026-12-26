using Robust.Shared.GameStates;

namespace Content.Shared._Polonium.Meme;

[RegisterComponent, NetworkedComponent]
[Access(typeof(SharedMemeSystem))]
public sealed partial class MemeCaptiveComponent : Component
{
    [ViewVariables]
    public EntityUid Host;
}
