using Content.Shared.Containers.ItemSlots;
using Robust.Shared.GameStates;

namespace Content.Shared._Polonium.PdaApps;

/// <summary>
/// Lets a PDA hold a <see cref="PdaMemoryCardComponent"/>.
/// </summary>
[RegisterComponent, NetworkedComponent, Access(typeof(PdaMemorySystem))]
public sealed partial class PdaMemorySlotComponent : Component
{
    public const string SlotId = "PDA-memory";

    [DataField]
    public ItemSlot Slot = new();
}
