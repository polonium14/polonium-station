using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Atmos.GasFilter;

/// <summary>
/// What a gas filter does with the gas that does not fit into one of its outputs.
/// </summary>
[Serializable, NetSerializable]
public enum GasFilterOverflowMode : byte
{
    /// <summary>
    /// The other output keeps working, which can change the gas ratios at the inlet.
    /// </summary>
    PassOthers,

    /// <summary>
    /// Both outputs stop together, so the gas ratios at the inlet stay the same.
    /// </summary>
    StopAll,
}

[Serializable, NetSerializable]
public sealed class GasFilterChangeOverflowModeMessage(GasFilterOverflowMode mode) : BoundUserInterfaceMessage
{
    public readonly GasFilterOverflowMode Mode = mode;
}
