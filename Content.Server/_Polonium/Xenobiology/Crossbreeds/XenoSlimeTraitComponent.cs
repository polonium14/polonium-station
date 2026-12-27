using Content.Shared._Polonium.Xenobiology.Crossbreeds;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.Xenobiology.Crossbreeds;

/// <summary>
/// A slime with a trait. Its offspring get the same one.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(XenoSlimeTraitSystem))]
public sealed partial class XenoSlimeTraitComponent : Component
{
    [DataField(required: true)]
    public ProtoId<SlimeTraitPrototype> Trait;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextEffects;
}
