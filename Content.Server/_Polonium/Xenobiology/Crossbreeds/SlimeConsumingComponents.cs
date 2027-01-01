using Content.Shared.Chemistry.Reagent;
using Content.Shared.EntityEffects;
using Content.Shared.FixedPoint;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Xenobiology.Crossbreeds;

/// <summary>
/// A crossbreed that eats food and makes cookies out of it.
/// </summary>
[RegisterComponent, Access(typeof(SlimeConsumingSystem))]
public sealed partial class SlimeConsumingComponent : Component
{
    /// <summary>
    /// The reagents that make food filling.
    /// </summary>
    [DataField]
    public HashSet<ProtoId<ReagentPrototype>> Nutrients = new() { "Nutriment", "Protein" };

    /// <summary>
    /// How much of the nutrients goes into one batch of cookies.
    /// </summary>
    [DataField]
    public FixedPoint2 Cost = 10;

    /// <summary>
    /// The nutrients eaten so far.
    /// </summary>
    [DataField]
    public FixedPoint2 Eaten;

    [DataField(required: true)]
    public EntProtoId Cookie;

    [DataField]
    public int Count = 5;

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/Voice/Talk/slime.ogg");
}

/// <summary>
/// Food that does something to whoever eats it.
/// </summary>
[RegisterComponent, Access(typeof(SlimeConsumingSystem))]
public sealed partial class SlimeCookieComponent : Component
{
    [DataField(required: true)]
    public EntityEffect[] Effects = [];

    /// <summary>
    /// Whether the first bite has been taken. The others only fill the stomach.
    /// </summary>
    [ViewVariables]
    public bool Bitten;
}
