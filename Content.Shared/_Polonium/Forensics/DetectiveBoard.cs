using System.Numerics;
using Content.Shared.DoAfter;
using Content.Shared.Tools;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Forensics;

/// <summary>
/// A board with cases. Photos and papers are pinned to a case, moved around and joined with red string.
/// </summary>
[RegisterComponent]
public sealed partial class DetectiveBoardComponent : Component
{
    public const string ContainerId = "detective_board";

    public const int MaxNameLength = 64;
    public const int MaxDescriptionLength = 256;

    /// <summary>
    /// How far a pinned thing can be moved.
    /// </summary>
    public static readonly Vector2 Size = new(1180, 3500);

    [DataField]
    public int MaxCases = 8;

    /// <summary>
    /// Pinned things per case.
    /// </summary>
    [DataField]
    public int MaxEvidence = 40;

    /// <summary>
    /// What is left when the board is taken off the wall.
    /// </summary>
    [DataField]
    public EntProtoId Frame = "DetectiveBoardFrame";

    [DataField]
    public ProtoId<ToolQualityPrototype> RemoveTool = "Anchoring";

    [DataField]
    public TimeSpan RemoveDelay = TimeSpan.FromSeconds(6);

    /// <summary>
    /// Case that new evidence is pinned to, an index into <see cref="Cases"/>.
    /// </summary>
    [ViewVariables]
    public int CurrentCase;

    [ViewVariables]
    public List<DetectiveCase> Cases = [];

    /// <summary>
    /// Number of the last case or piece of evidence, they share one count.
    /// </summary>
    [ViewVariables]
    public int LastId;

    [ViewVariables]
    public Container Pinned = default!;
}

[Serializable, NetSerializable]
public enum DetectiveCaseColor : byte
{
    Red,
    Orange,
    Yellow,
    Green,
    Blue,
    Violet,
}

[Serializable, NetSerializable]
public sealed class DetectiveCase
{
    public int Id;
    public string Name = string.Empty;
    public DetectiveCaseColor Color;
    public List<DetectiveEvidence> Evidence = [];

    /// <summary>
    /// Pairs of evidence ids joined with string, the lower id first.
    /// </summary>
    public HashSet<(int First, int Second)> Strings = [];
}

[Serializable, NetSerializable]
public sealed class DetectiveEvidence
{
    public int Id;
    public NetEntity Item;
    public string Name = string.Empty;
    public string Description = string.Empty;
    public Vector2 Position;
    public bool IsPhoto;
}

[Serializable, NetSerializable]
public enum DetectiveBoardUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public enum DetectiveBoardVisuals : byte
{
    /// <summary>
    /// How many notices the board shows, 0 to 5.
    /// </summary>
    Notices,
}

[Serializable, NetSerializable]
public sealed class DetectiveBoardState(List<DetectiveCase> cases, int currentCase, int maxCases) : BoundUserInterfaceState
{
    public readonly List<DetectiveCase> Cases = cases;
    public readonly int CurrentCase = currentCase;
    public readonly int MaxCases = maxCases;
}

[Serializable, NetSerializable]
public sealed class DetectiveBoardAddCaseMessage(string name, DetectiveCaseColor color) : BoundUserInterfaceMessage
{
    public readonly string Name = name;
    public readonly DetectiveCaseColor Color = color;
}

[Serializable, NetSerializable]
public sealed class DetectiveBoardSelectCaseMessage(int caseId) : BoundUserInterfaceMessage
{
    public readonly int CaseId = caseId;
}

[Serializable, NetSerializable]
public sealed class DetectiveBoardRenameCaseMessage(int caseId, string name) : BoundUserInterfaceMessage
{
    public readonly int CaseId = caseId;
    public readonly string Name = name;
}

[Serializable, NetSerializable]
public sealed class DetectiveBoardRemoveCaseMessage(int caseId) : BoundUserInterfaceMessage
{
    public readonly int CaseId = caseId;
}

[Serializable, NetSerializable]
public sealed class DetectiveBoardMoveMessage(int evidenceId, Vector2 position) : BoundUserInterfaceMessage
{
    public readonly int EvidenceId = evidenceId;
    public readonly Vector2 Position = position;
}

[Serializable, NetSerializable]
public sealed class DetectiveBoardDescribeMessage(int evidenceId, string name, string description) : BoundUserInterfaceMessage
{
    public readonly int EvidenceId = evidenceId;
    public readonly string Name = name;
    public readonly string Description = description;
}

[Serializable, NetSerializable]
public sealed class DetectiveBoardUnpinMessage(int evidenceId) : BoundUserInterfaceMessage
{
    public readonly int EvidenceId = evidenceId;
}

/// <summary>
/// Joins two pieces of evidence with string, or takes the string off.
/// </summary>
[Serializable, NetSerializable]
public sealed class DetectiveBoardStringMessage(int first, int second) : BoundUserInterfaceMessage
{
    public readonly int First = first;
    public readonly int Second = second;
}

/// <summary>
/// The client asks what is on a pinned photo or paper. Photos are too big to be in every state.
/// </summary>
[Serializable, NetSerializable]
public sealed class DetectiveBoardRequestContentMessage(int evidenceId) : BoundUserInterfaceMessage
{
    public readonly int EvidenceId = evidenceId;
}

[Serializable, NetSerializable]
public sealed class DetectiveBoardContentMessage(int evidenceId, string? text, byte[]? photo) : BoundUserInterfaceMessage
{
    public readonly int EvidenceId = evidenceId;
    public readonly string? Text = text;
    public readonly byte[]? Photo = photo;
}

[Serializable, NetSerializable]
public sealed partial class DetectiveBoardRemoveDoAfterEvent : SimpleDoAfterEvent;
