using Content.Shared.DoAfter;
using Robust.Shared.Map;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Xenobiology.Crossbreeds;

/// <summary>
/// Someone has finished pressing a crossbreed against something.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class SlimeCrossDoAfterEvent : SimpleDoAfterEvent;

/// <summary>
/// Someone has finished setting something up on the floor.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class SlimeDeployDoAfterEvent : DoAfterEvent
{
    public NetCoordinates Location;

    public SlimeDeployDoAfterEvent(NetCoordinates location)
    {
        Location = location;
    }

    public override DoAfterEvent Clone()
    {
        return this;
    }
}

[Serializable, NetSerializable]
public enum SlimeCompressorVisuals : byte
{
    Running,
}
