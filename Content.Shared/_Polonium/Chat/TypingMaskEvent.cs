using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Chat;

/// <summary>
/// Makes one player see someone as still typing, for as long as the words meant for that player are held back.
/// </summary>
[Serializable, NetSerializable]
public sealed class TypingMaskEvent(NetEntity speaker, bool typing) : EntityEventArgs
{
    public readonly NetEntity Speaker = speaker;
    public readonly bool Typing = typing;
}
