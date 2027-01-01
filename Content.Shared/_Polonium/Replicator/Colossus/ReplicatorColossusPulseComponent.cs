using Content.Shared.FixedPoint;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Replicator.Colossus;

/// <summary>
/// Lets the colossus teleport everyone near it away.
/// </summary>
[RegisterComponent]
public sealed partial class ReplicatorColossusPulseComponent : Component
{
    [DataField]
    public float Radius = 4.5f;

    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(2.5);

    [DataField]
    public FixedPoint2 DamageThreshold = 40;

    /// <summary>
    /// How many rounds of the shared minigun pool the pulse burns.
    /// </summary>
    [DataField]
    public int AmmoDrain;

    [DataField]
    public EntProtoId? ChargeEffect;

    [DataField]
    public EntProtoId? Effect;

    [DataField]
    public EntProtoId? ArrivalEffect;

    [DataField]
    public SoundSpecifier? ChargeSound;

    [DataField]
    public SoundSpecifier? Sound;

    [ViewVariables]
    public EntityUid? ChargeEffectEntity;
}
