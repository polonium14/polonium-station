using Content.Shared.Access;
using Content.Shared.Cargo.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Economy;

/// <summary>
/// The console for personal accounts: salary multipliers, bonuses, freezing and salary advances.
/// The ID cards the user carries decide, in hand or in the PDA, as on other computers. <see cref="FullAccess"/>
/// manages everyone, one of <see cref="DepartmentAccess"/> only that head's department, any other card nobody.
/// On a request console with a <see cref="Department"/> it is a tab of the console's screen instead.
/// </summary>
[RegisterComponent, NetworkedComponent, Access(typeof(SharedAccountingConsoleSystem))]
public sealed partial class AccountingConsoleComponent : Component
{
    /// <summary>
    /// Lowest salary multiplier the console can set.
    /// </summary>
    [DataField]
    public float MinMultiplier = 0.5f;

    /// <summary>
    /// Highest salary multiplier the console can set.
    /// </summary>
    [DataField]
    public float MaxMultiplier = 1.5f;

    /// <summary>
    /// Step between salary multipliers.
    /// </summary>
    [DataField]
    public float MultiplierStep = 0.1f;

    /// <summary>
    /// Access on the ID card that manages every account and can freeze them.
    /// </summary>
    [DataField]
    public List<ProtoId<AccessLevelPrototype>> FullAccess = new() { "HeadOfPersonnel" };

    /// <summary>
    /// Access of each department head and the department account whose people that head manages.
    /// </summary>
    [DataField]
    public Dictionary<ProtoId<AccessLevelPrototype>, ProtoId<CargoAccountPrototype>> DepartmentAccess = new();

    /// <summary>
    /// Set on admin consoles: they need no ID card, list the accounts of every station
    /// wherever they stand, and sign changes in the account history with this text.
    /// </summary>
    [DataField]
    public LocId? AdminSignature;

    /// <summary>
    /// Set on department request consoles. The accounts are then a tab of the console's own screen, and only this
    /// department's people are listed. Full access manages
    /// them all and can freeze, the head's access only the head's own department. Another tab there posts and
    /// manages the department's contracts, paid from its account.
    /// </summary>
    [DataField]
    public ProtoId<CargoAccountPrototype>? Department;

    /// <summary>
    /// The account each user looks at, because each sees their own screen with their own access.
    /// Only the server sets it.
    /// </summary>
    [ViewVariables]
    public Dictionary<EntityUid, int> SelectedByUser = new();
}
