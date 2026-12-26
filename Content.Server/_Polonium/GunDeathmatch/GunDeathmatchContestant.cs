using Content.Shared.Preferences;
using Robust.Shared.Network;

namespace Content.Server._Polonium.GunDeathmatch;

/// <summary>
/// What a player has achieved in a match. Outlives their bodies and their connection.
/// </summary>
public sealed class GunDeathmatchContestant(NetUserId id, string name, int level, HumanoidCharacterProfile? bot)
{
    public readonly NetUserId Id = id;
    public string Name = name;
    public int Level = level;

    /// <summary>
    /// What a bot looks like in every life. Null for a player.
    /// </summary>
    public readonly HumanoidCharacterProfile? Bot = bot;

    /// <summary>
    /// Points towards the next level.
    /// </summary>
    public int Points;

    public int Kills;
    public int KnifeKills;
    public int LeaderKills;
    public int Assists;
    public int Deaths;

    /// <summary>
    /// 1 to 3 for those with the most kills, 0 for everyone else.
    /// </summary>
    public int Place;

    /// <summary>
    /// Kills made in the current life.
    /// </summary>
    public int Streak;

    /// <summary>
    /// The body of the current life.
    /// </summary>
    public EntityUid? Body;

    /// <summary>
    /// When the next life starts. Null while the current one lasts.
    /// </summary>
    public TimeSpan? RespawnAt;

    /// <summary>
    /// Whether they have been told what the match is about.
    /// </summary>
    public bool Greeted;
}
