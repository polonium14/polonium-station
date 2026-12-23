namespace Content.Server._Polonium.Economy;

/// <summary>
/// Put on the job mind role so the character window shows the account number and PIN.
/// The PIN is read from the account, so a reset by an admin shows up there too.
/// </summary>
[RegisterComponent, Access(typeof(PersonalBankSystem))]
public sealed partial class PersonalBankBriefingComponent : Component
{
    /// <summary>
    /// The account to describe.
    /// </summary>
    [DataField]
    public int AccountNumber;

    /// <summary>
    /// Station whose bank holds the account.
    /// </summary>
    [DataField]
    public EntityUid Station;
}
