using Content.Shared.Trigger.Components.Effects;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Flash;

/// <summary>
/// A flashbang's bang and blast of light: when triggered, damages the ears of everyone in range and deafens
/// them for a while, and burns the eyes of everyone its flash got. Both fall off from the centre to the edge.
/// Ear protection keeps the ears safe; the flash's own protection keeps the eyes safe. The server does the work.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class FlashbangDamageOnTriggerComponent : BaseXOnTriggerComponent
{
    /// <summary>
    /// Range of the bang in tiles. Keep it the same as the flash's.
    /// </summary>
    [DataField]
    public float Range = 7f;

    /// <summary>
    /// Eye integrity taken from someone the flash got right at the centre.
    /// </summary>
    [DataField]
    public float EyeDamageCenter = 8f;

    /// <summary>
    /// Eye integrity taken from someone the flash got at the edge of the range.
    /// </summary>
    [DataField]
    public float EyeDamageEdge = 2f;

    /// <summary>
    /// Ear integrity taken right at the centre.
    /// </summary>
    [DataField]
    public float EarDamageCenter = 10f;

    /// <summary>
    /// Ear integrity taken at the edge of the range.
    /// </summary>
    [DataField]
    public float EarDamageEdge = 2f;

    /// <summary>
    /// How long someone right at the centre is deafened.
    /// </summary>
    [DataField]
    public TimeSpan DeafenCenter = TimeSpan.FromSeconds(20);

    /// <summary>
    /// How long someone at the edge of the range is deafened.
    /// </summary>
    [DataField]
    public TimeSpan DeafenEdge = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Status effect that deafens.
    /// </summary>
    [DataField]
    public EntProtoId DeafenEffect = "StatusEffectDeafened";
}
