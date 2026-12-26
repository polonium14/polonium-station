using Content.Shared.Actions.Events;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Pointing;
using Robust.Shared.Containers;

namespace Content.Shared._Polonium.Meme;

public abstract partial class SharedMemeSystem : EntitySystem
{
    /// <summary>
    /// Longest text that can be written beforehand for someone to mishear.
    /// </summary>
    public const int DraftLength = 100;

    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MemeComponent, AccessibleOverrideEvent>(OnAccessibleOverride);
        SubscribeLocalEvent<MemeComponent, InteractionAttemptEvent>(OnInteractionAttempt);
        SubscribeLocalEvent<MemeComponent, InRangeOverrideEvent>(OnRangeOverride);
        SubscribeLocalEvent<MemeComponent, PointAttemptEvent>(OnPointAttempt);
        SubscribeLocalEvent<MemeActionComponent, ActionAttemptEvent>(OnActionAttempt);
    }

    /// <summary>
    /// A thought can't touch anything. What its clicks on people do is up to the server.
    /// </summary>
    private void OnInteractionAttempt(Entity<MemeComponent> ent, ref InteractionAttemptEvent args)
    {
        args.Cancelled = true;
    }

    private void OnRangeOverride(Entity<MemeComponent> ent, ref InRangeOverrideEvent args)
    {
        if (ent.Comp.Host != null)
            return;

        args.Handled = true;
        args.InRange = _transform.InRange(ent.Owner, args.Target, ent.Comp.PickRange);
    }

    private void OnPointAttempt(Entity<MemeComponent> ent, ref PointAttemptEvent args)
    {
        args.Cancel();
    }

    private void OnAccessibleOverride(Entity<MemeComponent> ent, ref AccessibleOverrideEvent args)
    {
        if (args.User != ent.Owner
            || args.Handled && args.Accessible
            || ent.Comp.Host is not { } host)
            return;

        args.Handled = true;
        args.Accessible = args.Target == host || _container.IsInSameOrParentContainer(host, args.Target);
    }

    private void OnActionAttempt(Entity<MemeActionComponent> ent, ref ActionAttemptEvent args)
    {
        if (args.Cancelled || !TryComp<MemeComponent>(args.User, out var meme))
            return;

        string? reason = null;
        if (meme.Host == null)
            reason = Loc.GetString("meme-needs-host");
        else if (meme.Trapped)
            reason = Loc.GetString("meme-trapped");
        else if (meme.Silenced && !ent.Comp.WorksSilenced)
            reason = Loc.GetString("meme-silenced");
        else if (ent.Comp.NeedsDeepTrace && meme.HostDepth != MemeDepth.Deep)
            reason = Loc.GetString("meme-needs-deep-trace");
        else if (meme.Attention < ent.Comp.Cost)
            reason = Loc.GetString("meme-needs-attention", ("amount", ent.Comp.Cost));

        if (reason == null)
            return;

        args.Cancelled = true;
        args.Reason = reason;
    }

    public static LocId DepthName(MemeDepth depth)
    {
        return depth switch
        {
            MemeDepth.Light => "meme-depth-light",
            MemeDepth.Deep => "meme-depth-deep",
            _ => "meme-depth-none",
        };
    }
}
