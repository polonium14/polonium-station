// SPDX-FileCopyrightText: 2026 Maciej Walendziuk <15122746+maciejwalendziuk@users.noreply.github.com>
// SPDX-FileCopyrightText: 2026 maciejwalendziuk <15122746+maciejwalendziuk@users.noreply.github.com>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.Body;
using Content.Shared.Body;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.Speech.Muting;
using Content.Shared.StatusEffectNew;
using Content.Shared.Traits.Assorted;
using Robust.Shared.Timing;

namespace Content.Shared._Shitmed.Medical;

public sealed partial class OrganFunctionSystem : EntitySystem
{
    [Dependency] private BlindableSystem _blindable = default!;
    [Dependency] private StatusEffectsSystem _statusEffect = default!;
    [Dependency] private IGameTiming _timing = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<OrganComponent, OrganGotRemovedEvent>(OnOrganRemoved);
        SubscribeLocalEvent<OrganComponent, OrganGotInsertedEvent>(OnOrganInserted);
    }

    private void OnOrganRemoved(Entity<OrganComponent> ent, ref OrganGotRemovedEvent args)
    {
        // These handlers cascade into adding/removing networked components (BlurryVision,
        // Muted) on the body. Doing that while the client is applying a server game state
        // mutates MetaDataComponent.NetComponents mid-iteration in ResetPredictedEntities
        // and crashes the client - and the authoritative components arrive with the same
        // state anyway, so deriving them here is pure misprediction.
        if (_timing.ApplyingState)
            return;

        // Organ removal also fires as part of a mob's own teardown/deletion cascade, not just
        // "surgically remove one organ from an otherwise-alive body" - touching a terminating
        // entity here (SetMinDamage raises EyeDamageChangedEvent, which tries to AddComponent
        // a BlurryVisionComponent on it) crashes with "attempted to add a component to an
        // entity while it is terminating." Same bug class as the tourniquet organ-removal fix
        // earlier this session - skip entirely when the body is on its way out.
        if (TerminatingOrDeleted(args.Target))
            return;

        switch (ent.Comp.Category?.Id)
        {
            case "Eyes":
                if (TryComp<BlindableComponent>(args.Target, out var blindable))
                    _blindable.SetMinDamage((args.Target, blindable), blindable.MaxDamage);
                break;

            case "Tongue":
                _statusEffect.TryUpdateStatusEffectDuration(args.Target, "StatusEffectMuted");
                break;
        }
    }

    /// <summary>
    /// The eye damage the blindness trait keeps whatever the eyes, the same as it sets when the body spawns.
    /// No eyes, however healthy, take it away.
    /// </summary>
    public int TraitEyeFloor(EntityUid body)
    {
        if (!TryComp<PermanentBlindnessComponent>(body, out var blindness))
            return 0;

        return blindness.Blindness != 0 ? blindness.Blindness : (int) BlurryVisionComponent.MaxMagnitude;
    }

    private void OnOrganInserted(Entity<OrganComponent> ent, ref OrganGotInsertedEvent args)
    {
        if (_timing.ApplyingState)
            return;

        if (TerminatingOrDeleted(args.Target))
            return;

        if (HasComp<DeadOrganComponent>(ent))
            return;

        switch (ent.Comp.Category?.Id)
        {
            case "Eyes":
                if (TryComp<BlindableComponent>(args.Target, out var blindable))
                {
                    // New eyes do not cure blindness someone was born with.
                    _blindable.SetMinDamage((args.Target, blindable), TraitEyeFloor(args.Target));
                    _blindable.AdjustEyeDamage((args.Target, blindable), -blindable.EyeDamage);
                }

                break;

            case "Tongue":
                _statusEffect.TryRemoveStatusEffect(args.Target, "StatusEffectMuted");
                break;
        }
    }
}
