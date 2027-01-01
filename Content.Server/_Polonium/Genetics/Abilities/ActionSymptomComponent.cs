using Content.Shared._Polonium.Genetics.Mutations;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// Uses the action of the mutation without asking when the symptom shows up, as long as it isn't on cooldown.
/// </summary>
[RegisterComponent, Access(typeof(ActionSymptomSystem))]
public sealed partial class ActionSymptomComponent : Component;
