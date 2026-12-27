using Content.Shared.Voting;

namespace Content.Server._Polonium.Voting;

/// <summary>
/// Raised before the vote that starts on its own with every new lobby.
/// </summary>
[ByRefEvent]
public record struct AutomaticVoteAttemptEvent(StandardVoteType Type, bool Cancelled = false);
