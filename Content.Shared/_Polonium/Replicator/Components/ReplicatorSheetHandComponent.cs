namespace Content.Shared._Polonium.Replicator.Components;

/// <summary>
/// The hands a replicator carries loose items in. They are emptied when it dies.
/// </summary>
[RegisterComponent]
public sealed partial class ReplicatorSheetHandComponent : Component
{
    [DataField]
    public string HandId = "replisteel";

    [DataField]
    public List<string> ExtraHands = new();
}
