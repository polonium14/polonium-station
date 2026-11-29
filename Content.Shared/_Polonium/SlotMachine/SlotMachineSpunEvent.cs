namespace Content.Shared._Polonium.SlotMachine;

/// <summary>
/// Raised on a slot machine on the server when a spin ends, so the economy can count what was gambled.
/// </summary>
/// <param name="Stake">Spesos the spin took.</param>
/// <param name="Payout">Spesos the machine paid out in cash, 0 when nothing was won.</param>
[ByRefEvent]
public readonly record struct SlotMachineSpunEvent(int Stake, int Payout);
