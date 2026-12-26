using System.Numerics;
using Content.Shared._Polonium.Horror;
using Content.Shared._Polonium.Horror.Components;
using Content.Shared.Actions.Components;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Polymorph;
using Content.Shared.Popups;
using Robust.Shared.Map;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;

namespace Content.Server._Polonium.Horror;

/// <summary>
/// Self-defence of a horror: it jumps on a face, holds on for a while and gets away.
/// </summary>
public sealed partial class EldritchHorrorSystem
{
    [Dependency] private HorrorFaceSystem _face = default!;
    [Dependency] private PullingSystem _pulling = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;

    private void InitializeFace()
    {
        SubscribeLocalEvent<EldritchHorrorComponent, HorrorFaceLeapActionEvent>(OnFaceLeap);
        SubscribeLocalEvent<EldritchHorrorComponent, HorrorLetGoActionEvent>(OnLetGo);
        SubscribeLocalEvent<EldritchHorrorComponent, InteractHandEvent>(OnInteractHand);
        SubscribeLocalEvent<EldritchHorrorComponent, HorrorTearOffDoAfterEvent>(OnTearOff);
        SubscribeLocalEvent<HorrorFaceComponent, EntityTerminatingEvent>(OnFaceTerminating);
        SubscribeLocalEvent<HorrorFaceComponent, PolymorphedEvent>(OnFacePolymorphed);
    }

    private void OnFaceLeap(Entity<EldritchHorrorComponent> ent, ref HorrorFaceLeapActionEvent args)
    {
        if (args.Handled || ent.Comp.Host != null || ent.Comp.Face != null)
            return;

        if (GetFaceObstacle(ent, args.Target) is { } obstacle)
        {
            Warn(ent, obstacle);
            return;
        }

        args.Handled = true;
        ent.Comp.LeapTarget = null;
        if (LeapAt(ent, args.Target))
            ent.Comp.FaceTarget = args.Target;
        else
            Latch(ent, args.Target);
    }

    private LocId? GetFaceObstacle(EntityUid horror, EntityUid target)
    {
        if (_container.IsEntityInContainer(horror))
            return "horror-leap-blocked";

        if (!HasComp<MobStateComponent>(target) || HasComp<EldritchHorrorComponent>(target) || _mobState.IsDead(target) || !HasBrainInHead(target))
            return "horror-face-invalid";

        return CompOrNull<HorrorFaceComponent>(target)?.Horror != null ? "horror-face-taken" : null;
    }

    public void Latch(Entity<EldritchHorrorComponent> ent, EntityUid target)
    {
        var sealedHelmet = HasSealedHelmet(target);
        SetHiding(ent, false);
        if (TryComp<PullableComponent>(ent, out var pullable))
            _pulling.TryStopPull(ent, pullable);

        _physics.ResetDynamics(ent, Comp<PhysicsComponent>(ent));
        _physics.SetCanCollide(ent, false);
        _transform.SetCoordinates(ent, new EntityCoordinates(target, Vector2.Zero));

        ent.Comp.FaceEnd = _timing.CurTime + ent.Comp.FaceTime;
        _face.SetFace(ent, target);
        _face.Cover(target, ent, !sealedHelmet);
        RefreshActions(ent);

        _audio.PlayPvs(ent.Comp.BurrowSound, ent);
        _popup.PopupEntity(Loc.GetString(sealedHelmet ? "horror-face-helmet" : "horror-face-start", ("horror", ent.Owner)), target, target, PopupType.LargeCaution);
        _popup.PopupEntity(Loc.GetString("horror-face-start-others", ("horror", ent.Owner), ("target", Identified(target))), target, Filter.PvsExcept(target), true, PopupType.MediumCaution);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(ent):horror} jumped on the face of {ToPrettyString(target):target}");
    }

    private void OnLetGo(Entity<EldritchHorrorComponent> ent, ref HorrorLetGoActionEvent args)
    {
        if (args.Handled || ent.Comp.Face == null)
            return;

        args.Handled = true;
        LetGo(ent);
    }

    private void LetGo(Entity<EldritchHorrorComponent> ent, EntityUid? place = null)
    {
        if (ent.Comp.Face is not { } person)
            return;

        _face.SetFace(ent, null);
        if (!TerminatingOrDeleted(ent))
        {
            _transform.DropNextTo(ent.Owner, place ?? person);
            _physics.SetCanCollide(ent, true);
            if (!_container.IsEntityInContainer(ent))
                Toss(ent, _transform.GetWorldRotation(person) + Angle.FromDegrees(180));

            RefreshActions(ent);
            RestFromLeap(ent);
        }

        if (TerminatingOrDeleted(person) || !TryComp<HorrorFaceComponent>(person, out var face))
            return;

        _face.Uncover((person, face), ent.Comp.FaceBlur, ent.Comp.FaceBlurTime);
    }

    /// <summary>
    /// Counts the cooldown from here, or it would run out on the face and the horror could blind someone without a break.
    /// </summary>
    private void RestFromLeap(Entity<EldritchHorrorComponent> ent)
    {
        foreach (var action in ent.Comp.ActionEntities)
        {
            if (CompOrNull<EntityTargetActionComponent>(action)?.Event is HorrorFaceLeapActionEvent)
                _actions.StartUseDelay(action);
        }
    }

    private void UpdateFace(Entity<EldritchHorrorComponent> ent, TimeSpan now)
    {
        if (ent.Comp.Face is { } person && (now >= ent.Comp.FaceEnd || _mobState.IsDead(person) || _container.IsEntityInContainer(person)))
            LetGo(ent);
    }

    private void UpdateBlur(TimeSpan now)
    {
        var query = EntityQueryEnumerator<HorrorFaceComponent>();
        while (query.MoveNext(out var uid, out var face))
        {
            if (face.Horror == null && now >= face.BlurEnd)
                _face.Clear((uid, face));
        }
    }

    private void OnInteractHand(Entity<EldritchHorrorComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled || ent.Comp.Face is not { } person)
            return;

        args.Handled = true;
        if (args.User == person)
        {
            _popup.PopupEntity(Loc.GetString("horror-face-stuck", ("horror", ent.Owner)), person, person, PopupType.SmallCaution);
            return;
        }

        var doAfter = new DoAfterArgs(EntityManager, args.User, ent.Comp.TearOffTime, new HorrorTearOffDoAfterEvent(), ent, ent)
        {
            BreakOnDamage = true,
            NeedHand = true,
        };

        if (_doAfter.TryStartDoAfter(doAfter))
            _popup.PopupEntity(Loc.GetString("horror-face-tear", ("user", Identified(args.User)), ("target", Identified(person))), ent, PopupType.Medium);
    }

    private void OnTearOff(Entity<EldritchHorrorComponent> ent, ref HorrorTearOffDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || ent.Comp.Face is not { } person)
            return;

        args.Handled = true;
        LetGo(ent);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(args.User):user} tore {ToPrettyString(ent):horror} off the face of {ToPrettyString(person):target}");
    }

    private void OnFaceTerminating(Entity<HorrorFaceComponent> ent, ref EntityTerminatingEvent args)
    {
        if (TryComp<EldritchHorrorComponent>(ent.Comp.Horror, out var horror))
            LetGo((ent.Comp.Horror.Value, horror));
    }

    private void OnFacePolymorphed(Entity<HorrorFaceComponent> ent, ref PolymorphedEvent args)
    {
        if (TryComp<EldritchHorrorComponent>(ent.Comp.Horror, out var horror))
            LetGo((ent.Comp.Horror.Value, horror), args.NewEntity);
    }
}
