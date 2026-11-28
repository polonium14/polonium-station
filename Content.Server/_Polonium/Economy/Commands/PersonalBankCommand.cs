using System.Linq;
using Content.Server.Administration;
using Content.Shared._Polonium.Economy;
using Content.Shared.Administration;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Robust.Shared.Toolshed;

namespace Content.Server._Polonium.Economy.Commands;

/// <summary>
/// Admin tools for personal bank accounts, e.g. <c>personalbank:get 123456 personalbank:adjust 500</c>.
/// </summary>
[ToolshedCommand, AdminCommand(AdminFlags.Admin)]
public sealed partial class PersonalBankCommand : ToolshedCommand
{
    private PersonalBankSystem? _bank;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;

    [CommandImplementation("list")]
    public IEnumerable<PersonalBankAccountRef> List()
    {
        _bank ??= GetSys<PersonalBankSystem>();

        return _bank.GetAllAccounts().Select(x => new PersonalBankAccountRef(x.Station, x.Account, _bank));
    }

    [CommandImplementation("get")]
    public IEnumerable<PersonalBankAccountRef> Get(int number)
    {
        _bank ??= GetSys<PersonalBankSystem>();

        if (_bank.TryGetAccount(number, out var station, out var account))
            yield return new PersonalBankAccountRef(station.Value, account, _bank);
    }

    [CommandImplementation("adjust")]
    public IEnumerable<PersonalBankAccountRef> Adjust(IInvocationContext ctx,
        [PipedArgument] IEnumerable<PersonalBankAccountRef> accounts,
        int by)
    {
        _bank ??= GetSys<PersonalBankSystem>();

        foreach (var account in accounts)
        {
            _bank.AdjustBalance(account.Station, account.Account, by, PersonalBankTransactionKind.AdminAdjustment);
            Log(ctx, $"adjusted personal account {account.Account.Number} ({account.Account.OwnerName}) by {by} spesos");
            yield return account;
        }
    }

    [CommandImplementation("set")]
    public IEnumerable<PersonalBankAccountRef> Set(IInvocationContext ctx,
        [PipedArgument] IEnumerable<PersonalBankAccountRef> accounts,
        int balance)
    {
        _bank ??= GetSys<PersonalBankSystem>();

        foreach (var account in accounts)
        {
            _bank.AdjustBalance(account.Station, account.Account, balance - account.Account.Balance, PersonalBankTransactionKind.AdminAdjustment);
            Log(ctx, $"set personal account {account.Account.Number} ({account.Account.OwnerName}) to {balance} spesos");
            yield return account;
        }
    }

    [CommandImplementation("unlock")]
    public IEnumerable<PersonalBankAccountRef> Unlock(IInvocationContext ctx,
        [PipedArgument] IEnumerable<PersonalBankAccountRef> accounts)
    {
        _bank ??= GetSys<PersonalBankSystem>();

        foreach (var account in accounts)
        {
            _bank.Unlock(account.Account);
            Log(ctx, $"unlocked personal account {account.Account.Number} ({account.Account.OwnerName})");
            yield return account;
        }
    }

    [CommandImplementation("resetpin")]
    public IEnumerable<PersonalBankAccountRef> ResetPin(IInvocationContext ctx,
        [PipedArgument] IEnumerable<PersonalBankAccountRef> accounts)
    {
        _bank ??= GetSys<PersonalBankSystem>();

        foreach (var account in accounts)
        {
            _bank.ResetPin(account.Account);
            Log(ctx, $"reset the PIN of personal account {account.Account.Number} ({account.Account.OwnerName})");
            yield return account;
        }
    }

    private void Log(IInvocationContext ctx, string action)
    {
        _adminLog.Add(LogType.Economy, LogImpact.High, $"{ctx.Session?.Name ?? "Server console"} {action}");
    }
}

/// <summary>
/// An account as shown in the console.
/// </summary>
public readonly record struct PersonalBankAccountRef(
    Entity<PersonalBankComponent> Station,
    PersonalBankAccount Account,
    PersonalBankSystem Bank)
{
    public override string ToString()
    {
        var locked = Bank.IsLocked(Account) ? ", locked" : string.Empty;
        return $"{Account.Number} {Account.OwnerName}: {Account.Balance} (PIN {Account.Pin}{locked})";
    }
}
