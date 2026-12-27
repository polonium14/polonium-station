using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Timing.Systems;

namespace Content.Server._Polonium.Xenobiology.Crossbreeds;

public sealed partial class SlimeTwinSystem : EntitySystem
{
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private UseDelaySystem _useDelay = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SlimeTwinComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<SlimeTwinComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<SlimeTwinComponent, InteractHandEvent>(OnInteractHand);
        SubscribeLocalEvent<SlimeTwinComponent, ExaminedEvent>(OnExamined);
    }

    private void OnMapInit(Entity<SlimeTwinComponent> ent, ref MapInitEvent args)
    {
        var map = Transform(ent).MapID;
        var query = EntityQueryEnumerator<SlimeTwinComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var twin, out var xform))
        {
            if (uid == ent.Owner
                || twin.Twin != null
                || xform.MapID != map
                || TerminatingOrDeleted(uid)
                || Prototype(uid)?.ID != Prototype(ent)?.ID)
            {
                continue;
            }

            twin.Twin = ent;
            ent.Comp.Twin = uid;
            return;
        }
    }

    private void OnShutdown(Entity<SlimeTwinComponent> ent, ref ComponentShutdown args)
    {
        if (TryComp<SlimeTwinComponent>(ent.Comp.Twin, out var twin))
            twin.Twin = null;
    }

    private void OnExamined(Entity<SlimeTwinComponent> ent, ref ExaminedEvent args)
    {
        if (args.IsInDetailsRange)
            args.PushMarkup(Loc.GetString(ent.Comp.Twin == null ? "slime-twin-examine-alone" : "slime-twin-examine-linked"));
    }

    private void OnInteractHand(Entity<SlimeTwinComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        if (ent.Comp.Twin is not { } twin || Transform(twin).MapID != Transform(ent).MapID)
        {
            _popup.PopupEntity(Loc.GetString("slime-twin-examine-alone"), ent, args.User);
            return;
        }

        if (!_useDelay.TryResetDelay(ent.Owner, true))
            return;

        // Both ends rest, or two people could swap places without end.
        _useDelay.TryResetDelay(twin);
        Spawn(ent.Comp.Effect, Transform(args.User).Coordinates);
        _transform.DropNextTo(args.User, twin);
        Spawn(ent.Comp.Effect, Transform(args.User).Coordinates);
        _adminLog.Add(LogType.Teleport, LogImpact.Low, $"{ToPrettyString(args.User):user} went through {ToPrettyString(ent):entity} to {Transform(twin).Coordinates:coordinates}");
    }
}
