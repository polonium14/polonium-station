using Content.Shared.Chemistry.Reagent;
using Content.Shared.EntityEffects;
using Content.Shared.FixedPoint;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Xenobiology;

/// <summary>
/// What a slime extract does when it is injected with a reagent.
/// </summary>
[Prototype]
public sealed partial class SlimeReactionPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// One sentence for the guidebook.
    /// </summary>
    [DataField(required: true)]
    public LocId Description;

    /// <summary>
    /// Every reagent the extract needs and the least amount of it. All of it is used up.
    /// </summary>
    [DataField(required: true)]
    public Dictionary<ProtoId<ReagentPrototype>, FixedPoint2> Reagents = new();

    [DataField(required: true)]
    public List<SlimeReactionEffect> Effects = new();

    /// <summary>
    /// How many slimes the reaction makes. It does not start without room for them.
    /// </summary>
    [DataField]
    public int Slimes;

    /// <summary>
    /// The time between the injection and the effects.
    /// </summary>
    [DataField]
    public TimeSpan Delay;

    /// <summary>
    /// The popup shown over the extract as the reaction starts.
    /// </summary>
    [DataField]
    public LocId Popup = "slime-extract-reaction";

    [DataField]
    public SoundSpecifier? Sound = new SoundPathSpecifier("/Audio/Effects/Chemistry/bubbles.ogg");
}

[DataDefinition]
public sealed partial class SlimeReactionEffect
{
    [DataField(required: true)]
    public EntityEffect Effect = default!;

    /// <summary>
    /// The strength of the effect for the least amount of reagent.
    /// </summary>
    [DataField]
    public float Scale = 1f;

    /// <summary>
    /// The strength added for every further helping of reagent.
    /// </summary>
    [DataField]
    public float ScalePerExtra;
}
