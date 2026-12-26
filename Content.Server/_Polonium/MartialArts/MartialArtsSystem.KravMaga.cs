// Ported from Goob Station (https://github.com/Goob-Station/Goob-Station), reworked for Polonium.
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.Body;
using Content.Shared._Polonium.MartialArts;
using Content.Shared.Clothing;
using Content.Shared.Mobs.Components;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.MartialArts;

public sealed partial class MartialArtsSystem
{
    private static readonly EntProtoId MuteEffect = "StatusEffectMuted";

    private void InitializeKravMaga()
    {
        SubscribeLocalEvent<KravMagaGlovesComponent, ClothingGotEquippedEvent>(OnGlovesEquipped);
        SubscribeLocalEvent<KravMagaGlovesComponent, ClothingGotUnequippedEvent>(OnGlovesUnequipped);
        SubscribeLocalEvent<KravMagaComponent, KravMagaActionEvent>(OnReadyMove);
        SubscribeLocalEvent<KravMagaComponent, MeleeHitEvent>(OnKravMagaHit);
        SubscribeLocalEvent<KravMagaComponent, ComponentShutdown>(OnKravMagaShutdown);
        SubscribeLocalEvent<BreathlessComponent, BreathAttemptEvent>(OnBreathlessBreath);
    }

    private void OnGlovesEquipped(Entity<KravMagaGlovesComponent> ent, ref ClothingGotEquippedEvent args)
    {
        if (!CanLearn(args.Wearer, ent))
            return;

        var krav = AddComp<KravMagaComponent>(args.Wearer);
        krav.Gloves = ent;
        foreach (var id in ent.Comp.Actions)
        {
            if (_actions.AddAction(args.Wearer, id) is { } action)
                krav.Actions.Add(action);
        }
    }

    private void OnGlovesUnequipped(Entity<KravMagaGlovesComponent> ent, ref ClothingGotUnequippedEvent args)
    {
        if (TryComp<KravMagaComponent>(args.Wearer, out var krav) && krav.Gloves == ent.Owner)
            RemComp<KravMagaComponent>(args.Wearer);
    }

    private void OnKravMagaShutdown(Entity<KravMagaComponent> ent, ref ComponentShutdown args)
    {
        foreach (var action in ent.Comp.Actions)
        {
            _actions.RemoveAction(action);
            QueueDel(action);
        }
    }

    private void OnReadyMove(Entity<KravMagaComponent> ent, ref KravMagaActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        ent.Comp.ReadiedMove = args.Action;
        Popup.PopupEntity(Loc.GetString("krav-maga-ready", ("action", Name(args.Action))), ent, ent);
    }

    private void OnKravMagaHit(Entity<KravMagaComponent> ent, ref MeleeHitEvent args)
    {
        if (args.Weapon != ent.Owner
            || !args.IsHit
            || !TryComp<KravMagaActionComponent>(ent.Comp.ReadiedMove, out var move))
            return;

        var used = false;
        foreach (var target in args.HitEntities)
        {
            if (!HasComp<MobStateComponent>(target))
                continue;

            used = true;
            if (move.KnockdownTime > TimeSpan.Zero && !Standing.IsDown(target))
                _stun.TryKnockdown(target, move.KnockdownTime);
            if (move.MuteTime > TimeSpan.Zero)
                _status.TryUpdateStatusEffectDuration(target, MuteEffect, move.MuteTime);
            if (move.StaminaDamage > 0)
                _stamina.TakeStaminaDamage(target, move.StaminaDamage, source: ent);
            if (move.BreathlessTime > TimeSpan.Zero)
                EnsureComp<BreathlessComponent>(target).EndTime = Timing.CurTime + move.BreathlessTime;

            ShowMove(ent, target, Name(ent.Comp.ReadiedMove.Value));
        }

        if (used)
            ent.Comp.ReadiedMove = null;
    }

    private void OnBreathlessBreath(Entity<BreathlessComponent> ent, ref BreathAttemptEvent args)
    {
        if (Timing.CurTime < ent.Comp.EndTime)
            args.Cancelled = true;
        else
            RemCompDeferred<BreathlessComponent>(ent);
    }
}
