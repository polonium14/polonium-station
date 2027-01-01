// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Body;
using Content.Shared.Objectives;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Spy;

[Serializable, NetSerializable]
public enum SpyBountyDifficulty : byte
{
    Easy,
    Medium,
    Hard,
}

/// <summary>
/// A kind of bounty. The exact target is drawn when the list of bounties is refreshed.
/// </summary>
[Prototype]
public sealed partial class SpyBountyPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public SpyBountyDifficulty Difficulty;

    /// <summary>
    /// How often this kind is drawn compared to others of the same difficulty.
    /// </summary>
    [DataField]
    public float Weight = 1f;

    /// <summary>
    /// How long the target has to be scanned.
    /// </summary>
    [DataField(required: true)]
    public TimeSpan ScanTime;

    /// <summary>
    /// Spies from these departments cannot take it, because they have it at hand anyway.
    /// </summary>
    [DataField]
    public HashSet<ProtoId<DepartmentPrototype>> DepartmentBlacklist = new();

    [DataField(required: true)]
    public SpyBountyTarget Target = default!;
}

/// <summary>
/// Describes what the bounty is for.
/// </summary>
[ImplicitDataDefinitionForInheritors]
public abstract partial class SpyBountyTarget;

/// <summary>
/// Any item from a steal group that is on the station.
/// </summary>
public sealed partial class SpyItemTarget : SpyBountyTarget
{
    [DataField(required: true)]
    public List<ProtoId<StealTargetGroupPrototype>> Groups = new();
}

/// <summary>
/// One machine from the station. Others of the same type near the same beacon count too.
/// </summary>
public sealed partial class SpyMachineTarget : SpyBountyTarget
{
    [DataField(required: true)]
    public List<EntProtoId> Machines = new();
}

/// <summary>
/// ID card that belongs to a random person.
/// </summary>
public sealed partial class SpyIdCardTarget : SpyBountyTarget;

/// <summary>
/// PDA that belongs to a random person.
/// </summary>
public sealed partial class SpyPdaTarget : SpyBountyTarget;

/// <summary>
/// Body part or organ of a random person.
/// </summary>
public sealed partial class SpyOrganTarget : SpyBountyTarget
{
    [DataField(required: true)]
    public List<ProtoId<OrganCategoryPrototype>> Organs = new();
}

/// <summary>
/// Photograph of a random person.
/// </summary>
public sealed partial class SpyPhotoTarget : SpyBountyTarget
{
    /// <summary>
    /// If not empty, only people from the listed departments are drawn and the photograph has to be taken in the given place.
    /// The first entry that matches the job is used.
    /// </summary>
    [DataField]
    public List<SpyPhotoPlace> Places = new();
}

[DataDefinition]
public sealed partial class SpyPhotoPlace
{
    [DataField(required: true)]
    public ProtoId<DepartmentPrototype> Department;

    /// <summary>
    /// The nearest beacon has to be this one or inherit from it.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId Beacon;

    [DataField(required: true)]
    public LocId Name;
}
