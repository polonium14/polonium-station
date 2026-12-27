using Content.Shared.Chemistry.Components;
using Content.Shared.EntityEffects;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Xenobiology.Effects;

/// <summary>
/// Releases a cloud of smoke or foam where the target is.
/// </summary>
public sealed partial class ReagentCloud : EntityEffectBase<ReagentCloud>
{
    [DataField(required: true)]
    public EntProtoId Entity;

    /// <summary>
    /// What the cloud carries. Smoke and foam can also be harmless.
    /// </summary>
    [DataField]
    public Solution Solution = new();

    /// <summary>
    /// How many tiles the cloud spreads over.
    /// </summary>
    [DataField]
    public int Spread = 20;

    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(10);
}
