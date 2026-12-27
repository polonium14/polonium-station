// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Atmos;
using Content.Shared.Body.Events;
using Content.Shared.Changeling;
using Content.Shared.Damage.Systems;
using Content.Shared.Flash;
using Content.Shared.Forensics;
using Content.Shared.Mobs;
using Content.Shared.Speech;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared.Collections;

namespace Content.Shared._Polonium.Genetics.Mutations;

/// <summary>
/// Relays some events from the mutated mob to the mutation entities.
/// Thanks to that things like accents or damage bonuses can be put directly on a mutation, so they always go away with it.
/// </summary>
public sealed partial class MutationRelaySystem : EntitySystem
{
    [SubscribeLocalEvent]
    private void OnAfterFlashed(Entity<MutatableComponent> ent, ref AfterFlashedEvent args) => RelayEvent(ent.AsNullable(), ref args);

    [SubscribeLocalEvent]
    private void OnMobStateChanged(Entity<MutatableComponent> ent, ref MobStateChangedEvent args) => RelayEvent(ent.AsNullable(), ref args);

    [SubscribeLocalEvent]
    private void OnBleedModifier(Entity<MutatableComponent> ent, ref BleedModifierEvent args) => RelayEvent(ent.AsNullable(), ref args);

    [SubscribeLocalEvent]
    private void OnDamageModify(Entity<MutatableComponent> ent, ref DamageModifyEvent args) => RelayEvent(ent.AsNullable(), ref args);

    [SubscribeLocalEvent]
    private void OnGetMeleeDamage(Entity<MutatableComponent> ent, ref GetMeleeDamageEvent args) => RelayEvent(ent.AsNullable(), ref args);

    [SubscribeLocalEvent]
    private void OnAccentGet(Entity<MutatableComponent> ent, ref AccentGetEvent args) => RelayEvent(ent.AsNullable(), ref args);

    [SubscribeLocalEvent]
    private void OnChangelingTransform(Entity<MutatableComponent> ent, ref AfterChangelingTransformEvent args) => RelayEvent(ent.AsNullable(), ref args);

    [SubscribeLocalEvent]
    private void OnShotAttempted(Entity<MutatableComponent> ent, ref ShotAttemptedEvent args) => RelayEvent(ent.AsNullable(), ref args);

    [SubscribeLocalEvent]
    private void OnGetFireProtection(Entity<MutatableComponent> ent, ref GetFireProtectionEvent args) => RelayEvent(ent.AsNullable(), ref args);

    [SubscribeLocalEvent]
    private void OnTryAccessFingerprint(Entity<MutatableComponent> ent, ref TryAccessFingerprintEvent args) => RelayEvent(ent.AsNullable(), ref args);

    /// <summary>
    /// Raises the event on all active mutations of the mob, does nothing if it can't have them.
    /// </summary>
    public void RelayEvent<T>(Entity<MutatableComponent?> ent, ref T args) where T : notnull
    {
        if (!Resolve(ent, ref ent.Comp, false) || ent.Comp.Mutations.Count == 0)
            return;

        // copied because a mutation can remove itself or others in response
        var mutations = new ValueList<EntityUid>(ent.Comp.Mutations.Values);
        foreach (var uid in mutations)
        {
            RaiseLocalEvent(uid, ref args);
        }
    }
}
