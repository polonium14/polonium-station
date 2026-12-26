// Ported from Goob Station (https://github.com/Goob-Station/Goob-Station), reworked for Polonium.
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.Weapons.Ranged;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Projectiles;
using Content.Shared.Standing;
using Content.Shared.Stunnable;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;
using Robust.Shared.Physics.Events;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared._Polonium.MartialArts;

/// <summary>
/// The predicted part of martial arts: what their followers refuse to use and how they dodge.
/// The combos are on the server.
/// </summary>
public abstract partial class SharedMartialArtsSystem : EntitySystem
{
    [Dependency] protected IGameTiming Timing = default!;
    [Dependency] protected IPrototypeManager Proto = default!;
    [Dependency] protected MobStateSystem MobState = default!;
    [Dependency] protected SharedAudioSystem Audio = default!;
    [Dependency] protected SharedPopupSystem Popup = default!;
    [Dependency] protected StandingStateSystem Standing = default!;
    [Dependency] private INetManager _net = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MartialArtsKnowledgeComponent, ShotAttemptedEvent>(OnShotAttempted);
        SubscribeLocalEvent<MartialArtBlockedComponent, AttemptMeleeEvent>(OnAttemptMelee);
        SubscribeLocalEvent<ShotDodgeComponent, PreventCollideEvent>(OnPreventCollide);
        SubscribeLocalEvent<ShotDodgeComponent, PredictedHitAttemptEvent>(OnPredictedHit);
        SubscribeLocalEvent<ShotDodgeComponent, HitScanReflectAttemptEvent>(OnHitscan);
    }

    private void OnShotAttempted(Entity<MartialArtsKnowledgeComponent> ent, ref ShotAttemptedEvent args)
    {
        if (!Proto.Index(ent.Comp.Style).ForbidsGuns)
            return;

        Popup.PopupEntity(Loc.GetString("martial-arts-no-guns"), ent, ent);
        args.Cancel();
    }

    private void OnAttemptMelee(Entity<MartialArtBlockedComponent> ent, ref AttemptMeleeEvent args)
    {
        if (!TryComp<MartialArtsKnowledgeComponent>(args.User, out var knowledge) || knowledge.Style != ent.Comp.Style)
            return;

        args.Cancelled = true;
        args.Message = Loc.GetString("martial-arts-weapon-rejected");
    }

    private void OnPreventCollide(Entity<ShotDodgeComponent> ent, ref PreventCollideEvent args)
    {
        if (!args.Cancelled)
            args.Cancelled = TryDodge(ent, args.OtherEntity);
    }

    /// <summary>
    /// The client of the shooter says what it hit, but only the server knows who dodged.
    /// </summary>
    private void OnPredictedHit(Entity<ShotDodgeComponent> ent, ref PredictedHitAttemptEvent args)
    {
        if (!args.Cancelled)
            args.Cancelled = TryDodge(ent, args.Projectile);
    }

    private bool TryDodge(Entity<ShotDodgeComponent> ent, EntityUid shot)
    {
        if (!TryComp<ProjectileComponent>(shot, out var projectile)
            || projectile.Shooter == ent.Owner
            || !CanDodge(ent))
            return false;

        PlayDodge(ent);
        return true;
    }

    private void OnHitscan(Entity<ShotDodgeComponent> ent, ref HitScanReflectAttemptEvent args)
    {
        if (args.Reflected || !CanDodge(ent))
            return;

        // The direction stays the same, so the shot flies on.
        args.Reflected = true;
        PlayDodge(ent);
    }

    private bool CanDodge(EntityUid uid)
    {
        return MobState.IsAlive(uid) && !HasComp<StunnedComponent>(uid) && !Standing.IsDown(uid);
    }

    private void PlayDodge(Entity<ShotDodgeComponent> ent)
    {
        if (_net.IsClient || Timing.CurTime < ent.Comp.NextSound)
            return;

        ent.Comp.NextSound = Timing.CurTime + ent.Comp.SoundCooldown;
        Audio.PlayPvs(ent.Comp.Sound, ent);
    }
}
