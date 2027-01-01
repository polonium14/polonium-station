using System.Numerics;
using Content.Shared._Impstation.Replicator;
using Content.Shared._Polonium.Replicator.Colossus;
using Content.Shared.Camera;
using Content.Shared.Damage.Systems;
using Content.Shared.Mobs.Systems;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Robust.Shared.Player;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Replicator.Colossus;

public sealed partial class ReplicatorColossusBeaconSystem
{
    private const float ReleaseKickStrength = 3f;

    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private ReplicatorAssimilationWaveSystem _wave = default!;
    [Dependency] private ReplicatorColossusGunSystem _gun = default!;
    [Dependency] private SharedCameraRecoilSystem _cameraRecoil = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private void TryLink(Entity<ReplicatorColossusBeaconComponent> ent)
    {
        if (ent.Comp.Colossus is not { } colossus
            || TerminatingOrDeleted(colossus)
            || !_mobState.IsAlive(colossus)
            || HasComp<ReplicatorColossusLaunchComponent>(colossus)
            || !_transform.InRange(Transform(colossus).Coordinates, Transform(ent).Coordinates, ent.Comp.LinkRange))
            return;

        ent.Comp.ReleaseTime = _timing.CurTime + ent.Comp.ReleaseDuration;
        ent.Comp.ReleaseDamage = 0;

        EnsureComp<ReplicatorColossusLinkedComponent>(colossus);
        _gun.Drain(colossus, int.MaxValue);

        if (ent.Comp.ReleaseEffect is { } effect)
            ent.Comp.ReleaseEffectEntity = SpawnAttachedTo(effect, Transform(colossus).Coordinates);

        if (ent.Comp.LinkBeam is { } beam)
        {
            var joint = EnsureComp<JointVisualsComponent>(ent);
            joint.Sprite = beam;
            joint.Target = ent.Comp.ReleaseEffectEntity ?? colossus;
            joint.OffsetA = ent.Comp.LinkBeamOffset;
            joint.OffsetB = ent.Comp.ReleaseEffectEntity == null ? Vector2.Zero : ent.Comp.ReleaseEffectOffset;
            Dirty(ent, joint);
        }

        ent.Comp.ReleaseSoundEntity = _audio.PlayGlobal(ent.Comp.ReleaseSound, Filter.Broadcast(), true)?.Entity;
        _appearance.SetData(ent, ReplicatorColossusBeaconVisuals.State, ReplicatorColossusBeaconState.Firing);
        _popup.PopupEntity(Loc.GetString("replicator-colossus-link-start"), colossus, colossus, PopupType.LargeCaution);

        _colossus.Announce(Loc.GetString("replicator-colossus-assimilate-announcement",
            ("location", _colossus.GetLocation(ent)),
            ("seconds", (int) ent.Comp.ReleaseDuration.TotalSeconds)));
    }

    private void EndLink(Entity<ReplicatorColossusBeaconComponent> ent, bool disarm)
    {
        ent.Comp.ReleaseTime = null;

        QueueDel(ent.Comp.ReleaseEffectEntity);
        ent.Comp.ReleaseEffectEntity = null;
        _audio.Stop(ent.Comp.ReleaseSoundEntity);
        ent.Comp.ReleaseSoundEntity = null;

        if (!TerminatingOrDeleted(ent))
            RemComp<JointVisualsComponent>(ent);

        if (ent.Comp.Colossus is not { } colossus || TerminatingOrDeleted(colossus))
            return;

        RemCompDeferred<ReplicatorColossusLinkedComponent>(colossus);
        if (!disarm)
            return;

        _gun.Drain(colossus, int.MaxValue);
        EnsureComp<ReplicatorColossusDisarmedComponent>(colossus).EndTime = _timing.CurTime + ent.Comp.InterruptDisarm;
        _popup.PopupEntity(Loc.GetString("replicator-colossus-link-broken"), colossus, colossus, PopupType.LargeCaution);
    }

    private void OnDamaged(Entity<ReplicatorColossusBeaconComponent> ent, ref DamageChangedEvent args)
    {
        if (ent.Comp.ReleaseTime == null || !args.DamageIncreased || args.DamageDelta is not { } delta)
            return;

        ent.Comp.ReleaseDamage += delta.GetTotal();
        if (ent.Comp.ReleaseDamage < ent.Comp.InterruptDamage)
            return;

        EndLink(ent, disarm: true);
        RollBackCharge(ent);
    }

    private void Release(Entity<ReplicatorColossusBeaconComponent> ent)
    {
        EndLink(ent, disarm: false);
        ent.Comp.Released = true;

        if (!_wave.TryStartWave(ent.Comp.Wave, ent, CompOrNull<ReplicatorComponent>(ent.Comp.Colossus)?.MyNest))
            return;

        _colossus.Announce(Loc.GetString("replicator-colossus-assimilate-released-announcement"));

        var grid = Transform(ent).GridUid;
        var cameras = EntityQueryEnumerator<CameraRecoilComponent, TransformComponent>();
        while (cameras.MoveNext(out var uid, out var recoil, out var xform))
        {
            if (xform.GridUid == grid)
                _cameraRecoil.KickCamera(uid, _random.NextAngle().ToWorldVec() * ReleaseKickStrength, recoil);
        }
    }
}
