using Content.Shared.Cargo.Prototypes;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Economy;

/// <summary>
/// A pay grade: how much its jobs earn every payday and who pays each of them.
/// A job missing from every tier has an account but no salary.
/// </summary>
[Prototype]
public sealed partial class SalaryTierPrototype : IPrototype
{
    /// <inheritdoc/>
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// Spesos paid every payday, before <c>economy.salary_multiplier</c>.
    /// </summary>
    [DataField(required: true)]
    public int Amount;

    /// <summary>
    /// Jobs in this tier and the department account each of them is paid from.
    /// </summary>
    [DataField]
    public Dictionary<ProtoId<JobPrototype>, ProtoId<CargoAccountPrototype>> Jobs = new();

    /// <summary>
    /// Jobs in this tier that belong to no station department. Central Command pays them directly,
    /// so their salary doesn't come out of any station budget.
    /// </summary>
    [DataField]
    public List<ProtoId<JobPrototype>> CentralCommandJobs = new();
}
