// ReSharper disable CheckNamespace
using System.Numerics;
using Content.Client._Polonium.Economy;
using Content.Shared._Polonium.Economy;
using Robust.Client.Player;

namespace Content.Client.Cargo.UI;

/// <summary>
/// The accounts tab of the funding allocation console, the same as on the accounting console,
/// for whoever manages the crew's accounts with the ID they carry.
/// </summary>
public sealed partial class FundingAllocationMenu
{
    private const int AllocationTab = 0;
    private const int AccountsTab = 1;

    /// <summary>
    /// The accounts screen needs more room than the allocation table.
    /// </summary>
    private static readonly Vector2 AccountsMinSize = new(800, 540);

    [Dependency] private IPlayerManager _player = default!;

    private AccountingConsoleSystem _accounting = default!;
    private EntityUid _owner;
    private bool _canUseAccounts;

    /// <summary>
    /// The cards the user carried when the last accounts state came.
    /// </summary>
    private readonly HashSet<EntityUid> _stateAccess = new();

    /// <summary>
    /// Seconds since the last access check, starting full so the first frame checks.
    /// </summary>
    private float _sinceAccessCheck = SharedAccountingConsoleSystem.AccessCheckInterval;

    /// <summary>
    /// The user may now see the accounts tab, so they need its current state.
    /// </summary>
    public event Action? OnAccountsRefresh;

    private void InitAccountsTab()
    {
        _accounting = _entityManager.System<AccountingConsoleSystem>();
        TabContainer.SetTabTitle(AllocationTab, Loc.GetString("funding-allocation-tab-title"));
        TabContainer.SetTabTitle(AccountsTab, Loc.GetString("accounting-console-tab-title"));
        TabContainer.SetTabVisible(AccountsTab, false);
    }

    /// <summary>
    /// Sets the console whose accounts the tab shows.
    /// </summary>
    public void SetOwner(EntityUid owner)
    {
        _owner = owner;
    }

    /// <summary>
    /// Shows a new state of the accounts tab and remembers the cards it came with.
    /// </summary>
    public void UpdateAccountsState(AccountingConsoleUiState state)
    {
        _accounting.GetCarriedAccess(_player.LocalEntity, _stateAccess);
        AccountsPanel.UpdateState(state);
    }

    private void UpdateAccountsTab(float frameTime)
    {
        _sinceAccessCheck += frameTime;
        if (_sinceAccessCheck < SharedAccountingConsoleSystem.AccessCheckInterval)
            return;

        _sinceAccessCheck = 0;

        // The server sends the accounts only to whoever may manage them and checks every change.
        var canUseAccounts = _player.LocalEntity is { } user
                             && _entityManager.TryGetComponent<AccountingConsoleComponent>(_owner, out var accounting)
                             && _accounting.TryGetScope((_owner, accounting), user, out _, out _);
        // Another card can change what they manage and which account is their own while the tab stays.
        if (_accounting.CarriedAccessDiffers(_player.LocalEntity, _stateAccess) && canUseAccounts && _canUseAccounts)
            OnAccountsRefresh?.Invoke();

        if (canUseAccounts == _canUseAccounts)
            return;

        _canUseAccounts = canUseAccounts;
        TabContainer.SetTabVisible(AccountsTab, canUseAccounts);
        if (!canUseAccounts && TabContainer.CurrentTab == AccountsTab)
            TabContainer.CurrentTab = AllocationTab;

        // The tab bar is laid out only on measure, which changing a tab's visibility doesn't trigger.
        TabContainer.InvalidateMeasure();

        if (!canUseAccounts)
            return;

        MinSize = Vector2.Max(MinSize, AccountsMinSize);
        OnAccountsRefresh?.Invoke();
    }
}
