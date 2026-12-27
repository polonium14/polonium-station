using System.Numerics;
using Content.Shared.Actions;
using Content.Shared.Eui;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Meme;

public sealed partial class MemeTransferActionEvent : EntityTargetActionEvent;

public sealed partial class MemeBorrowMouthActionEvent : InstantActionEvent;

public sealed partial class MemeRootActionEvent : InstantActionEvent;

public sealed partial class MemeMishearActionEvent : InstantActionEvent;

public sealed partial class MemeSpasmActionEvent : InstantActionEvent;

public sealed partial class MemeGiftActionEvent : InstantActionEvent
{
    [DataField(required: true)]
    public MemeGift Gift;
}

public sealed partial class MemeStuporActionEvent : InstantActionEvent;

public sealed partial class MemeTakeControlActionEvent : InstantActionEvent;

public sealed partial class MemeReleaseControlActionEvent : InstantActionEvent;

public sealed partial class MemeResistActionEvent : InstantActionEvent;

[Serializable, NetSerializable]
public enum MemeDepth : byte
{
    None,
    Light,
    Deep,
}

[Serializable, NetSerializable]
public enum MemeGift : byte
{
    Heal,
    Painless,
}

[Serializable, NetSerializable]
public enum MemeUiKey : byte
{
    Phrases,
    People,
    Choice,
    Mishear,
    Held,
}

[Serializable, NetSerializable]
public sealed record MemeMemory(int Id, string Speaker, string Text, TimeSpan Time, bool Pinned = false);

#region Overheard phrases

/// <summary>
/// Someone near the host. <see cref="Heard"/> is null for those who can't hear foreign phrases.
/// </summary>
[Serializable, NetSerializable]
public sealed record MemeNeighbour(NetEntity Entity, string Name, bool Host, int? Heard);

[Serializable, NetSerializable]
public sealed record MemeWaiting(NetEntity Listener, string ListenerName, string? SpeakerName);

[Serializable, NetSerializable]
public sealed class MemePhrasesState(List<MemeMemory> archive,
    List<MemeNeighbour> neighbours,
    int? picked,
    NetEntity? speaker,
    string speakerName,
    MemeWaiting? waiting,
    int phrasesToOpen,
    int minWords,
    float attention,
    float cost,
    TimeSpan nextPhrase) : BoundUserInterfaceState
{
    public readonly List<MemeMemory> Archive = archive;
    public readonly List<MemeNeighbour> Neighbours = neighbours;

    public readonly int? Picked = picked;
    public readonly NetEntity? Speaker = speaker;
    public readonly string SpeakerName = speakerName;
    public readonly MemeWaiting? Waiting = waiting;
    public readonly int PhrasesToOpen = phrasesToOpen;
    public readonly int MinWords = minWords;
    public readonly float Attention = attention;
    public readonly float Cost = cost;
    public readonly TimeSpan NextPhrase = nextPhrase;
}

[Serializable, NetSerializable]
public sealed class MemePinMessage(int memory) : BoundUserInterfaceMessage
{
    public readonly int Memory = memory;
}

[Serializable, NetSerializable]
public sealed class MemePickMessage(int? memory, NetEntity? speaker) : BoundUserInterfaceMessage
{
    public readonly int? Memory = memory;
    public readonly NetEntity? Speaker = speaker;
}

[Serializable, NetSerializable]
public sealed class MemeCancelOrderMessage : BoundUserInterfaceMessage;

#endregion

#region Mishearing

[Serializable, NetSerializable]
public sealed class MemeMishearState(float attention,
    float cost,
    float nextCost,
    int limit,
    bool active,
    TimeSpan nextMishear) : BoundUserInterfaceState
{
    public readonly float Attention = attention;
    public readonly float Cost = cost;
    public readonly float NextCost = nextCost;
    public readonly int Limit = limit;
    public readonly bool Active = active;
    public readonly TimeSpan NextMishear = nextMishear;
}

[Serializable, NetSerializable]
public sealed record MemeHeldLine(int Id, string Text, TimeSpan Deadline, bool Editing, bool Changed);

[Serializable, NetSerializable]
public sealed class MemeHeldState(NetEntity speaker,
    string speakerName,
    List<MemeHeldLine> lines,
    float attention,
    float cost) : BoundUserInterfaceState
{
    public readonly NetEntity Speaker = speaker;
    public readonly string SpeakerName = speakerName;
    public readonly List<MemeHeldLine> Lines = lines;
    public readonly float Attention = attention;
    public readonly float Cost = cost;
}

[Serializable, NetSerializable]
public sealed class MemeEditLineMessage(int line) : BoundUserInterfaceMessage
{
    public readonly int Line = line;
}

[Serializable, NetSerializable]
public sealed class MemeChangeLineMessage(int line, string text, bool prepared) : BoundUserInterfaceMessage
{
    public readonly int Line = line;
    public readonly string Text = text;

    public readonly bool Prepared = prepared;
}

#endregion

#region People with a trace

[Serializable, NetSerializable]
public enum MemePersonState : byte
{
    Awake,
    Absent,
    Asleep,
    Dying,
    Dead,
    Medicated,
    Shielded,
    Bodiless,
}

[Serializable, NetSerializable]
public sealed record MemePerson(NetEntity Entity, string Name, MemeDepth Depth, MemePersonState State, bool Current, Vector2? Offset, int Heard);

[Serializable, NetSerializable]
public sealed class MemePeopleState(List<MemePerson> people,
    float attention,
    float jumpCost,
    TimeSpan nextJump,
    bool silenced,
    int phrasesToOpen) : BoundUserInterfaceState
{
    public readonly List<MemePerson> People = people;
    public readonly int PhrasesToOpen = phrasesToOpen;
    public readonly float Attention = attention;
    public readonly float JumpCost = jumpCost;
    public readonly TimeSpan NextJump = nextJump;
    public readonly bool Silenced = silenced;
}

[Serializable, NetSerializable]
public sealed class MemeJumpMessage(NetEntity person) : BoundUserInterfaceMessage
{
    public readonly NetEntity Person = person;
}

#endregion

#region Picking a head

[Serializable, NetSerializable]
public sealed record MemeChoice(NetEntity Entity, string Name, string? Job);

[Serializable, NetSerializable]
public sealed class MemeChoiceState(List<MemeChoice> choices, TimeSpan end) : BoundUserInterfaceState
{
    public readonly List<MemeChoice> Choices = choices;
    public readonly TimeSpan End = end;
}

[Serializable, NetSerializable]
public sealed class MemeChooseMessage(NetEntity head) : BoundUserInterfaceMessage
{
    public readonly NetEntity Head = head;
}

#endregion

#region Gift offer

[Serializable, NetSerializable]
public sealed class MemeOfferEuiState(MemeGift gift, bool deepens, TimeSpan end) : EuiStateBase
{
    public readonly MemeGift Gift = gift;

    public readonly bool Deepens = deepens;

    public readonly TimeSpan End = end;
}

[Serializable, NetSerializable]
public sealed class MemeOfferMessage(bool accepted) : EuiMessageBase
{
    public readonly bool Accepted = accepted;
}

#endregion
