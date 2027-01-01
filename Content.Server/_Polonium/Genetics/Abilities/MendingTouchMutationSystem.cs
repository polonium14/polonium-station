using Content.Shared.Administration.Logs;
using Content.Shared.Damage.Systems;
using Content.Shared.Damage;
using Content.Shared.Database;
using Content.Shared.IdentityManagement;
using Content.Shared.Mobs.Systems;
using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Popups;
using Robust.Server.Audio;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class MendingTouchMutationSystem : EntitySystem
{
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private DamageableSystem _damage = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private MobStateSystem _mob = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    [SubscribeLocalEvent]
    private void OnAction(Entity<MendingTouchMutationComponent> ent, ref MutationEntityActionEvent args)
    {
        var user = args.Performer;
        var target = args.Target;
        if (args.Handled || user == target)
            return;

        var identity = Identity.Entity(target, EntityManager);
        if (_mob.IsDead(target))
        {
            _popup.PopupEntity(Loc.GetString("mutation-mending-touch-dead", ("target", identity)), user, user);
            return;
        }

        var healed = _damage.HealDistributed(target, -ent.Comp.Amount, origin: user);
        if (healed.Empty)
        {
            _popup.PopupEntity(Loc.GetString("mutation-mending-touch-healthy", ("target", identity)), user, user);
            return;
        }

        args.Handled = true;
        _damage.ChangeDamage(user, -healed * ent.Comp.TakenPart, ignoreResistances: true, origin: user);
        _audio.PlayPvs(ent.Comp.Sound, target);
        _adminLog.Add(LogType.Healed, LogImpact.Low, $"{user:user} healed {target:target} using mending touch");
        var you = Loc.GetString("mutation-mending-touch-you", ("target", identity));
        var others = Loc.GetString("mutation-mending-touch-others", ("user", Identity.Entity(user, EntityManager)), ("target", identity));
        _popup.PopupEntity(you, others, target, user);
    }
}
