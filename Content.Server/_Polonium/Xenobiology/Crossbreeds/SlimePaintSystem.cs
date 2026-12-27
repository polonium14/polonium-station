using Content.Shared._Polonium.Xenobiology.Crossbreeds;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Xenobiology.Crossbreeds;

/// <summary>
/// Puts slime paint on things and takes it off.
/// </summary>
public sealed partial class SlimePaintSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<SlimeTintComponent>();
        while (query.MoveNext(out var uid, out var tint))
        {
            if (tint.EndsAt is { } end && _timing.CurTime >= end)
                RemCompDeferred(uid, tint);
        }
    }

    /// <param name="duration">How long the paint lasts. It stays for good without it.</param>
    public void Paint(EntityUid uid, Color color, TimeSpan? duration = null)
    {
        var tint = EnsureComp<SlimeTintComponent>(uid);
        tint.Color = color;
        tint.EndsAt = _timing.CurTime + duration;
        Dirty(uid, tint);
    }

    public void Clean(EntityUid uid)
    {
        RemComp<SlimeTintComponent>(uid);
    }
}
