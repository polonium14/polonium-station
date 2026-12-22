namespace Content.Server._Polonium.Research;

/// <summary>
/// An R&amp;D console that shows a technology only after something leading to it was researched.
/// </summary>
[RegisterComponent, Access(typeof(ResearchTreeSystem))]
public sealed partial class HiddenResearchTreeComponent : Component;
