using Robust.Shared.Configuration;

namespace Content.Shared.CCVar;

public sealed partial class CCVars
{
    /// <summary>
    /// Whether crew members get personal bank accounts and salaries. Read when an account would be opened
    /// and on every payday, so turning it off mid-round stops new accounts and payments.
    /// </summary>
    public static readonly CVarDef<bool> EconomyEnabled =
        CVarDef.Create("economy.enabled", true, CVar.SERVERONLY);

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
}
