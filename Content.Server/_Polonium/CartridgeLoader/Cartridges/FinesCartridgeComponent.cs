using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.CartridgeLoader.Cartridges;

/// <summary>
/// PDA program for Security: issues fines, prints a ticket for each and lists the unpaid and expired ones. It works only
/// while the ID card in the PDA passes the program's access reader.
/// </summary>
[RegisterComponent, Access(typeof(FinesCartridgeSystem))]
public sealed partial class FinesCartridgeComponent : Component
{
    /// <summary>
    /// Ticket printed for each issued fine, put into the issuer's hands.
    /// </summary>
    [DataField]
    public EntProtoId TicketPrototype = "FineTicket";

    /// <summary>
    /// Played by the PDA when it prints a ticket.
    /// </summary>
    [DataField]
    public SoundSpecifier PrintSound = new SoundPathSpecifier("/Audio/Machines/short_print_and_rip.ogg");

    /// <summary>
    /// Account number last looked up for a fine.
    /// </summary>
    [ViewVariables]
    public int? LookupNumber;

    /// <summary>
    /// Why the last action failed, shown in the program until the next action.
    /// </summary>
    [ViewVariables]
    public LocId? Error;
}
