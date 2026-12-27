using Content.Shared._Polonium.Voidwalker.Components;
using Content.Shared.GameTicking;
using Content.Shared.GameTicking.Rules;
using Content.Shared.Mobs.Systems;

namespace Content.Server._Polonium.Voidwalker;

/// <summary>
/// Tells at the end of the round how many people the voidwalker has left its mark on.
/// </summary>
[RegisterComponent, Access(typeof(VoidwalkerRuleSystem))]
public sealed partial class VoidwalkerRuleComponent : Component;

public sealed partial class VoidwalkerRuleSystem : GameRuleSystem<VoidwalkerRuleComponent>
{
    [Dependency] private MobStateSystem _mobState = default!;

    protected override void AppendRoundEndText(Entity<VoidwalkerRuleComponent> rule, ref RoundEndTextAppendEvent args)
    {
        base.AppendRoundEndText(rule, ref args);

        var enlightened = 0;
        var query = EntityQueryEnumerator<VoidedComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            if (_mobState.IsAlive(uid))
                enlightened++;
        }

        args.AddLine(Loc.GetString("voidwalker-round-end-enlightened", ("count", enlightened)));
    }
}
