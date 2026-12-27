using Content.Shared._Polonium.GunDeathmatch;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.GunDeathmatch;

/// <summary>
/// Those who climb the ladder together: a team, or a single player when everyone fights everyone.
/// </summary>
public sealed class GunDeathmatchSide(int level, GunDeathmatchTeamPrototype? team = null)
{
    public readonly GunDeathmatchTeamPrototype? Team = team;
    public int Level = level;

    /// <summary>
    /// Points towards the next level.
    /// </summary>
    public int Points;

    /// <summary>
    /// The weapon of the team for every level, from the first one.
    /// </summary>
    public List<EntProtoId> Weapons = [];

    /// <summary>
    /// Number of the base where the team appears, see <see cref="GunDeathmatchBasePointComponent"/>.
    /// </summary>
    public int Base;
}
