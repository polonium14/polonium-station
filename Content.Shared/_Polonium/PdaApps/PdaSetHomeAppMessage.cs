using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.PdaApps;

/// <summary>
/// Sent by the client to put an installed program on the PDA's home screen or take it off.
/// </summary>
[Serializable, NetSerializable]
public sealed class PdaSetHomeAppMessage(NetEntity program, bool onHome) : BoundUserInterfaceMessage
{
    public readonly NetEntity Program = program;
    public readonly bool OnHome = onHome;
}
