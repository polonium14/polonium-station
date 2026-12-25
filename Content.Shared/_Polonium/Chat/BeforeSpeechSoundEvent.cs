namespace Content.Shared._Polonium.Chat;

/// <summary>
/// Raised on a speaker before the sound of their voice is played.
/// </summary>
/// <param name="Message">What they have just said.</param>
/// <param name="Excluded">Someone who doesn't get the words yet, so the voice alone would give that away.</param>
[ByRefEvent]
public record struct BeforeSpeechSoundEvent(string Message, EntityUid? Excluded = null);
