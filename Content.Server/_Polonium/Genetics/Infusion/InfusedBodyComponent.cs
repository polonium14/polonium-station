using Content.Shared._Polonium.Genetics.Infusion;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Genetics.Infusion;

/// <summary>
/// Remembers what infused organs gave to the body, so it can be taken back when they are removed.
/// </summary>
[RegisterComponent, Access(typeof(InfusedOrganSystem))]
public sealed partial class InfusedBodyComponent : Component
{
    [DataField]
    public HashSet<EntProtoId> Effects = new();

    [DataField]
    public ComponentRegistry Components = new();

    /// <summary>
    /// Sets that the body has a bonus of.
    /// </summary>
    [DataField]
    public HashSet<ProtoId<InfusionPrototype>> Bonuses = new();

    /// <summary>
    /// Extra hunger every second from all organs.
    /// </summary>
    [DataField]
    public float Hunger;
}
