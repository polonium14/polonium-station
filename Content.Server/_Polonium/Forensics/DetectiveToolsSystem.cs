using Content.Shared._Polonium.Forensics;
using Content.Shared.Forensics.Components;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Pinpointer;
using Content.Shared.Popups;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Forensics;

/// <summary>
/// The UV lamp and the BloodTrak.
/// </summary>
public sealed partial class DetectiveToolsSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ItemToggleSystem _toggle = default!;
    [Dependency] private LatentBloodSystem _latent = default!;
    [Dependency] private SharedPinpointerSystem _pinpointer = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<UvLampComponent, DroppedEvent>(OnLampDropped);
        SubscribeLocalEvent<BloodTrakComponent, AfterInteractEvent>(OnBloodTrakInteract);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var lamps = EntityQueryEnumerator<UvLampComponent, TransformComponent>();
        while (lamps.MoveNext(out var uid, out var lamp, out _))
        {
            if (lamp.NextPulse > _timing.CurTime || !_toggle.IsActivated(uid))
                continue;

            lamp.NextPulse = _timing.CurTime + lamp.Interval;
            _latent.RevealArea(_transform.GetMoverCoordinates(uid), lamp.Range, lamp.GlowDuration);
        }

        var trackers = EntityQueryEnumerator<BloodTrakComponent>();
        while (trackers.MoveNext(out var uid, out var tracker))
        {
            if (tracker.TrackUntil is not { } until || until > _timing.CurTime)
                continue;

            tracker.TrackUntil = null;
            _pinpointer.SetTarget(uid, null);
            _pinpointer.SetActive(uid, true);
            _pinpointer.TogglePinpointer(uid);
            _popup.PopupEntity(Loc.GetString("bloodtrak-expired"), uid);
        }
    }

    private void OnLampDropped(Entity<UvLampComponent> ent, ref DroppedEvent args)
    {
        _toggle.TryDeactivate(ent.Owner, args.User);
    }

    private void OnBloodTrakInteract(Entity<BloodTrakComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        args.Handled = true;
        _popup.PopupEntity(Loc.GetString(TryTrack(ent, target)), ent, args.User);
    }

    /// <summary>
    /// Points the tracker at the owner of a blood stain.
    /// </summary>
    /// <returns>What to tell the user.</returns>
    private LocId TryTrack(Entity<BloodTrakComponent> ent, EntityUid target)
    {
        if (_latent.GetPuddleBlood(target, out var volume) is not { Count: > 0 } dnas)
            return "bloodtrak-no-blood";

        dnas.RemoveAll(dna => _latent.TryGetSpillTime(target, dna, out var spilled) && _timing.CurTime - spilled > ent.Comp.MaxBloodAge);
        if (dnas.Count == 0)
            return "bloodtrak-dried";

        if (FindOwner(dnas) is not { } owner)
            return "bloodtrak-no-owner";

        ent.Comp.TrackUntil = _timing.CurTime + (volume >= ent.Comp.PuddleVolume ? ent.Comp.PuddleTrackTime : ent.Comp.TrackTime);
        _pinpointer.SetTarget(ent.Owner, owner);
        // Toggled from the off state, so that the screen lights up too.
        _pinpointer.SetActive(ent.Owner, false);
        _pinpointer.TogglePinpointer(ent.Owner);
        return "bloodtrak-tracking";
    }

    private EntityUid? FindOwner(List<string> dnas)
    {
        var query = EntityQueryEnumerator<DnaComponent>();
        while (query.MoveNext(out var uid, out var dna))
        {
            if (dna.DNA != null && dnas.Contains(dna.DNA))
                return uid;
        }

        return null;
    }
}
