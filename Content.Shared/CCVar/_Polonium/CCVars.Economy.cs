using Robust.Shared.Configuration;

namespace Content.Shared.CCVar;

public sealed partial class CCVars
{
    /// <summary>
    /// Minutes between paydays. Changes apply from the next cycle.
    /// </summary>
    public static readonly CVarDef<float> EconomyPaydayInterval =
        CVarDef.Create("economy.payday_interval", 15f, CVar.SERVERONLY);

    /// <summary>
    /// Minutes a crew member has to be in the round before a payday to receive that payday's salary.
    /// </summary>
    public static readonly CVarDef<float> EconomyPaydayMinPlaytime =
        CVarDef.Create("economy.payday_min_playtime", 5f, CVar.SERVERONLY);

    /// <summary>
    /// Multiplier for every salary and for the starting balance.
    /// </summary>
    public static readonly CVarDef<float> EconomySalaryMultiplier =
        CVarDef.Create("economy.salary_multiplier", 1f, CVar.SERVERONLY);

    /// <summary>
    /// Smallest balance a new account opens with, before economy.salary_multiplier. An account opens with one
    /// salary, so this lifts the low-paid jobs, whose single salary doesn't buy even basic tools.
    /// </summary>
    public static readonly CVarDef<int> EconomyMinStartingBalance =
        CVarDef.Create("economy.min_starting_balance", 300, CVar.SERVERONLY);

    /// <summary>
    /// Central Command subsidy paid to each department at the start of a pay cycle, as a multiple of the
    /// salaries its people will be owed. Above 1 the department has a buffer, below 1 it pays part of the salaries itself.
    /// </summary>
    public static readonly CVarDef<float> EconomySubsidyMultiplier =
        CVarDef.Create("economy.subsidy_multiplier", 1.1f, CVar.SERVERONLY);

    /// <summary>
    /// Minutes an account stays locked after too many wrong PINs in a row.
    /// </summary>
    public static readonly CVarDef<float> EconomyPinLockout =
        CVarDef.Create("economy.pin_lockout", 2f, CVar.SERVERONLY);

    /// <summary>
    /// Minutes the fined crew member has to pay a fine. After that the fine expires unpaid and Security is told
    /// on its radio. Changes apply to fines issued afterwards.
    /// </summary>
    public static readonly CVarDef<float> EconomyFineDeadline =
        CVarDef.Create("economy.fine_deadline", 15f, CVar.SERVERONLY);

    /// <summary>
    /// Markup on the department cost of a cargo product ordered with personal money, as a fraction:
    /// 0.1 means 10% more. The whole price goes to the Cargo account. Replicated, so the PDA shows the same price.
    /// </summary>
    public static readonly CVarDef<float> EconomyPrivateOrderMarkup =
        CVarDef.Create("economy.private_order_markup", 0.1f, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    /// How much of a department's money its head can hand out as bonuses in one pay cycle, as a fraction of the
    /// department balance plus the bonuses already paid in the cycle. 0.2 means a fifth.
    /// </summary>
    public static readonly CVarDef<float> EconomyBonusLimit =
        CVarDef.Create("economy.bonus_limit", 0.2f, CVar.SERVERONLY);

    /// <summary>
    /// Smallest reward of a contract on the NanoBank contract board.
    /// </summary>
    public static readonly CVarDef<int> EconomyContractMinReward =
        CVarDef.Create("economy.contract_min_reward", 20, CVar.SERVERONLY);

    /// <summary>
    /// How many unfinished contracts one account can have posted at once, against spam.
    /// </summary>
    public static readonly CVarDef<int> EconomyContractMaxOpen =
        CVarDef.Create("economy.contract_max_open", 3, CVar.SERVERONLY);

    /// <summary>
    /// How many contracts one account can have taken at once, so nobody takes the whole board.
    /// </summary>
    public static readonly CVarDef<int> EconomyContractMaxTaken =
        CVarDef.Create("economy.contract_max_taken", 3, CVar.SERVERONLY);

    /// <summary>
    /// Minutes after which the poster can withdraw a contract that someone took but hasn't finished. Changes apply to
    /// contracts taken afterwards.
    /// </summary>
    public static readonly CVarDef<float> EconomyContractWithdrawDelay =
        CVarDef.Create("economy.contract_withdraw_delay", 15f, CVar.SERVERONLY);
}
