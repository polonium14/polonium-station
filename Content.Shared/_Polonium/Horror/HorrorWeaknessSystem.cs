using Content.Shared._Polonium.Horror.Components;
using Content.Shared._Polonium.Weapons.Melee;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared._Polonium.Horror;

/// <summary>
/// A body that has just brought up an egg misses with every swing, the egg included, and can't shoot or throw.
/// </summary>
public sealed partial class HorrorWeaknessSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private StatusEffectsSystem _status = default!;

    private static readonly EntProtoId Weakness = "StatusEffectHorrorWeakness";
    private static readonly TimeSpan PopupCooldown = TimeSpan.FromSeconds(2);

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HorrorSpentHostComponent, MeleeAimEvent>(OnMeleeAim);
        SubscribeLocalEvent<HorrorSpentHostComponent, ShotAttemptedEvent>(OnShotAttempted);
        SubscribeLocalEvent<HorrorSpentHostComponent, ThrowAttemptEvent>(OnThrowAttempt);
    }

    public void Exhaust(EntityUid body, TimeSpan time)
    {
        EnsureComp<HorrorSpentHostComponent>(body);
        _status.TryUpdateStatusEffectDuration(body, Weakness, time);
    }

    private void OnMeleeAim(Entity<HorrorSpentHostComponent> ent, ref MeleeAimEvent args)
    {
        args.Miss |= IsTooWeak(ent, "horror-weakness-miss");
    }

    private void OnShotAttempted(Entity<HorrorSpentHostComponent> ent, ref ShotAttemptedEvent args)
    {
        if (IsTooWeak(ent, "horror-weakness"))
            args.Cancel();
    }

    private void OnThrowAttempt(Entity<HorrorSpentHostComponent> ent, ref ThrowAttemptEvent args)
    {
        if (IsTooWeak(ent, "horror-weakness"))
            args.Cancel();
    }

    private bool IsTooWeak(Entity<HorrorSpentHostComponent> ent, LocId message)
    {
        if (!_status.HasStatusEffect(ent, Weakness))
            return false;

        if (_timing.CurTime >= ent.Comp.NextWarning)
        {
            ent.Comp.NextWarning = _timing.CurTime + PopupCooldown;
            _popup.PopupEntity(Loc.GetString(message), ent, ent, PopupType.SmallCaution);
        }

        return true;
    }
}
