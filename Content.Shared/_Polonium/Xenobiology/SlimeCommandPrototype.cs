using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Xenobiology;

public enum SlimeCommandType : byte
{
    /// <summary>
    /// Not an order. A slime only listens to sentences that call it.
    /// </summary>
    Address,
    Greet,
    Follow,
    Stop,
    Attack,
}

/// <summary>
/// Words that a friendly slime understands as an order.
/// </summary>
[Prototype]
public sealed partial class SlimeCommandPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public SlimeCommandType Command;

    /// <summary>
    /// Whole words in lower case, in every language spoken on the server.
    /// </summary>
    [DataField(required: true)]
    public HashSet<string> Words = new();
}
