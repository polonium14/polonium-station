using System.Text;
using Content.Client._Polonium.Alerts;
using Content.Shared._Polonium.Meme;
using Content.Shared.Actions;
using Robust.Client.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client._Polonium.Meme;

public sealed partial class MemeSystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private SharedActionsSystem _actions = default!;

    private static readonly EntProtoId RootAction = "ActionMemeRoot";
    private static readonly EntProtoId HealAction = "ActionMemeHeal";
    private static readonly EntProtoId PainlessAction = "ActionMemePainless";

    /// <summary>
    /// What raises the trace in the current host, how much and whether it can be done now.
    /// </summary>
    private void OnAlertTooltip(ref AlertTooltipEvent args)
    {
        if (_player.LocalEntity is not { } uid
            || !TryComp<MemeComponent>(uid, out var comp)
            || args.Alert != comp.TraceAlert
            || comp.Host == null)
            return;

        var text = new StringBuilder(args.Description);
        text.Append("\n\n");
        text.Append(Loc.GetString("meme-trace-total", ("total", (int) comp.HostGrowth), ("max", (int) comp.DeepThreshold)));

        if (comp.HostDepth != MemeDepth.Deep)
        {
            text.Append('\n');
            text.Append(Loc.GetString("meme-trace-reply", ("amount", (int) comp.ReplyGrowth), ("ready", Ready(comp.HostNextReply))));
            text.Append('\n');
            text.Append(Loc.GetString("meme-trace-gift",
                ("amount", (int) comp.GiftGrowth),
                ("cheap", (int) Cost(PainlessAction)),
                ("dear", (int) Cost(HealAction)),
                ("ready", Ready(comp.HostNextGift))));
            text.Append('\n');
            text.Append(Loc.GetString("meme-trace-root",
                ("amount", (int) comp.RootGrowth),
                ("cost", (int) Cost(RootAction)),
                ("ready", Ready(CooldownEnd(uid, RootAction)))));
        }

        args.Description = text.ToString();
    }

    private string Ready(TimeSpan at)
    {
        var left = at - _timing.CurTime;
        return left <= TimeSpan.Zero
            ? Loc.GetString("meme-trace-ready")
            : Loc.GetString("meme-trace-wait", ("seconds", Math.Ceiling(left.TotalSeconds)));
    }

    private float Cost(EntProtoId action)
    {
        return _prototype.Index(action).TryComp<MemeActionComponent>(out var comp, EntityManager.ComponentFactory) ? comp.Cost : 0f;
    }

    private TimeSpan CooldownEnd(EntityUid uid, EntProtoId id)
    {
        foreach (var action in _actions.GetActions(uid))
        {
            if (MetaData(action).EntityPrototype?.ID == id.Id)
                return action.Comp.Cooldown?.End ?? TimeSpan.Zero;
        }

        return TimeSpan.Zero;
    }
}
