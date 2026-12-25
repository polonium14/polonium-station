using Content.Shared.CCVar;
using Content.Shared.Chat;
using Robust.Shared.Random;
using Robust.Shared.Utility;

// Polonium: a partial of the upstream system, so its namespace follows the upstream one.
namespace Content.Server.Chat.Systems;

public sealed partial class ChatSystem
{
    /// <summary>
    /// Gives a text written by someone else the capital letter and the full stop it would have if it was said.
    /// </summary>
    public string TidySpeech(string message)
    {
        message = SanitizeMessageCapital(SanitizeMessageReplaceWords(message.Trim()));
        return _configurationManager.GetCVar(CCVars.ChatPunctuation) ? SanitizeMessagePeriod(message) : message;
    }

    /// <summary>
    /// Puts words in the chat line of someone speaking out loud. It has to look the same as in <see cref="SendEntitySpeak"/>.
    /// </summary>
    public string WrapSpeech(EntityUid source, string message)
    {
        var speech = GetSpeechVerb(source, message);
        var nameEv = new TransformSpeakerNameEvent(source, Name(source));
        RaiseLocalEvent(source, nameEv);
        if (nameEv.SpeechVerb != null && ProtoMan.Resolve(nameEv.SpeechVerb, out var verb))
            speech = verb;

        var name = ChatNameLinks
            ? $"[textlink=\"{FormattedMessage.EscapeStringParameter(nameEv.VoiceName)}\" entity=\"{GetNetEntity(source)}\" entitynamecolor=\"true\"]"
            : FormattedMessage.EscapeText(nameEv.VoiceName);

        return Loc.GetString(speech.Bold ? "chat-manager-entity-say-bold-wrap-message" : "chat-manager-entity-say-wrap-message",
            ("entityName", name),
            ("verb", Loc.GetString(_random.Pick(speech.SpeechVerbStrings))),
            ("fontType", speech.FontId),
            ("fontSize", speech.FontSize),
            ("message", FormattedMessage.EscapeText(message)));
    }
}
