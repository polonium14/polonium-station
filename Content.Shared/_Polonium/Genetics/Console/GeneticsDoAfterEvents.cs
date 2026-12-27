// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Genetics.Console;

[Serializable, NetSerializable]
public sealed partial class ScanDoAfterEvent : DoAfterEvent
{
    public NetEntity Mob;

    public ScanDoAfterEvent(NetEntity mob)
    {
        Mob = mob;
    }

    public override DoAfterEvent Clone()
        => new ScanDoAfterEvent(Mob);
}

[Serializable, NetSerializable]
public sealed partial class SequenceDoAfterEvent : DoAfterEvent
{
    public NetEntity Mob;
    public uint Index;

    public SequenceDoAfterEvent(NetEntity mob, uint index)
    {
        Mob = mob;
        Index = index;
    }

    public override DoAfterEvent Clone()
        => new SequenceDoAfterEvent(Mob, Index);
}

[Serializable, NetSerializable]
public sealed partial class CombineDoAfterEvent : DoAfterEvent
{
    public NetEntity Mob;
    public uint Index;

    public CombineDoAfterEvent(NetEntity mob, uint index)
    {
        Mob = mob;
        Index = index;
    }

    public override DoAfterEvent Clone()
        => new CombineDoAfterEvent(Mob, Index);
}

[Serializable, NetSerializable]
public sealed partial class ApplyEnzymesDoAfterEvent : DoAfterEvent
{
    public NetEntity Mob;

    public ApplyEnzymesDoAfterEvent(NetEntity mob)
    {
        Mob = mob;
    }

    public override DoAfterEvent Clone()
        => new ApplyEnzymesDoAfterEvent(Mob);
}

[Serializable, NetSerializable]
public sealed partial class LinkDoAfterEvent : SimpleDoAfterEvent;
