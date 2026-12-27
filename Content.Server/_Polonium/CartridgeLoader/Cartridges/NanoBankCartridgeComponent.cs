using Content.Shared._Polonium.Economy;
using Content.Shared.Access;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.CartridgeLoader.Cartridges;

/// <summary>
/// PDA program for the personal bank account opened by the ID card in the PDA: balance, history, transfers,
/// fines, private orders, department helpers and the contract board. The PIN is entered once per session; leaving the program, closing the PDA,
/// changing the card or a new PIN ends the session.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(NanoBankCartridgeSystem))]
public sealed partial class NanoBankCartridgeComponent : Component
{
    /// <summary>
    /// How often the open program checks whether the ID card in the PDA changed.
    /// </summary>
    [DataField]
    public TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// When the ID card is checked next.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextUpdate;

    /// <summary>
    /// ID card the last state was built for.
    /// </summary>
    [ViewVariables]
    public EntityUid? LastCard;

    /// <summary>
    /// ID card whose PIN was entered in this session, or null if nobody is logged in.
    /// </summary>
    [ViewVariables]
    public EntityUid? SessionCard;

    /// <summary>
    /// Account number last looked up for a transfer.
    /// </summary>
    [ViewVariables]
    public int? RecipientNumber;

    /// <summary>
    /// Why the last action failed, shown in the program until the next action or card change.
    /// </summary>
    [ViewVariables]
    public LocId? Error;

    /// <summary>
    /// Access on the ID card that settles disputes over contracts on the board.
    /// </summary>
    [DataField]
    public List<ProtoId<AccessLevelPrototype>> ArbiterAccess = new() { "HeadOfPersonnel" };

    /// <summary>
    /// Money coming into the account that rings the PDA holding its ID card, with the notification text for each kind.
    /// The text gets <c>$amount</c>, <c>$counterparty</c> and <c>$percent</c>.
    /// </summary>
    [DataField]
    public Dictionary<PersonalBankTransactionKind, LocId> IncomeNotifications = new()
    {
        { PersonalBankTransactionKind.TransferIn, "nanobank-notification-transfer-in" },
        { PersonalBankTransactionKind.Salary, "nanobank-notification-salary" },
        { PersonalBankTransactionKind.Bonus, "nanobank-notification-bonus" },
        { PersonalBankTransactionKind.ContractReward, "nanobank-notification-contract-reward" },
        { PersonalBankTransactionKind.CardSale, "nanobank-notification-card-sale" },
    };
}
