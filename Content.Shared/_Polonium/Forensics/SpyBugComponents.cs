using Content.Shared.Actions;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Forensics;

/// <summary>
/// A hidden microphone. Every receiver set to its frequency hears what is said next to it.
/// </summary>
[RegisterComponent]
public sealed partial class SpyBugComponent : Component
{
    /// <summary>
    /// Random when zero.
    /// </summary>
    [DataField]
    public int Frequency;

    /// <summary>
    /// How far it hears, in tiles.
    /// </summary>
    [DataField]
    public int Range = 1;

    /// <summary>
    /// Whether the receivers can also see through it.
    /// </summary>
    [DataField]
    public bool Camera;

    /// <summary>
    /// A disguised bug gives itself away only to traitors and the like.
    /// </summary>
    [DataField]
    public bool Disguised;
}

/// <summary>
/// Hears spy bugs on its frequency for whoever holds or wears it, and can show the picture if the bug has a camera.
/// </summary>
[RegisterComponent]
public sealed partial class SpyReceiverComponent : Component
{
    [DataField]
    public int Frequency;

    /// <summary>
    /// The action that switches between own eyes and the bug's camera. Null for receivers without a screen.
    /// </summary>
    [DataField]
    public EntProtoId? ViewAction;

    [DataField]
    public EntityUid? ViewActionEntity;
}

public sealed partial class ToggleSpyBugViewEvent : InstantActionEvent;
