// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Damage;
using Content.Shared.Dataset;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.BloodCult.Components;

/// <summary>
/// Moves its user, and whatever they pull, a few tiles forward.
/// </summary>
[RegisterComponent]
public sealed partial class VeilShifterComponent : Component
{
    /// <summary>
    /// Shortest jump in tiles.
    /// </summary>
    [DataField]
    public int MinDistance = 5;

    /// <summary>
    /// Longest jump in tiles.
    /// </summary>
    [DataField]
    public int MaxDistance = 10;

    /// <summary>
    /// Sound of the jump.
    /// </summary>
    [DataField]
    public SoundSpecifier? Sound;
}

/// <summary>
/// Single-use orb that delays the emergency shuttle.
/// </summary>
[RegisterComponent]
public sealed partial class ShuttleCurseComponent : Component
{
    /// <summary>
    /// How much later the shuttle arrives.
    /// </summary>
    [DataField]
    public TimeSpan Delay = TimeSpan.FromMinutes(3);

    /// <summary>
    /// How many times one cult can do it.
    /// </summary>
    [DataField]
    public int Limit = 3;

    /// <summary>
    /// Excuses given to the station.
    /// </summary>
    [DataField]
    public ProtoId<LocalizedDatasetPrototype> Messages = "BloodCultShuttleCurses";

    /// <summary>
    /// Sound of the breaking orb.
    /// </summary>
    [DataField]
    public SoundSpecifier? Sound;
}

/// <summary>
/// Single-use stone that makes one blade sharper.
/// </summary>
[RegisterComponent]
public sealed partial class CultWhetstoneComponent : Component
{
    /// <summary>
    /// Damage added to the blade.
    /// </summary>
    [DataField(required: true)]
    public DamageSpecifier Bonus = default!;

    /// <summary>
    /// The bonus isn't bigger than this part of the blade's own damage.
    /// </summary>
    [DataField]
    public float MaxPart = 0.3f;

    /// <summary>
    /// Whether the stone is worn out.
    /// </summary>
    [DataField]
    public bool Used;

    /// <summary>
    /// Sound of sharpening.
    /// </summary>
    [DataField]
    public SoundSpecifier? Sound;
}

/// <summary>
/// Weapon sharpened with a <see cref="CultWhetstoneComponent"/>. It can't be sharpened again.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class CultSharpenedComponent : Component
{
    /// <summary>
    /// Damage added to every hit.
    /// </summary>
    [DataField, AutoNetworkedField]
    public DamageSpecifier Bonus = new();
}

/// <summary>
/// Spear that comes back to the cultist who made it and breaks when thrown at somebody.
/// </summary>
[RegisterComponent]
public sealed partial class BloodSpearComponent : Component
{
    /// <summary>
    /// Action given to the owner.
    /// </summary>
    [DataField]
    public EntProtoId RecallAction = "ActionBloodSpearRecall";

    /// <summary>
    /// The cultist who can call it back.
    /// </summary>
    [ViewVariables]
    public EntityUid? Maker;

    /// <summary>
    /// Entity of <see cref="RecallAction"/>.
    /// </summary>
    [ViewVariables]
    public EntityUid? RecallActionEntity;

    /// <summary>
    /// From how far away it can be called back.
    /// </summary>
    [DataField]
    public float RecallRange = 10f;

    /// <summary>
    /// How long somebody hit by the thrown spear lies on the floor.
    /// </summary>
    [DataField]
    public TimeSpan Paralysis = TimeSpan.FromSeconds(4);

    /// <summary>
    /// Sound of the breaking spear.
    /// </summary>
    [DataField]
    public SoundSpecifier? BreakSound;
}

/// <summary>
/// Visuals of single-use cult items.
/// </summary>
[Serializable, NetSerializable]
public enum CultItemVisuals : byte
{
    /// <summary>Whether the item was used up.</summary>
    Used,

    /// <summary>The sprite layer.</summary>
    Layer,
}
