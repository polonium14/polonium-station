using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.GunDeathmatch;

/// <summary>
/// The pictures a line of the kill feed is made of.
/// </summary>
public static class KillFeedMarkup
{
    public const string WeaponTag = "killweapon";
    public const string MarkTag = "killmark";
    public const string ToneAttribute = "tone";

    public const string Leader = "leader";
    public const string Skull = "skull";
    public const string Streak = "streak";

    /// <summary>
    /// Stands for a knife kill, whatever weapon the killer had in hand.
    /// </summary>
    public static readonly EntProtoId Knife = "CombatKnife";

    /// <summary>
    /// The colours of the first three places, from the first one.
    /// </summary>
    public static readonly string[] MedalColors = ["#FFCF4D", "#CFE0F5", "#E0935A"];

    public static string Weapon(EntProtoId weapon, KillFeedTone tone = KillFeedTone.Other)
    {
        return $"[{WeaponTag}=\"{weapon.Id}\" {ToneAttribute}={(int) tone}/]";
    }

    public static string Mark(string mark)
    {
        return $"[{MarkTag}=\"{mark}\"/]";
    }
}

/// <summary>
/// What a kill means to whoever reads about it.
/// </summary>
public enum KillFeedTone : byte
{
    Other,
    Own,
    Death,
    Leader,
}
