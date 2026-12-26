using System.Diagnostics.CodeAnalysis;
using Content.Shared._Polonium.Economy;
using Content.Shared.Administration.Logs;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.CCVar;
using Content.Shared.Database;
using Content.Shared.Mind;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Economy;

/// <summary>
/// Contracts the crew posts for each other in NanoBank. Posting takes the reward from the poster's account; the reward waits on the board until the poster confirms the work and it goes to whoever took the
/// contract. An open contract, or one taken long ago, can be withdrawn for the reward back. A dispute over a taken contract is settled
/// by an arbiter, the Head of Personnel, who pays either side.
/// A department head can also post a contract for the department on its request console: the department's account
/// pays it, within the same limit per pay cycle as bonuses, and whoever manages the department there confirms it.
/// </summary>
public sealed partial class ContractBoardSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private PaydaySystem _payday = default!;
    [Dependency] private PersonalBankSystem _bank = default!;
    [Dependency] private SharedMindSystem _mind = default!;

    private int _minReward;
    private int _maxOpen;
    private int _maxTaken;
    private TimeSpan _withdrawDelay;

    /// <summary>
    /// Smallest reward of a new contract.
    /// </summary>
    public int MinReward => _minReward;

    public override void Initialize()
    {
        base.Initialize();

        Subs.CVar(_cfg, CCVars.EconomyContractMinReward, value => _minReward = Math.Max(1, value), true);
        Subs.CVar(_cfg, CCVars.EconomyContractMaxOpen, value => _maxOpen = Math.Max(1, value), true);
        Subs.CVar(_cfg, CCVars.EconomyContractMaxTaken, value => _maxTaken = Math.Max(1, value), true);
        Subs.CVar(_cfg, CCVars.EconomyContractWithdrawDelay, value => _withdrawDelay = TimeSpan.FromMinutes(Math.Max(0f, value)), true);
    }

    /// <summary>
    /// Unfinished contracts on the station's board, oldest first.
    /// </summary>
    public IReadOnlyList<BankContract> GetContracts(EntityUid station)
    {
        return TryComp<ContractBoardComponent>(station, out var board) ? board.Contracts : Array.Empty<BankContract>();
    }

    /// <summary>
    /// Posts a contract and takes its reward from the account.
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

        if (reward > account.Balance)
            return PersonalBankSystem.GetErrorLocId(PersonalBankResult.InsufficientFunds);

        var added = new BankContract
        {
            Id = board.NextId++,
            Title = title,
            Description = description,
            Reward = reward,
            PosterAccount = account.Number,
            PosterName = account.OwnerName,
            PosterMind = GetMind(user),
        };
        board.Contracts.Add(added);

        _bank.AdjustBalance(station, account, -reward, PersonalBankTransactionKind.ContractPosted, title);
        _adminLog.Add(LogType.Economy, LogImpact.Low,
            $"{ToPrettyString(user):user} posted contract {added.Id} \"{title}\" for {reward} spesos from account {account.Number} ({account.OwnerName})");
        Changed(station);
        return null;
    }

    /// <summary>
    /// Posts a contract for a department and takes its reward from the department's account. It counts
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

        var result = _bank.TrySpendDepartmentMoney(station, department, reward);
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
            PosterMind = GetMind(user),
            PayCycle = _bank.GetPayCycle(station),
        };
        board.Contracts.Add(added);

        _adminLog.Add(LogType.Economy, LogImpact.Medium,
            $"{ToPrettyString(user):user} ({postedBy}) posted contract {added.Id} \"{title}\" for {reward} spesos from department {department}");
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

    private static int CountTaken(ContractBoardComponent board, int account)
    {
        var taken = 0;
        foreach (var contract in board.Contracts)
        {
            if (contract.TakerAccount == account)
                taken++;
        }

        return taken;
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

        // An arbiter can't settle a contract they posted or took, with another card they carry or none at all.
        if (arbiter && (action == BankContractAction.PayTaker || action == BankContractAction.RefundPoster))
        {
            var carried = _bank.GetCarriedAccounts(user);
            if (contract.PosterAccount is { } poster && carried.Contains(poster)
                || contract.TakerAccount is { } taker && carried.Contains(taker)
                || IsParty(contract, user))
                return "contract-board-error-not-allowed";
        }

        switch (action)
        {
            case BankContractAction.Cancel when mine && contract.WithdrawableAt > _timing.CurTime:
                return "contract-board-error-too-early";

            // The taker may be gone, so the reward can't wait for them forever.
            case BankContractAction.Cancel when mine:
                Finish(station, board, contract, payTaker: false);
                LogContract(user, contract, "withdrew");
                return null;

            case BankContractAction.Take when !mine && contract.Status == BankContractStatus.Open:
                if (CountTaken(board, account.Number) >= _maxTaken)
                    return "contract-board-error-too-many-taken";

                contract.Status = BankContractStatus.Taken;
                contract.TakerAccount = account.Number;
                contract.TakerName = account.OwnerName;
                contract.TakerMind = GetMind(user);
                contract.WithdrawableAt = _timing.CurTime + _withdrawDelay;
                contract.Revision++;
                LogContract(user, contract, $"took it with account {account.Number} ({account.OwnerName})");
                Changed(station);
                return null;

            case BankContractAction.Abandon when takenByMe && contract.Status == BankContractStatus.Taken:
                contract.Status = BankContractStatus.Open;
                contract.TakerAccount = null;
                contract.TakerName = null;
                contract.TakerMind = null;
                contract.WithdrawableAt = null;
                contract.Revision++;
                LogContract(user, contract, "gave it up");
                Changed(station);
                return null;

            case BankContractAction.Confirm when mine && contract.Status == BankContractStatus.Taken:
                Finish(station, board, contract, payTaker: true);
                LogContract(user, contract, "confirmed it");
                return null;

            // An arbiter can't settle a contract they posted or took themselves.
            case BankContractAction.PayTaker when arbiter && !mine && !takenByMe && contract.Status == BankContractStatus.Taken:
                Finish(station, board, contract, payTaker: true);
                LogContract(user, contract, "settled it for the taker", LogImpact.Medium);
                return null;

            case BankContractAction.RefundPoster when arbiter && !mine && !takenByMe:
                Finish(station, board, contract, payTaker: false);
                LogContract(user, contract, "settled it for the poster", LogImpact.Medium);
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
            case BankContractAction.Cancel when contract.WithdrawableAt > _timing.CurTime:
                return "contract-board-error-too-early";

            case BankContractAction.Cancel:
                Finish(station, board, contract, payTaker: false);
                LogContract(user, contract, "withdrew");
                return null;

            // A head who took the department's contract can't pay themselves from the department's money,
            // also after putting away the card they took it with.
            case BankContractAction.Confirm when contract.Status == BankContractStatus.Taken
                                                 && contract.TakerAccount is { } taker
                                                 && !ownAccounts.Contains(taker)
                                                 && !IsTaker(contract, user):
                Finish(station, board, contract, payTaker: true);
                LogContract(user, contract, "confirmed it", LogImpact.Medium);
                return null;
        }

        return "contract-board-error-not-allowed";
    }

    /// <summary>
    /// Whether <paramref name="user"/> took the contract, whichever cards they carry now.
    /// </summary>
    public bool IsTaker(BankContract contract, EntityUid user)
    {
        return contract.TakerMind is { } taker && GetMind(user) == taker;
    }

    /// <summary>
    /// Whether <paramref name="user"/> posted or took the contract, whichever cards they carry now.
    /// </summary>
    private bool IsParty(BankContract contract, EntityUid user)
    {
        return IsTaker(contract, user) || contract.PosterMind is { } poster && GetMind(user) == poster;
    }

    private EntityUid? GetMind(EntityUid user)
    {
        return _mind.TryGetMind(user, out var mind, out _) ? mind : null;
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
            WithdrawableAt = contract.WithdrawableAt is { } time ? _payday.ToRoundTime(time) : null,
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
            _bank.RefundDepartment(station, department, contract.Reward, contract.PayCycle);
        }
        else if (contract.PosterAccount is { } poster && _bank.TryGetAccount(poster, out var posterStation, out var posterAccount))
        {
            _bank.AdjustBalance(posterStation.Value, posterAccount, contract.Reward, PersonalBankTransactionKind.ContractRefunded, contract.Title);
        }

        Changed(station);
    }

    private void LogContract(EntityUid user, BankContract contract, string what, LogImpact impact = LogImpact.Low)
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
