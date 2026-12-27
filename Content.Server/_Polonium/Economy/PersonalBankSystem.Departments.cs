using Content.Shared._Polonium.Economy;
using Content.Shared.Cargo.Components;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.CCVar;
using Content.Shared.Database;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Economy;

/// <summary>
/// Departments and their people: which department an account belongs to, and the money a head hands out from the
/// department's account in bonuses and contracts, limited together in each pay cycle.
/// </summary>
public sealed partial class PersonalBankSystem
{
    private float _bonusLimit;

    private void InitializeDepartments()
    {
        Subs.CVar(_cfg, CCVars.EconomyBonusLimit, value => _bonusLimit = Math.Clamp(value, 0f, 1f), true);
    }

    // Separate fields, because tests validate the ids only in static fields, not inside the dictionary.
    // They come before the dictionary, which reads them when it is built.
    private static readonly ProtoId<CargoAccountPrototype> CargoAccount = "Cargo";
    private static readonly ProtoId<CargoAccountPrototype> EngineeringAccount = "Engineering";
    private static readonly ProtoId<CargoAccountPrototype> MedicalAccount = "Medical";
    private static readonly ProtoId<CargoAccountPrototype> ScienceAccount = "Science";
    private static readonly ProtoId<CargoAccountPrototype> SecurityAccount = "Security";
    private static readonly ProtoId<CargoAccountPrototype> ServiceAccount = "Service";
    private static readonly ProtoId<DepartmentPrototype> CargoDepartment = "Cargo";
    private static readonly ProtoId<DepartmentPrototype> EngineeringDepartment = "Engineering";
    private static readonly ProtoId<DepartmentPrototype> MedicalDepartment = "Medical";
    private static readonly ProtoId<DepartmentPrototype> ScienceDepartment = "Science";
    private static readonly ProtoId<DepartmentPrototype> SecurityDepartment = "Security";
    private static readonly ProtoId<DepartmentPrototype> CivilianDepartment = "Civilian";

    /// <summary>
    /// Department accounts and the departments they belong to, for showing their names.
    /// </summary>
    private static readonly Dictionary<ProtoId<CargoAccountPrototype>, ProtoId<DepartmentPrototype>> Departments = new()
    {
        [CargoAccount] = CargoDepartment,
        [EngineeringAccount] = EngineeringDepartment,
        [MedicalAccount] = MedicalDepartment,
        [ScienceAccount] = ScienceDepartment,
        [SecurityAccount] = SecurityDepartment,
        [ServiceAccount] = CivilianDepartment,
    };

    /// <summary>
    /// The department that pays the owner's salary, or null when Central Command pays it or there is none.
    /// </summary>
    public ProtoId<CargoAccountPrototype>? GetDepartment(PersonalBankAccount account)
    {
        return GetSalary(account).Account;
    }

    #region Department money

    /// <summary>
    /// How much the department can still pay in bonuses and contracts in this pay cycle.
    /// </summary>
    public int GetBonusLimit(Entity<PersonalBankComponent> station, ProtoId<CargoAccountPrototype> department)
    {
        if (!TryComp<StationBankAccountComponent>(station, out var departments)
            || !_cargo.TryGetAccount((station, departments), department, out var balance))
            return 0;

        // Counting what was paid keeps the limit the same however the bonuses are split.
        var paid = station.Comp.BonusesPaid.GetValueOrDefault(department);
        // A refund in the same cycle is money that was there before, not new money, so it doesn't raise the base
        // the limit comes from. It stays counted in what was paid, so the limit stays used.
        var refunded = station.Comp.BonusesRefunded.GetValueOrDefault(department);
        // Decimal, because a float fraction such as 0.7 would floor one speso short.
        var limit = (int) Math.Floor((decimal) _bonusLimit * (Math.Max(0, balance) + paid - refunded)) - paid;
        return Math.Clamp(limit, 0, Math.Max(0, balance));
    }

