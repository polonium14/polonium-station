using Content.Shared.Chat;

namespace Content.Shared._Polonium.Chat;

/// <summary>
/// Raised on an entity that is about to speak, whisper or emote, before anything checks whether it can.
/// Handle it when the words go somewhere else than to the people around.
/// </summary>
/// <param name="Message">The words with their radio prefix, if there is one. Empty if there was nothing but an emoticon.</param>
/// <param name="Type">How the entity meant to say it.</param>
[ByRefEvent]
public record struct SpeechRedirectEvent(string Message, InGameICChatType Type, bool Handled = false);
