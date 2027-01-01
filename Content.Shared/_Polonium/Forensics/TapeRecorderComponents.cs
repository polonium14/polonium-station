using Content.Shared.Containers.ItemSlots;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.Forensics;

/// <summary>
/// Records speech around it on a cassette, plays it back and prints it.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class TapeRecorderComponent : Component
{
    public const string TapeSlotId = "tape";

    [DataField]
    public ItemSlot TapeSlot = new();

    [DataField]
    public TapeRecorderMode Mode = TapeRecorderMode.Empty;

    /// <summary>
    /// How far it hears, in tiles.
    /// </summary>
    [DataField]
    public int Range = 5;

    [DataField]
    public EntProtoId Transcript = "TapeRecorderTranscript";

    [DataField]
    public TimeSpan PrintCooldown = TimeSpan.FromSeconds(30);

    [DataField]
    public SoundSpecifier PrintSound = new SoundPathSpecifier("/Audio/Machines/short_print_and_rip.ogg");

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextPrint;

    /// <summary>
    /// When the running recording or playback began, counted from the start of the tape.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan TapeStart;

    /// <summary>
    /// The next line to play.
    /// </summary>
    [DataField]
    public int NextLine;
}

[RegisterComponent]
public sealed partial class CassetteTapeComponent : Component
{
    [DataField]
    public TimeSpan Capacity = TimeSpan.FromMinutes(10);

    /// <summary>
    /// How much of the tape is recorded.
    /// </summary>
    [DataField]
    public TimeSpan Used;

    /// <summary>
    /// What is on the tape. Lines past this many are not recorded.
    /// </summary>
    [DataField]
    public int MaxLines = 200;

    [DataField]
    public List<TapeLine> Lines = [];
}

/// <summary>
/// One thing said on a tape.
/// </summary>
[DataRecord]
public partial record struct TapeLine(TimeSpan Time, string Speaker, string Text);

[Serializable, NetSerializable]
public enum TapeRecorderMode : byte
{
    Empty,
    Idle,
    Recording,
    Playing,
}

[Serializable, NetSerializable]
public enum TapeRecorderVisuals : byte
{
    Mode,
}
