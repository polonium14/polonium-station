using Content.Shared._Polonium.Economy;
using Content.Shared.Cargo.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Economy;

/// <summary>
/// The station's board of contracts that crew members post for each other in NanoBank and department heads post
/// for their department on its request console. Lives on the station
/// entity and is added with the first contract. Finished contracts are removed; the account histories keep them.
/// </summary>
[RegisterComponent, Access(typeof(ContractBoardSystem))]
public sealed partial class ContractBoardComponent : Component
{
    /// <summary>
    /// Unfinished contracts, oldest first.
    /// </summary>
    [ViewVariables]
    public List<BankContract> Contracts = new();

    /// <summary>
    /// Number of the next contract.
    /// </summary>
    [ViewVariables]
    public int NextId = 1;
}

/// <summary>
/// A paid task one crew member offers to the others. Its reward already left the poster's account and waits here.
/// </summary>
public sealed class BankContract
{
    [ViewVariables]
    public int Id;

    [ViewVariables]
    public string Title = string.Empty;

    [ViewVariables]
    public string Description = string.Empty;

    [ViewVariables]
    public int Reward;

    /// <summary>
    /// Personal account that posted the contract and paid for it, or null when a department did.
    /// </summary>
    [ViewVariables]
    public int? PosterAccount;

    /// <summary>
    /// Department whose account paid for the contract, posted by its head on the department's request console,
    /// or null when a person did.
    /// </summary>
    [ViewVariables]
    public ProtoId<CargoAccountPrototype>? PosterDepartment;

    /// <summary>
    /// Pay cycle a department's contract was posted in. A refund in the same cycle keeps the limit used.
    /// </summary>
    [ViewVariables]
    public int PayCycle;

    [ViewVariables]
    public string PosterName = string.Empty;

    /// <summary>
    /// Mind of whoever posted the contract. An arbiter who posted it can't settle it even without the card
    /// or when they posted it for a department.
    /// </summary>
    [ViewVariables]
    public EntityUid? PosterMind;

    [ViewVariables]
    public BankContractStatus Status;

    /// <summary>
    /// Account of whoever took the contract, while it is taken.
    /// </summary>
    [ViewVariables]
    public int? TakerAccount;

    [ViewVariables]
    public string? TakerName;

    /// <summary>
    /// Mind of whoever took the contract, while it is taken. They can't confirm or settle it even after putting
    /// away the card of <see cref="TakerAccount"/>.
    /// </summary>
    [ViewVariables]
    public EntityUid? TakerMind;

    /// <summary>
    /// Game time from which the poster can withdraw the contract although it is taken, or null while it is open.
    /// </summary>
    [ViewVariables]
    public TimeSpan? WithdrawableAt;

    /// <summary>
    /// Goes up whenever someone takes or gives up the contract. A PDA sends the revision it showed, so
    /// confirming pays only the taker the poster saw.
    /// </summary>
    [ViewVariables]
    public int Revision;
}
