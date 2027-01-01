using Content.Shared._Polonium.Forensics;
using Content.Shared.Actions;
using Content.Shared.Examine;
using Content.Shared.Fluids.Components;
using Content.Shared.Forensics.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Item;
using Content.Shared.Mind;
using Content.Shared.Overlays;
using Content.Shared.Popups;
using Content.Shared.Roles;
using Content.Shared.Roles.Jobs;
using Content.Shared.Verbs;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Forensics;

/// <summary>
/// The detective's hat: noir vision and candy.
/// </summary>
public sealed partial class NoirVisionSystem : EntitySystem
{
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private LatentBloodSystem _latent = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedJobSystem _jobs = default!;
    [Dependency] private SharedMindSystem _minds = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);

    private readonly HashSet<EntityUid> _nearby = [];

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<DetectiveHatComponent, GetItemActionsEvent>(OnGetActions);
        SubscribeLocalEvent<DetectiveHatComponent, ToggleNoirVisionEvent>(OnToggle);
        SubscribeLocalEvent<DetectiveHatComponent, GotUnequippedEvent>(OnUnequipped);
        SubscribeLocalEvent<DetectiveHatComponent, GetVerbsEvent<AlternativeVerb>>(OnGetVerbs);
        SubscribeLocalEvent<NoirVisionComponent, TookALookEvent>(OnTookALook);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<NoirVisionComponent>();
        while (query.MoveNext(out var uid, out var vision))
        {
            if (vision.NextUpdate > _timing.CurTime)
                continue;

            vision.NextUpdate = _timing.CurTime + UpdateInterval;
            var evidence = FindEvidence(uid, vision);
            if (evidence.SetEquals(vision.Evidence))
                continue;

            vision.Evidence = evidence;
            Dirty(uid, vision);
        }
    }

    private HashSet<NetEntity> FindEvidence(EntityUid viewer, NoirVisionComponent vision)
    {
        var evidence = new HashSet<NetEntity>();
        if (!TryComp<DetectiveHatComponent>(vision.Hat, out var hat))
            return evidence;

        _nearby.Clear();
        _lookup.GetEntitiesInRange(Transform(viewer).Coordinates, hat.Range, _nearby, LookupFlags.Uncontained);
        foreach (var uid in _nearby)
        {
            if (IsEvidence(uid) && _examine.InRangeUnOccluded(viewer, uid, hat.Range))
                evidence.Add(GetNetEntity(uid));
        }

        return evidence;
    }

    private bool IsEvidence(EntityUid uid)
    {
        if (HasComp<PuddleComponent>(uid))
            return _latent.GetPuddleBlood(uid, out _).Count > 0;

        if (!HasComp<ItemComponent>(uid))
            return false;

        return HasComp<BallisticTraceComponent>(uid)
               || TryComp<ForensicsComponent>(uid, out var traces)
               && (traces.Fingerprints.Count > 0 || traces.DNAs.Count > 0 || traces.Fibers.Count > 0);
    }

    private void OnGetActions(Entity<DetectiveHatComponent> ent, ref GetItemActionsEvent args)
    {
        // The job is checked on use: at round start the hat is put on before the mind enters the body.
        if (args.SlotFlags == SlotFlags.HEAD)
            args.AddAction(ref ent.Comp.ActionEntity, ent.Comp.Action);
    }

    private bool HasJob(EntityUid user, ProtoId<JobPrototype> job)
    {
        return _minds.TryGetMind(user, out var mind, out _)
               && _jobs.MindTryGetJobId(mind, out var current)
               && current == job;
    }

    private void OnToggle(Entity<DetectiveHatComponent> ent, ref ToggleNoirVisionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        if (HasComp<NoirVisionComponent>(args.Performer))
        {
            StopVision(args.Performer);
            _popup.PopupEntity(Loc.GetString("noir-vision-off"), args.Performer, args.Performer);
            return;
        }

        if (!HasJob(args.Performer, ent.Comp.Job))
        {
            _popup.PopupEntity(Loc.GetString("noir-vision-not-detective"), args.Performer, args.Performer);
            return;
        }

        AddComp<NoirVisionComponent>(args.Performer).Hat = ent;
        EnsureComp<NoirOverlayComponent>(args.Performer);
        _popup.PopupEntity(Loc.GetString("noir-vision-on"), args.Performer, args.Performer);
    }

    private void OnUnequipped(Entity<DetectiveHatComponent> ent, ref GotUnequippedEvent args)
    {
        if (CompOrNull<NoirVisionComponent>(args.EquipTarget)?.Hat == ent.Owner)
            StopVision(args.EquipTarget);
    }

    private void StopVision(EntityUid viewer)
    {
        RemComp<NoirVisionComponent>(viewer);
        RemComp<NoirOverlayComponent>(viewer);
    }

    private void OnTookALook(Entity<NoirVisionComponent> ent, ref TookALookEvent args)
    {
        if (ent.Comp.Evidence.Contains(GetNetEntity(args.Target)) && TryComp<DetectiveHatComponent>(ent.Comp.Hat, out var hat))
            _audio.PlayEntity(hat.ClueSound, ent, ent);
    }

    private void OnGetVerbs(Entity<DetectiveHatComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands == null)
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("detective-hat-candy-verb"),
            Act = () => TakeCandy(ent, user),
        });
    }

    private void TakeCandy(Entity<DetectiveHatComponent> ent, EntityUid user)
    {
        if (ent.Comp.NextCandy > _timing.CurTime)
        {
            _popup.PopupEntity(Loc.GetString("detective-hat-candy-cooldown"), ent, user);
            return;
        }

        ent.Comp.NextCandy = _timing.CurTime + ent.Comp.CandyCooldown;
        _hands.PickupOrDrop(user, Spawn(ent.Comp.Candy, Transform(user).Coordinates));
        _popup.PopupEntity(Loc.GetString("detective-hat-candy-taken"), ent, user);
    }
}
