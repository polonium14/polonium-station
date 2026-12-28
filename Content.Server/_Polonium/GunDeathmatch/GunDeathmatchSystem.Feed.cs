using System.Text;
using Content.Shared._Polonium.GunDeathmatch;
using Content.Shared.Chat;
using Robust.Shared.Enums;
using Robust.Shared.Player;

namespace Content.Server._Polonium.GunDeathmatch;

/// <summary>
/// The kill feed in the chat. A line has no words: the killer, the weapon and the victim, with a few signs next to the names.
/// </summary>
public sealed partial class GunDeathmatchSystem
{
    private const string KillerColor = "#E6E1D6";
    private const string VictimColor = "#C08E84";
    private const string HelperColor = "#98938A";
    private const string OwnColor = "#7FD4FF";
    private const string StreakColor = "#F2A03D";

    /// <summary>
    /// Kills in one life from which the feed starts to count them.
    /// </summary>
    private const int ShownStreak = 3;

    private void TellKill(
        EntityUid match,
        GunDeathmatchContestant killer,
        GunDeathmatchContestant victim,
        GunDeathmatchContestant? helper,
        GunDeathmatchKillerInfo kill,
        bool leader)
    {
        var weapon = kill.Knife ? KillFeedMarkup.Knife : kill.Weapon;

        Tell(match, $"{killer.Name} [{_proto.Index(weapon).Name}] {victim.Name}", [killer, victim, helper], reader =>
        {
            var line = new StringBuilder(NameFor(killer, reader, KillerColor, bold: true));
            if (killer.Streak >= ShownStreak)
                line.Append(' ').Append(KillFeedMarkup.Mark(KillFeedMarkup.Streak)).Append(Colored($"{killer.Streak}", StreakColor));
            if (helper != null)
                line.Append(Colored(" + ", HelperColor)).Append(NameFor(helper, reader, HelperColor));

            var tone = reader == killer ? KillFeedTone.Own
                : reader == victim ? KillFeedTone.Death
                : leader ? KillFeedTone.Leader
                : KillFeedTone.Other;
            line.Append(' ').Append(KillFeedMarkup.Weapon(weapon, tone)).Append(' ');
            if (leader)
                line.Append(KillFeedMarkup.Mark(KillFeedMarkup.Leader)).Append(' ');

            return line.Append(NameFor(victim, reader, VictimColor)).ToString();
        });
    }

    private void TellSuicide(EntityUid match, GunDeathmatchContestant victim)
    {
        Tell(match, $"[{KillFeedMarkup.Skull}] {victim.Name}", [victim], reader =>
            $"{KillFeedMarkup.Mark(KillFeedMarkup.Skull)} {NameFor(victim, reader, VictimColor)}");
    }

    /// <summary>
    /// Sends a line to everyone. Those who are named in it get their own one, where their name stands out.
    /// </summary>
    private void Tell(EntityUid match, string text, GunDeathmatchContestant?[] named, Func<GunDeathmatchContestant?, string> write)
    {
        var others = GetAudience();
        foreach (var reader in named)
        {
            if (reader == null || !_player.TryGetSessionById(reader.Id, out var session) || session.Status != SessionStatus.InGame)
                continue;

            others.RemovePlayer(session);
            _chat.ChatMessageToOne(ChatChannel.Kills, text, write(reader), match, false, session.Channel);
        }

        _chat.ChatMessageToManyFiltered(others, ChatChannel.Kills, text, write(null), match, false, true, null);
    }

    private static string NameFor(GunDeathmatchContestant contestant, GunDeathmatchContestant? reader, string color, bool bold = false)
    {
        var own = contestant == reader;
        if (own)
            color = OwnColor;
        else if (contestant.Side.Team is { } team)
            color = team.Color.ToHex();
        else if (contestant.Place > 0)
            color = KillFeedMarkup.MedalColors[contestant.Place - 1];

        var name = Escape(contestant.Name);
        return Colored(own || bold ? $"[bold]{name}[/bold]" : name, color);
    }

    private static string Colored(string text, string color)
    {
        return $"[color={color}]{text}[/color]";
    }
}