    /// <summary>
    /// Pays a one-off bonus from the department's account to the owner.
    /// </summary>
    /// <param name="department">The department that pays. The owner must belong to it.</param>
    /// <param name="changedBy">Name of whoever gave it, for the account's history.</param>
    public PersonalBankResult TryGiveBonus(Entity<PersonalBankComponent> station,
        PersonalBankAccount account,
        ProtoId<CargoAccountPrototype> department,
        int amount,
        string changedBy,
        EntityUid user)
    {
        if (GetDepartment(account) != department)
            return PersonalBankResult.NotInDepartment;

        // Freezing stops every payment, and a head can't lift it.
        if (account.Frozen)
            return PersonalBankResult.Frozen;

        var result = TrySpendDepartmentMoney(station, department, amount);
        if (result != PersonalBankResult.Success)
            return result;

        AdjustBalance(station, account, amount, PersonalBankTransactionKind.Bonus, changedBy);

        _adminLog.Add(LogType.Economy, LogImpact.Medium,
            $"{ToPrettyString(user):user} paid a bonus of {amount} spesos from {department} to account {account.Number} ({account.OwnerName})");
        return PersonalBankResult.Success;
    }

    /// <summary>
    /// Takes money a head hands out, in a bonus or a contract, from the department's account and counts it towards
    /// the limit of the pay cycle.
    /// </summary>
    public PersonalBankResult TrySpendDepartmentMoney(Entity<PersonalBankComponent> station,
        ProtoId<CargoAccountPrototype> department,
        int amount)
    {
        if (amount <= 0)
            return PersonalBankResult.InvalidAmount;

        if (amount > GetBonusLimit(station, department))
            return PersonalBankResult.BonusLimit;

        if (!TryComp<StationBankAccountComponent>(station, out var departments))
            return PersonalBankResult.DepartmentShort;

        _cargo.UpdateBankAccount((station, departments), -amount, department);
        station.Comp.BonusesPaid[department] = station.Comp.BonusesPaid.GetValueOrDefault(department) + amount;
        return PersonalBankResult.Success;
    }

    /// <summary>
    /// Gives money back to the department's account, e.g. the reward of a withdrawn contract. The limit of the pay
    /// cycle stays used, because the money may come back in a later cycle than the one it left in.
    /// </summary>
    /// <param name="spentInCycle">The pay cycle the money left in, see <see cref="GetPayCycle"/>.</param>
    public void RefundDepartment(Entity<PersonalBankComponent> station, ProtoId<CargoAccountPrototype> department, int amount, int spentInCycle)
    {
        if (amount <= 0 || !TryComp<StationBankAccountComponent>(station, out var departments))
            return;

        // Before the balance changes, because open consoles read the limit as soon as it does.
        if (spentInCycle == station.Comp.PayCycle)
            station.Comp.BonusesRefunded[department] = station.Comp.BonusesRefunded.GetValueOrDefault(department) + amount;

        _cargo.UpdateBankAccount((station, departments), amount, department);
    }

    /// <summary>
    /// Number of the station's current pay cycle.
    /// </summary>
    public int GetPayCycle(Entity<PersonalBankComponent> station)
    {
        return station.Comp.PayCycle;
    }

    /// <summary>
    /// Whether the id names one of the department accounts heads manage. Ids from the network can be anything.
    /// </summary>
    public bool IsDepartment(ProtoId<CargoAccountPrototype> department)
    {
        return department.Id != null && Departments.ContainsKey(department);
    }

    #endregion

    /// <summary>
    /// Name of the department behind a department account, as players see it.
    /// </summary>
    public string DepartmentName(ProtoId<CargoAccountPrototype> department)
    {
        if (Departments.TryGetValue(department, out var id) && _proto.TryIndex(id, out var proto))
            return Loc.GetString(proto.Name);

        return _proto.TryIndex(department, out var account) ? Loc.GetString(account.Name) : department.Id;
    }
}
