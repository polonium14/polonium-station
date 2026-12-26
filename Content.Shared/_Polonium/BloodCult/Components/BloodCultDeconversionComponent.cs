// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Dataset;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.BloodCult.Components;

/// <summary>
/// A cultist with holy water in their blood. Once the time is up, they are free of the cult.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class BloodCultDeconversionComponent : Component
{
    /// <summary>
    /// Time under holy water needed to break free.
    /// </summary>
    [DataField]
    public TimeSpan Remaining = TimeSpan.FromSeconds(60);

    /// <summary>
    /// How often the holy water works.
    /// </summary>
    [DataField]
    public TimeSpan Interval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// When the holy water works next.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextTick;

    /// <summary>
    /// When the holy water wears off, unless there is more of it.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan EndTime;

    /// <summary>
    /// How long one portion of holy water keeps working.
    /// </summary>
    [DataField]
    public TimeSpan Linger = TimeSpan.FromSeconds(5);

    /// <summary>
    /// How long the cultist lies on the floor when it starts.
    /// </summary>
    [DataField]
    public TimeSpan StartParalysis = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Chance to babble on each tick.
    /// </summary>
    [DataField]
    public float SpeechChance = 0.1f;

    /// <summary>
    /// Things to babble.
    /// </summary>
    [DataField]
    public ProtoId<LocalizedDatasetPrototype> Speech = "BloodCultDeconversionSpeech";

    /// <summary>
    /// Chance to faint on each tick.
    /// </summary>
    [DataField]
    public float FaintChance = 0.02f;

    /// <summary>
    /// How long a faint lasts.
    /// </summary>
    [DataField]
    public TimeSpan FaintTime = TimeSpan.FromSeconds(5);

    /// <summary>
    /// What Nar'Sie says to a fainting cultist.
    /// </summary>
    [DataField]
    public ProtoId<LocalizedDatasetPrototype> FaintMessages = "BloodCultDeconversionWhispers";
}

/// <summary>
/// Somebody tied up on the rune of offering because the cult was full.
/// </summary>
[RegisterComponent]
public sealed partial class BloodCultPrisonerComponent : Component
{
    /// <summary>
    /// Game rule of the cult that holds them.
    /// </summary>
    [ViewVariables]
    public EntityUid Rule;
}
