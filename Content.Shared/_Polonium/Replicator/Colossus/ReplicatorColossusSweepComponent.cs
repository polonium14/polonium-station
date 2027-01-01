using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Replicator.Colossus;

/// <summary>
/// Lets the colossus turn everything around it into the hive with one turn of its beam.
/// </summary>
[RegisterComponent]
public sealed partial class ReplicatorColossusSweepComponent : Component
{
    [DataField]
    public float Radius = 6.5f;

    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(1.5);

    /// <summary>
    /// How many rounds of the shared minigun pool the sweep burns.
    /// </summary>
    [DataField]
    public int AmmoDrain;

    [IncludeDataField]
    public ReplicatorHiveConversion Conversion = new();

    [DataField]
    public EntProtoId? Effect;

    [DataField]
    public SoundSpecifier? Sound;

    [ViewVariables]
    public List<ReplicatorColossusPendingConversion> Pending = new();
}

public record struct ReplicatorColossusPendingConversion(TimeSpan Time, EntityUid Grid, Vector2i Indices);
