using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Horror.Components;

/// <summary>
/// Swaps the static sprite of a horror for a living body, drawn by the client as it crawls.
/// </summary>
[RegisterComponent]
public sealed partial class HorrorVisualsComponent : Component
{
    [DataField(required: true)]
    public Color Skin;

    [DataField(required: true)]
    public Color Gloss;

    [DataField(required: true)]
    public Color Suckers;

    [DataField]
    public EntProtoId? Drop;

    /// <summary>
    /// Tiles between two spots.
    /// </summary>
    [DataField]
    public float DropDistance = 0.35f;

    /// <summary>
    /// How far from the middle of the path a spot can fall.
    /// </summary>
    [DataField]
    public float DropSpread = 0.12f;

    /// <summary>
    /// Share of their reach the tentacles keep while the horror lies low, so that they don't stick out from under a table.
    /// </summary>
    [DataField]
    public float LowReach = 0.5f;

    [DataField]
    public float FaceHeight = 0.12f;

    [DataField]
    public float LeapHeight = 0.45f;
}

[Serializable, NetSerializable]
public enum HorrorVisualLayers : byte
{
    Body,
}

[Serializable, NetSerializable]
public enum HorrorEggVisuals : byte
{
    Stage,
}

[Serializable, NetSerializable]
public enum HorrorEggStage : byte
{
    Fresh,
    Growing,
    Ripe,
}
