using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.CartridgeLoader.Cartridges;

/// <summary>
/// PDA program for the personal bank account opened by the ID card in the PDA:
/// balance, history, transfers, cash and linking a new card.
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
    /// Account number last looked up for a transfer.
    /// </summary>
    [ViewVariables]
    public int? RecipientNumber;

    /// <summary>
    /// Why the last action failed, shown in the program until the next action or card change.
    /// </summary>
    [ViewVariables]
    public LocId? Error;
}
