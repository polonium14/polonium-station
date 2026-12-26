namespace Content.Server._Polonium.Forensics;

/// <summary>
/// What a forensic scanner can tell about an entity beyond the plain list of traces. Kept off the network, so that
/// a modified client cannot read hidden evidence.
/// </summary>
[RegisterComponent]
[Access(typeof(ForensicTracesSystem), typeof(LatentBloodSystem))]
public sealed partial class ForensicTracesComponent : Component
{
    /// <summary>
    /// When each print, fiber, DNA or cleaning residue was last left here.
    /// </summary>
    public readonly Dictionary<string, TimeSpan> LeftAt = [];

    /// <summary>
    /// Gunshot residue, keyed by the name of the round, with the time of the last shot.
    /// </summary>
    public readonly Dictionary<string, TimeSpan> GunshotResidue = [];

    /// <summary>
    /// DNA from blood that was washed off. Only a reveal (luminol, UV) lets the scanner read it.
    /// </summary>
    public readonly HashSet<string> LatentDnas = [];

    /// <summary>
    /// The glow showing the latent blood at the moment, if any.
    /// </summary>
    public EntityUid? Glow;

    /// <summary>
    /// Until when silver nitrate shows the fingerprints to the naked eye.
    /// </summary>
    public TimeSpan PrintsRevealedUntil;
}
