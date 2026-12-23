using Content.Shared.DeviceLinking.Components;

namespace Content.Shared.DeviceLinking.Systems;

public sealed partial class DeviceLinkSystem
{
    /// <summary>
    /// Map loading clears the change ticks of every entity right after it starts. A source that started before its sink
    /// has already added itself to the sink, so without this clients never receive that list.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnSinkMapInit(Entity<DeviceLinkSinkComponent> sink, ref MapInitEvent args)
    {
        if (sink.Comp.LinkedSources.Count > 0)
            DirtyField(sink, sink.Comp, nameof(DeviceLinkSinkComponent.LinkedSources));
    }
}
