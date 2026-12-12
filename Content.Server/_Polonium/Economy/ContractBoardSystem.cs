using System.Diagnostics.CodeAnalysis;
using Content.Shared._Polonium.Economy;
using Content.Shared.Administration.Logs;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.CCVar;
using Content.Shared.Database;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Economy;

/// <summary>
/// Contracts the crew posts for each other in NanoBank. Posting takes the reward and a fee from the poster's
/// account; the reward waits on the board until the poster confirms the work and it goes to whoever took the
/// contract. An open contract can be withdrawn for the reward back. A dispute over a taken contract is settled
/// by an arbiter, the Head of Personnel, who pays either side.
/// A department head can also post a contract for the department on its request console: the department's account
/// pays it, within the same limit per pay cycle as bonuses, and whoever manages the department there confirms it.
/// </summary>
public sealed partial class ContractBoardSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private PersonalBankSystem _bank = default!;

    private int _minReward;
    private float _fee;
    private int _maxOpen;

    /// <summary>
    /// Smallest reward of a new contract.
    /// </summary>
    public int MinReward => _minReward;

    /// <summary>
    /// Fee for posting, as a fraction of the reward.
    /// </summary>
    public float Fee => _fee;

    public override void Initialize()
    {
        base.Initialize();

        Subs.CVar(_cfg, CCVars.EconomyContractMinReward, value => _minReward = Math.Max(1, value), true);
        Subs.CVar(_cfg, CCVars.EconomyContractFee, value => _fee = Math.Clamp(value, 0f, 1f), true);
        Subs.CVar(_cfg, CCVars.EconomyContractMaxOpen, value => _maxOpen = Math.Max(1, value), true);
    }

    /// <summary>
    /// Fee for posting a contract with the given reward.
    /// </summary>
    public int GetFee(int reward)
    {
        return BankContracts.GetFee(reward, _fee);
    }

    /// <summary>
    /// Unfinished contracts on the station's board, oldest first.
    /// </summary>
    public IReadOnlyList<BankContract> GetContracts(EntityUid station)
    {
        return TryComp<ContractBoardComponent>(station, out var board) ? board.Contracts : Array.Empty<BankContract>();
    }

    /// <summary>
    /// Posts a contract and takes its reward and the fee from the account.
    /// </summary>
    /// <returns>Why it failed, or null if it was posted.</returns>
    public LocId? TryPost(Entity<PersonalBankComponent> station,
        PersonalBankAccount account,
        string title,
        string description,
        int reward,
        EntityUid user)
    {
        title = title.Trim();
        description = description.Trim();
        if (CheckContract(title, description, reward) is { } invalid)
            return invalid;

        if (account.Frozen)
            return PersonalBankSystem.GetErrorLocId(PersonalBankResult.Frozen);

        var board = EnsureComp<ContractBoardComponent>(station);
        if (CountPosted(board, account.Number, null) >= _maxOpen)
            return "contract-board-error-too-many";

        // Checked as a long, so a huge reward can't overflow past the balance check.
        var fee = GetFee(reward);
        if ((long) reward + fee > account.Balance)
            return PersonalBankSystem.GetErrorLocId(PersonalBankResult.InsufficientFunds);

        var added = new BankContract
        {
            Id = board.NextId++,
            Title = title,
            Description = description,
            Reward = reward,
            PosterAccount = account.Number,
            PosterName = account.OwnerName,
        };
        board.Contracts.Add(added);

        _bank.AdjustBalance(station, account, -(reward + fee), PersonalBankTransactionKind.ContractPosted, title);
        _adminLog.Add(LogType.Economy, LogImpact.Low,
            $"{ToPrettyString(user):user} posted contract {added.Id} \"{title}\" for {reward} spesos (fee {fee}) from account {account.Number} ({account.OwnerName})");
        Changed(station);
        return null;
    }

    /// <summary>
    /// Posts a contract for a department and takes its reward and the fee from the department's account. They count
    /// towards the department's limit of bonuses and contracts in the pay cycle.
    /// </summary>
    /// <param name="postedBy">Name of the head who posted it, for the admin log.</param>
    /// <returns>Why it failed, or null if it was posted.</returns>
    public LocId? TryPostForDepartment(Entity<PersonalBankComponent> station,
        ProtoId<CargoAccountPrototype> department,
        string title,
        string description,
        int reward,
        string postedBy,
        EntityUid user)
    {
        title = title.Trim();
        description = description.Trim();
        if (CheckContract(title, description, reward) is { } invalid)
            return invalid;

        if (!_bank.IsDepartment(department))
            return "contract-board-error-not-allowed";

        var board = EnsureComp<ContractBoardComponent>(station);
        if (CountPosted(board, null, department) >= _maxOpen)
            return "contract-board-error-too-many-department";

        // Checked as a long, so a huge reward can't overflow.
        var fee = GetFee(reward);
        if ((long) reward + fee > int.MaxValue)
            return PersonalBankSystem.GetErrorLocId(PersonalBankResult.BonusLimit);

        var result = _bank.TrySpendDepartmentMoney(station, department, reward + fee);
        if (result != PersonalBankResult.Success)
            return PersonalBankSystem.GetErrorLocId(result);

        var added = new BankContract
        {
            Id = board.NextId++,
            Title = title,
            Description = description,
            Reward = reward,
            PosterDepartment = department,
            PosterName = _bank.DepartmentName(department),
        };
        board.Contracts.Add(added);

        _adminLog.Add(LogType.Economy, LogImpact.Medium,
            $"{ToPrettyString(user):user} ({postedBy}) posted contract {added.Id} \"{title}\" for {reward} spesos (fee {fee}) from department {department}");
        Changed(station);
        return null;
    }

    /// <summary>
    /// Why the contract can't be posted, or null if it can. Expects the text already trimmed.
    /// </summary>
    private LocId? CheckContract(string title, string description, int reward)
    {
        if (title.Length == 0)
            return "contract-board-error-no-title";

        if (title.Length > BankContracts.MaxTitleLength || description.Length > BankContracts.MaxDescriptionLength)
            return "contract-board-error-too-long";

        if (reward < _minReward)
            return "contract-board-error-min-reward";

        return null;
    }

    private static int CountPosted(ContractBoardComponent board, int? account, ProtoId<CargoAccountPrototype>? department)
    {
        var posted = 0;
        foreach (var contract in board.Contracts)
        {
            if (account != null && contract.PosterAccount == account
                || department != null && contract.PosterDepartment == department)
                posted++;
        }

        return posted;
    }

    /// <summary>
    /// Does something with a contract on behalf of the account.
    /// </summary>
    /// <param name="revision">Revision of the contract the PDA showed. A different one means it changed since.</param>
    /// <param name="arbiter">The ID card can settle disputes.</param>
    /// <returns>Why it failed, or null if it worked.</returns>
    public LocId? TryAct(Entity<PersonalBankComponent> station,
        PersonalBankAccount account,
        int id,
        int revision,
        BankContractAction action,
        bool arbiter,
        EntityUid user)
    {
        if (!TryGetContract(station, id, out var board, out var contract))
            return "contract-board-error-gone";

        // Someone took or gave it up after the PDA showed it, e.g. confirming would pay a different taker.
        if (contract.Revision != revision)
            return "contract-board-error-changed";

        var mine = contract.PosterAccount == account.Number;
        var takenByMe = contract.TakerAccount == account.Number;

        switch (action)
        {
            case BankContractAction.Cancel when mine && contract.Status == BankContractStatus.Open:
                Finish(station, board, contract, payTaker: false);
                Log(user, contract, "withdrew");
                return null;

            case BankContractAction.Take when !mine && contract.Status == BankContractStatus.Open:
                contract.Status = BankContractStatus.Taken;
                contract.TakerAccount = account.Number;
                contract.TakerName = account.OwnerName;
                contract.Revision++;
                Log(user, contract, $"took it with account {account.Number} ({account.OwnerName})");
                Changed(station);
                return null;

            case BankContractAction.Abandon when takenByMe && contract.Status == BankContractStatus.Taken:
                contract.Status = BankContractStatus.Open;
                contract.TakerAccount = null;
                contract.TakerName = null;
                contract.Revision++;
                Log(user, contract, "gave it up");
                Changed(station);
                return null;

            case BankContractAction.Confirm when mine && contract.Status == BankContractStatus.Taken:
                Finish(station, board, contract, payTaker: true);
                Log(user, contract, "confirmed it");
                return null;

            // An arbiter can't settle a contract they posted or took themselves.
            case BankContractAction.PayTaker when arbiter && !mine && !takenByMe && contract.Status == BankContractStatus.Taken:
                Finish(station, board, contract, payTaker: true);
                Log(user, contract, "settled it for the taker", LogImpact.Medium);
                return null;

            case BankContractAction.RefundPoster when arbiter && !mine && !takenByMe:
                Finish(station, board, contract, payTaker: false);
                Log(user, contract, "settled it for the poster", LogImpact.Medium);
                return null;
        }

        // The board changed since the PDA last showed it, or the message is forged.
        return "contract-board-error-not-allowed";
    }

    /// <summary>
    /// Withdraws or confirms a department's contract on behalf of whoever manages the department.
    /// </summary>
    /// <param name="revision">Revision of the contract the console showed. A different one means it changed since.</param>
    /// <param name="ownAccounts">Accounts of the ID cards the user carries. They can't be paid by their own confirmation.</param>
    /// <returns>Why it failed, or null if it worked.</returns>
    public LocId? TryActForDepartment(Entity<PersonalBankComponent> station,
        ProtoId<CargoAccountPrototype> department,
        int id,
        int revision,
        BankContractAction action,
        HashSet<int> ownAccounts,
        EntityUid user)
    {
        if (!TryGetContract(station, id, out var board, out var contract) || contract.PosterDepartment != department)
            return "contract-board-error-gone";

        if (contract.Revision != revision)
            return "contract-board-error-changed";

        switch (action)
        {
            case BankContractAction.Cancel when contract.Status == BankContractStatus.Open:
                Finish(station, board, contract, payTaker: false);
                Log(user, contract, "withdrew");
                return null;

            // A head who took the department's contract can't pay themselves from the department's money.
            case BankContractAction.Confirm when contract.Status == BankContractStatus.Taken
                                                 && contract.TakerAccount is { } taker
                                                 && !ownAccounts.Contains(taker):
                Finish(station, board, contract, payTaker: true);
                Log(user, contract, "confirmed it", LogImpact.Medium);
                return null;
        }

        return "contract-board-error-not-allowed";
    }

    /// <summary>
    /// The contract as a PDA or a console shows it.
    /// </summary>
    /// <param name="viewer">Personal account of whoever looks at it, or null for a department.</param>
    public BankContractEntry ToEntry(BankContract contract, int? viewer)
    {
        return new BankContractEntry
        {
            Id = contract.Id,
            Title = contract.Title,
            Description = contract.Description,
            Reward = contract.Reward,
            PosterName = contract.PosterName,
            TakerName = contract.TakerName,
            Status = contract.Status,
            Revision = contract.Revision,
            Mine = viewer != null && contract.PosterAccount == viewer,
            TakenByMe = viewer != null && contract.TakerAccount == viewer,
        };
    }

    private bool TryGetContract(EntityUid station,
        int id,
        [NotNullWhen(true)] out ContractBoardComponent? board,
        [NotNullWhen(true)] out BankContract? contract)
    {
        contract = null;
        if (!TryComp(station, out board))
            return false;

        foreach (var candidate in board.Contracts)
        {
            if (candidate.Id != id)
                continue;

            contract = candidate;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Pays the reward to whoever took the contract, or back to the poster, and takes the contract off the board.
    /// If the account that should get it is gone, the poster gets it, and if that is gone too, it leaves the round.
    /// A department's reward goes back to the department's account.
    /// </summary>
    private void Finish(Entity<PersonalBankComponent> station, ContractBoardComponent board, BankContract contract, bool payTaker)
    {
        board.Contracts.Remove(contract);

        if (payTaker
            && contract.TakerAccount is { } taker
            && _bank.TryGetAccount(taker, out var takerStation, out var takerAccount))
        {
            _bank.AdjustBalance(takerStation.Value, takerAccount, contract.Reward, PersonalBankTransactionKind.ContractReward, contract.Title);
        }
        else if (contract.PosterDepartment is { } department)
        {
            _bank.RefundDepartment(station, department, contract.Reward);
        }
        else if (contract.PosterAccount is { } poster && _bank.TryGetAccount(poster, out var posterStation, out var posterAccount))
        {
            _bank.AdjustBalance(posterStation.Value, posterAccount, contract.Reward, PersonalBankTransactionKind.ContractRefunded, contract.Title);
        }

        Changed(station);
    }

    private void Log(EntityUid user, BankContract contract, string what, LogImpact impact = LogImpact.Low)
    {
        _adminLog.Add(LogType.Economy, impact,
            $"{ToPrettyString(user):user} {what}: contract {contract.Id} \"{contract.Title}\" for {contract.Reward} spesos by {(contract.PosterDepartment is { } department ? $"department {department}" : $"account {contract.PosterAccount}")} ({contract.PosterName})");
    }

    private void Changed(EntityUid station)
    {
        var ev = new ContractBoardChangedEvent(station);
        RaiseLocalEvent(ref ev);
    }
}

/// <summary>
/// Raised broadcast when a contract on a station's board is posted, taken, given up or finished.
/// </summary>
[ByRefEvent]
public readonly record struct ContractBoardChangedEvent(EntityUid Station);
