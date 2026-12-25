using Content.Shared.Shuttles.BUIStates;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Abductors;

/// <summary>
/// The console of the ship's drive: hides the ship from radars and jumps it to another spot near the station,
/// for abductors only.
/// </summary>
[RegisterComponent]
public sealed partial class AbductorDriveConsoleComponent : Component;

[Serializable, NetSerializable]
public enum AbductorDriveUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class AbductorDriveBuiState(
    float charge,
    float maxCharge,
    float income,
    float drain,
    bool cloaked,
    bool inFlight,
    float jumpCost,
    int jumpCooldown,
    int credits,
    float chargePerCredit,
    bool resonanceOpen,
    float resonanceCost,
    int resonanceRemaining,
    NavInterfaceState? nav) : BoundUserInterfaceState
{
    /// <summary>
    /// What the radar of the console shows. Sent when the window opens, null in the updates after that.
    /// </summary>
    public readonly NavInterfaceState? Nav = nav;

    public readonly float Charge = charge;
    public readonly float MaxCharge = maxCharge;

    /// <summary>
    /// Charge per minute the gland carriers bring in.
    /// </summary>
    public readonly float Income = income;

    /// <summary>
    /// Charge per minute the cloak takes while it is on.
    /// </summary>
    public readonly float Drain = drain;

    public readonly bool Cloaked = cloaked;
    public readonly bool InFlight = inFlight;
    public readonly float JumpCost = jumpCost;

    /// <summary>
    /// Seconds until the drive can jump again.
    /// </summary>
    public readonly int JumpCooldown = jumpCooldown;

    public readonly int Credits = credits;
    public readonly float ChargePerCredit = chargePerCredit;

    /// <summary>
    /// Whether the Curator has asked for the resonance and has not got it yet.
    /// </summary>
    public readonly bool ResonanceOpen = resonanceOpen;

    public readonly float ResonanceCost = resonanceCost;

    /// <summary>
    /// Seconds until the running resonance ends. Zero while there is none.
    /// </summary>
    public readonly int ResonanceRemaining = resonanceRemaining;
}

[Serializable, NetSerializable]
public sealed class AbductorDriveToggleCloakMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class AbductorDriveJumpMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class AbductorDriveBurnCreditMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class AbductorDriveResonanceMessage : BoundUserInterfaceMessage;
