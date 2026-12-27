using Content.Shared.Chat.Prototypes;
using Content.Shared._Polonium.Genetics.Mutations;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// Makes the mutated mob use a random emote when the symptom shows up.
/// </summary>
[RegisterComponent, Access(typeof(EmoteSymptomSystem))]
public sealed partial class EmoteSymptomComponent : Component
{
    [DataField(required: true)]
    public List<ProtoId<EmotePrototype>> Emotes = new();
}
