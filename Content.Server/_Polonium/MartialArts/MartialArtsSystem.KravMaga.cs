// Ported from Goob Station (https://github.com/Goob-Station/Goob-Station), reworked for Polonium.
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.Body;
using Content.Shared._Polonium.MartialArts;
using Content.Shared.Clothing;
using Content.Shared.Clothing.Components;
using Content.Shared.Implants;
using Content.Shared.Implants.Components;
using Content.Shared.Inventory;
using Content.Shared.Mobs.Components;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.MartialArts;

public sealed partial class MartialArtsSystem
{
    private static readonly EntProtoId MuteEffect = "StatusEffectMuted";

    private void InitializeKravMaga()
    {
        SubscribeLocalEvent<KravMagaSourceComponent, ClothingGotEquippedEvent>(OnSourceEquipped);
        SubscribeLocalEvent<KravMagaSourceComponent, ClothingGotUnequippedEvent>(OnSourceUnequipped);
        SubscribeLocalEvent<KravMagaSourceComponent, ImplantImplantedEvent>(OnSourceImplanted);
        SubscribeLocalEvent<KravMagaSourceComponent, ImplantRemovedEvent>(OnSourceRemoved);
        SubscribeLocalEvent<KravMagaComponent, KravMagaActionEvent>(OnReadyMove);
        SubscribeLocalEvent<KravMagaComponent, MeleeHitEvent>(OnKravMagaHit);
        SubscribeLocalEvent<KravMagaComponent, ComponentShutdown>(OnKravMagaShutdown);
        SubscribeLocalEvent<BreathlessComponent, BreathAttemptEvent>(OnBreathlessBreath);
    }

    private void OnSourceEquipped(Entity<KravMagaSourceComponent> ent, ref ClothingGotEquippedEvent args)
    {
        GiveKravMaga(ent, args.Wearer);
    }

    private void OnSourceUnequipped(Entity<KravMagaSourceComponent> ent, ref ClothingGotUnequippedEvent args)
    {
        TakeKravMaga(ent, args.Wearer);
    }

    private void OnSourceImplanted(Entity<KravMagaSourceComponent> ent, ref ImplantImplantedEvent args)
    {
        GiveKravMaga(ent, args.Implanted);
    }

    private void OnSourceRemoved(Entity<KravMagaSourceComponent> ent, ref ImplantRemovedEvent args)
    {
        TakeKravMaga(ent, args.Implanted);
    }

    private void GiveKravMaga(Entity<KravMagaSourceComponent> ent, EntityUid user)
    {
        // The gloves and the implant can work at the same time, the moves stay until both are gone.
        if (TryComp<KravMagaComponent>(user, out var known))
        {
            known.Sources.Add(ent);
            return;
        }

        if (!CanLearn(user, user))
            return;

        var krav = AddComp<KravMagaComponent>(user);
        krav.Sources.Add(ent);
        foreach (var id in ent.Comp.Actions)
        {
            if (_actions.AddAction(user, id) is { } action)
                krav.Actions.Add(action);
        }
    }

    /// <summary>
    /// Clothing and implants refused because of another style start to work once that style is gone.
    /// </summary>
    private void GiveCarriedStyles(EntityUid user)
    {
        if (TerminatingOrDeleted(user))
            return;

        if (_inventory.TryGetContainerSlotEnumerator(user, out var slots))
        {
            while (slots.NextItem(out var item, out var slot))
            {
                // Clothing carried in a pocket is not worn.
                if (!TryComp<ClothingComponent>(item, out var clothing) || (clothing.Slots & slot.SlotFlags) == SlotFlags.NONE)
                    continue;

                if (TryComp<ClothingMartialArtComponent>(item, out var art))
                    GiveClothingStyle((item, art), user);
                if (TryComp<KravMagaSourceComponent>(item, out var gloves))
                    GiveKravMaga((item, gloves), user);
            }
        }

        if (!TryComp<ImplantedComponent>(user, out var implanted))
            return;

        foreach (var implant in implanted.ImplantContainer.ContainedEntities)
        {
            if (TryComp<KravMagaSourceComponent>(implant, out var source))
                GiveKravMaga((implant, source), user);
        }
    }

    private void TakeKravMaga(Entity<KravMagaSourceComponent> ent, EntityUid user)
    {
        if (TryComp<KravMagaComponent>(user, out var krav) && krav.Sources.Remove(ent) && krav.Sources.Count == 0)
        {
            RemComp<KravMagaComponent>(user);
            GiveCarriedStyles(user);
        }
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
