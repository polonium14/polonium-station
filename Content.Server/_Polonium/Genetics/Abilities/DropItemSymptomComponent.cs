namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// Makes the mutated mob drop the held item when the symptom shows up.
/// </summary>
[RegisterComponent, Access(typeof(DropItemSymptomSystem))]
public sealed partial class DropItemSymptomComponent : Component;
