using Content.Shared.Eui;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Xenobiology;

/// <summary>
/// A question to a player whom someone else wants to change with a potion.
/// </summary>
[Serializable, NetSerializable]
public sealed class SlimePotionConsentState(string question) : EuiStateBase
{
    public readonly string Question = question;
}

[Serializable, NetSerializable]
public sealed class SlimePotionConsentMessage(bool accepted) : EuiMessageBase
{
    public readonly bool Accepted = accepted;
}
