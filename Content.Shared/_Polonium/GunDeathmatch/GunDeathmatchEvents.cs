using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.GunDeathmatch;

public sealed partial class GunDeathmatchReloadActionEvent : InstantActionEvent;

[Serializable, NetSerializable]
public sealed partial class GunDeathmatchReloadDoAfterEvent : SimpleDoAfterEvent;

/// <summary>
/// Tells a player what their kill or assist brought them.
/// </summary>
[Serializable, NetSerializable]
public sealed class GunDeathmatchScoredEvent(string victim, int points, bool killed, bool stolen) : EntityEventArgs
{
    public readonly string Victim = victim;
    public readonly int Points = points;
    public readonly bool Killed = killed;
    public readonly bool Stolen = stolen;
}

/// <summary>
/// Tells a player that they stand on another step of the ladder.
/// </summary>
[Serializable, NetSerializable]
public sealed class GunDeathmatchLevelChangedEvent(int level, bool up) : EntityEventArgs
{
    public readonly int Level = level;
    public readonly bool Up = up;
}

/// <summary>
/// Tells a player who killed them, with what and how close it was. Without a killer they did it themselves.
/// </summary>
[Serializable, NetSerializable]
public sealed class GunDeathmatchDiedEvent(TimeSpan respawnAt, GunDeathmatchKillerInfo? killer) : EntityEventArgs
{
    public readonly TimeSpan RespawnAt = respawnAt;
    public readonly GunDeathmatchKillerInfo? Killer = killer;
}

[Serializable, NetSerializable]
public sealed class GunDeathmatchKillerInfo(string name, int level, EntProtoId weapon, bool knife, int? health)
{
    public readonly string Name = name;
    public readonly int Level = level;
    public readonly EntProtoId Weapon = weapon;
    public readonly bool Knife = knife;

    /// <summary>
    /// What the killer had left. Null if they were dead as well.
    /// </summary>
    public readonly int? Health = health;
}

/// <summary>
/// Shown to the whole arena.
/// </summary>
[Serializable, NetSerializable]
public sealed class GunDeathmatchAnnouncementEvent(string text) : EntityEventArgs
{
    public readonly string Text = text;
}
