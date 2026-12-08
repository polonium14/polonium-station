using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Economy;

/// <summary>
/// A fine as the fines program printed it when it was issued. It keeps that moment: paying or cancelling
/// the fine later doesn't change the ticket.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class FineTicketComponent : Component
{
    /// <summary>
    /// Number of the fine, printed as its document number.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int FineId;

    /// <summary>
    /// The fined account.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int AccountNumber;

    /// <summary>
    /// Owner of the fined account when the fine was issued.
    /// </summary>
    [DataField, AutoNetworkedField]
    public string Name = string.Empty;

    [DataField, AutoNetworkedField]
    public int Amount;

    [DataField, AutoNetworkedField]
    public string Reason = string.Empty;

    /// <summary>
    /// Name on the ID card of whoever issued the fine.
    /// </summary>
    [DataField, AutoNetworkedField]
    public string IssuedBy = string.Empty;

    /// <summary>
    /// Round time at which the fine was issued.
    /// </summary>
    [DataField, AutoNetworkedField]
    public TimeSpan Time;

    /// <summary>
    /// Round time by which the fine must be paid.
    /// </summary>
    [DataField, AutoNetworkedField]
    public TimeSpan Deadline;
}

[Serializable, NetSerializable]
public enum FineTicketUiKey : byte
{
    Key,
}
