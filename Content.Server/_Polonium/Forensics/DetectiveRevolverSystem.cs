using Content.Server.Administration.Logs;
using Content.Server.Explosion.EntitySystems;
using Content.Shared._Polonium.Forensics;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.Weapons.Ranged;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Forensics;

public sealed partial class DetectiveRevolverSystem : SharedDetectiveRevolverSystem
{
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private ExplosionSystem _explosion = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<DetectiveRevolverComponent, AttemptShootEvent>(OnAttemptShoot);
    }

    private void OnAttemptShoot(Entity<DetectiveRevolverComponent> ent, ref AttemptShootEvent args)
    {
        if (args.Cancelled || !ent.Comp.Modified)
            return;

        var rounds = GetLoadedRounds(ent);
        if (rounds == 0 || !_random.Prob(Math.Clamp(ent.Comp.MisfireChance - rounds * ent.Comp.MisfireChancePerRound, 0f, 1f)))
            return;

        args.Cancelled = true;
        Popup.PopupEntity(Loc.GetString("detective-revolver-misfire", ("gun", ent.Owner)), args.User, args.User, PopupType.LargeCaution);
        _damageable.TryChangeDamage(args.User, ent.Comp.MisfireDamage, origin: args.User);
        _hands.TryDrop(args.User, ent.Owner);
        _explosion.QueueExplosion(_transform.GetMapCoordinates(ent),
            ExplosionSystem.DefaultExplosionPrototypeId,
            ent.Comp.MisfireExplosionIntensity,
            1f,
            ent.Comp.MisfireExplosionIntensity,
            ent,
            canCreateVacuum: false);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(ent):gun} modified for magnum rounds blew up in the hand of {ToPrettyString(args.User):player}");
    }

    protected override void ShootSelf(Entity<DetectiveRevolverComponent> ent, EntityUid user)
    {
        // The chamber may be empty or spent even though something is loaded, then it only turns.
        var ev = new TakeAmmoEvent(1, new List<(EntityUid? Entity, IShootable Shootable)>(), Transform(user).Coordinates, user);
        RaiseLocalEvent(ent, ev);
        if (ev.Ammo.Count == 0)
        {
            Popup.PopupEntity(Loc.GetString("detective-revolver-loaded"), ent, user);
            return;
        }

        foreach (var (round, _) in ev.Ammo)
        {
            QueueDel(round);
        }

        if (TryComp<GunComponent>(ent, out var gun))
            _audio.PlayPvs(gun.SoundGunshotModified, ent);

        Popup.PopupEntity(Loc.GetString("detective-revolver-self-shot", ("gun", ent.Owner)), user, user, PopupType.LargeCaution);
        _damageable.TryChangeDamage(user, ent.Comp.SelfShotDamage, origin: user);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(user):player} shot themselves working on loaded {ToPrettyString(ent):gun}");
    }
}
