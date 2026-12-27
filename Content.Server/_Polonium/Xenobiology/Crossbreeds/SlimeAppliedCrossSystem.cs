using Content.Shared._Polonium.Xenobiology;
using Content.Shared._Polonium.Xenobiology.Crossbreeds;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.EntityEffects;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Xenobiology.Crossbreeds;

/// <summary>
/// Crossbreeds that change a creature: the regenerative and the transformative ones.
/// </summary>
public sealed partial class SlimeAppliedCrossSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedEntityEffectsSystem _effects = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private XenoSlimeTraitSystem _trait = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SlimeAppliedCrossComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<SlimeAppliedCrossComponent, SlimeCrossDoAfterEvent>(OnDoAfter);
        SubscribeLocalEvent<SlimeTransformativeComponent, AfterInteractEvent>(OnTransform);
    }

    private void OnAfterInteract(Entity<SlimeAppliedCrossComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target || !HasComp<MobStateComponent>(target))
            return;

        args.Handled = true;
        if (_mobState.IsDead(target))
        {
            _popup.PopupEntity(Loc.GetString("slime-potion-dead"), target, args.User);
            return;
        }

        var doAfter = new DoAfterArgs(EntityManager, args.User, ent.Comp.Delay, new SlimeCrossDoAfterEvent(), ent, target, ent)
        {
            BreakOnDamage = true,
            BreakOnMove = true,
            NeedHand = true,
        };
        if (_doAfter.TryStartDoAfter(doAfter) && target != args.User)
            _popup.PopupEntity(Loc.GetString("slime-regenerative-start", ("user", args.User), ("cross", ent.Owner)), target, target);
    }

    private void OnDoAfter(Entity<SlimeAppliedCrossComponent> ent, ref SlimeCrossDoAfterEvent args)
    {
        if (args.Handled
            || args.Cancelled
            || args.Target is not { } target
            || TerminatingOrDeleted(target)
            || _mobState.IsDead(target))
        {
            return;
        }

        args.Handled = true;
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(args.User):user} used {ToPrettyString(ent):tool} on {ToPrettyString(target):target}");
        _audio.PlayPvs(ent.Comp.Sound, target);
        _effects.ApplyEffects(target, ent.Comp.Effects, 1f, args.User);
        _effects.ApplyEffects(target, ent.Comp.BreedEffects, 1f, args.User);
        _effects.ApplyEffects(args.User, ent.Comp.UserEffects, 1f, args.User);
        QueueDel(ent);
    }

    private void OnTransform(Entity<SlimeTransformativeComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        if (!TryComp<XenoSlimeComponent>(target, out var slime))
            return;

        args.Handled = true;
        if (_mobState.IsDead(target))
        {
            _popup.PopupEntity(Loc.GetString("slime-potion-dead"), target, args.User);
            return;
        }

        if (ent.Comp.Trait is { } trait && !_trait.SetTrait((target, slime), _prototype.Index(trait)))
        {
            _popup.PopupEntity(Loc.GetString("slime-transformative-taken"), target, args.User);
            return;
        }

        _effects.ApplyEffects(target, ent.Comp.Effects, 1f, args.User);
        _popup.PopupEntity(Loc.GetString("slime-transformative-applied", ("slime", target)), target, args.User);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(args.User):user} used {ToPrettyString(ent):tool} on {ToPrettyString(target):target}");
        QueueDel(ent);
    }
}
