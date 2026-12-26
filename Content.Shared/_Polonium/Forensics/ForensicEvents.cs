using Content.Shared.Chemistry.Components;
using Content.Shared.Forensics.Components;

namespace Content.Shared._Polonium.Forensics;

/// <summary>
/// Raised on an entity each time a print, fiber, DNA or cleaning residue is left on it, also when the same trace was
/// already there.
/// </summary>
/// <param name="Evidence">The trace, exactly as stored in <see cref="ForensicsComponent"/>.</param>
[ByRefEvent]
public readonly record struct ForensicEvidenceLeftEvent(string Evidence);

/// <summary>
/// Raised on an entity whose traces are about to be wiped off.
/// </summary>
/// <param name="Dnas">The DNA that is being washed away.</param>
[ByRefEvent]
public readonly record struct ForensicsCleanedEvent(HashSet<string> Dnas);

/// <summary>
/// Raised on a puddle after a part of it was mopped up or turned into water by a cleaning agent.
/// </summary>
[ByRefEvent]
public readonly record struct PuddleWashedEvent(Solution Removed);

/// <summary>
/// Raised on a puddle, new or old, right before something is poured into it.
/// </summary>
[ByRefEvent]
public readonly record struct PuddleFilledEvent(Solution Added);

/// <summary>
/// Raised on the scanned entity and broadcast, to collect the findings the plain trace lists do not cover.
/// </summary>
/// <param name="Ages">How old a trace is, keyed by the trace.</param>
/// <param name="Sections">Ready sections of the report, each with its own heading.</param>
[ByRefEvent]
public readonly record struct ForensicScanEvent(
    EntityUid Target,
    Entity<ForensicScannerComponent> Scanner,
    Dictionary<string, string> Ages,
    List<string> Sections);
