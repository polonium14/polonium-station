using Content.Shared.Chat;
using Robust.Shared.Utility;

namespace Content.Shared._Polonium.Body;

/// <summary>
/// Raised on a listener right before a spoken, whispered or radio message reaches them.
/// Handlers may change what the listener gets, e.g. garble it for bad hearing.
/// </summary>
/// <param name="Source">Who speaks.</param>
/// <param name="Channel">Local, Whisper, Radio or another chat channel.</param>
/// <param name="Distance">Distance to the speaker, 0 for radio.</param>
/// <param name="Message">The bare text.</param>
/// <param name="WrappedMessage">The text as shown in chat, with the speaker's name and markup.</param>
[ByRefEvent]
public record struct ListenerHearsMessageEvent(EntityUid Source, ChatChannel Channel, float Distance, string Message, string WrappedMessage)
{
    /// <summary>
    /// The same words also go out over the radio.
    /// </summary>
    public bool AlsoRadio;

    /// <summary>
    /// Set it to keep the message from the listener. Whoever does so has to deliver it later.
    /// </summary>
    public bool Held;

    /// <summary>
    /// The message was held and reaches the listener only now.
    /// </summary>
    public bool Late;

    /// <summary>
    /// Swaps the text the listener gets, also inside the wrapped message.
    /// </summary>
    public void Replace(string message)
    {
        // The wrapped text holds the message escaped for markup, swap that part only.
        // Only its last occurrence: a short message can also appear inside the speaker's name or the markup.
        var escaped = FormattedMessage.EscapeText(Message);
        var (find, replacement) = WrappedMessage.Contains(escaped)
            ? (escaped, FormattedMessage.EscapeText(message))
            : (Message, message);
        var at = WrappedMessage.LastIndexOf(find, StringComparison.Ordinal);
        if (at >= 0)
            WrappedMessage = WrappedMessage[..at] + replacement + WrappedMessage[(at + find.Length)..];

        Message = message;
    }
}
