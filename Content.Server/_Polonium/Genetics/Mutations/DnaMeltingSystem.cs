using Content.Server.Polymorph.Systems;
using Content.Shared.Administration.Logs;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.Gibbing;
using Content.Shared.IdentityManagement;
using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew.Components;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stunnable;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Genetics.Mutations;

public sealed partial class DnaMeltingSystem : EntitySystem
{
    [Dependency] private DamageableSystem _damage = default!;
    [Dependency] private GibbingSystem _gibbing = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private MutationSystem _mutation = default!;
    [Dependency] private PolymorphSystem _polymorph = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStunSystem _stun = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<DnaMeltingStatusEffectComponent, StatusEffectComponent>();
        while (query.MoveNext(out _, out var comp, out var effect))
        {
            if (now < comp.NextWarning || effect.AppliedTo is not { } target || effect.EndEffectTime is not { } end)
                continue;

            comp.NextWarning = now + comp.WarningInterval;
            var seconds = (int) Math.Max(0, (end - now).TotalSeconds);
            _popup.PopupEntity(Loc.GetString("mutation-dna-melting-warning", ("seconds", seconds)), target, target, PopupType.LargeCaution);
        }
    }

    [SubscribeLocalEvent]
    private void OnRemoved(Entity<DnaMeltingStatusEffectComponent> ent, ref StatusEffectRemovedEvent args)
    {
        // it's also removed when the instability goes down or the mob is deleted
        var target = args.Target;
        if (TerminatingOrDeleted(target) || !TryComp<MutatableComponent>(target, out var mutatable) || !MutationSystem.IsUnstable(mutatable))
            return;

        var body = new Entity<MutatableComponent>(target, mutatable);
        _mutation.ClearMutations(body.AsNullable());
        _mutation.Scramble(body);

        var others = Loc.GetString("mutation-dna-melted-others", ("target", Identity.Entity(target, EntityManager)));
        _popup.PopupEntity(Loc.GetString("mutation-dna-melted-you"), others, target, target, PopupType.LargeCaution);

        if (_random.Prob(ent.Comp.PolymorphChance))
        {
            var polymorph = _random.Pick(ent.Comp.Polymorphs);
            _adminLog.Add(LogType.Genetics, LogImpact.High, $"The DNA of {target:target} melted and turned them into {polymorph}");
            _polymorph.PolymorphEntity(target, polymorph);
        }
        else if (_random.Prob(ent.Comp.GibChance))
        {
            _adminLog.Add(LogType.Genetics, LogImpact.High, $"The DNA of {target:target} melted and gibbed them");
            _gibbing.Gib(target);
        }
        else
        {
            _adminLog.Add(LogType.Genetics, LogImpact.High, $"The DNA of {target:target} melted and damaged them");
            _stun.TryUpdateParalyzeDuration(target, ent.Comp.Paralysis);
            _damage.ChangeDamage(target, ent.Comp.Damage, ignoreResistances: true);
        }
    }
}
