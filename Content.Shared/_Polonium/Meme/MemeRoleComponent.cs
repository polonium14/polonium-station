using Content.Shared.Roles.Components;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Shared._Polonium.Meme;

[RegisterComponent, NetworkedComponent]
public sealed partial class MemeRoleComponent : BaseMindRoleComponent;

/// <summary>
/// Status effect with the waking nightmare on the screen of whoever has it.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class MemeNightmareStatusEffectComponent : Component
{
    /// <summary>
    /// How much of the dark comes with the pain: 0 for the vessels alone, 1 for the figures around them as well.
    /// </summary>
    [DataField]
    public float Darkness = 1f;

    /// <summary>
    /// One heartbeat, played every time the vessels swell.
    /// </summary>
    [DataField]
    public SoundSpecifier? BeatSound;
}
