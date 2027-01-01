using Content.Shared.EntityEffects;

namespace Content.Shared._Polonium.Xenobiology.Effects;

/// <summary>
/// Covers the target in slime paint.
/// </summary>
public sealed partial class Tint : EntityEffectBase<Tint>
{
    /// <summary>
    /// A random colour if there is none.
    /// </summary>
    [DataField]
    public Color? Color;

    /// <summary>
    /// How long the paint lasts. It stays for good without it.
    /// </summary>
    [DataField]
    public TimeSpan? Duration = TimeSpan.FromMinutes(5);
}
