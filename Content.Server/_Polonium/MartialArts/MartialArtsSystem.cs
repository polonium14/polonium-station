// Ported from Goob Station (https://github.com/Goob-Station/Goob-Station), reworked for Polonium.
// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Server.Administration.Logs;
using Content.Server.Chat.Systems;
using Content.Shared._Polonium.Grab;
using Content.Shared._Polonium.MartialArts;
using Content.Shared._Shitmed.Targeting;
using Content.Shared.Actions;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.IdentityManagement;
using Content.Shared.Inventory;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.NPC.Systems;
using Content.Shared.Popups;
using Content.Shared.Roles;
using Content.Shared.Spawners.Components;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stunnable;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Polonium.MartialArts;

/// <summary>
/// Counts the attacks of those who know a martial art and performs their combos.
/// </summary>
public sealed partial class MartialArtsSystem : SharedMartialArtsSystem
{
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private GrabSystem _grab = default!;
    [Dependency] private GrabThrownSystem _grabThrown = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MobThresholdSystem _threshold = default!;
    [Dependency] private MovementModStatusSystem _movementMod = default!;
    [Dependency] private NpcFactionSystem _faction = default!;
    [Dependency] private PullingSystem _pulling = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedStaminaSystem _stamina = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StatusEffectsSystem _status = default!;

    private static readonly ProtoId<DamageTypePrototype> Blunt = "Blunt";
    private static readonly ProtoId<JobPrototype> ChefJob = "Chef";

    /// <summary>
    /// The combos need no more attacks than this.
    /// </summary>
    private const int MaxAttacks = 4;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MartialArtsKnowledgeComponent, ComboAttackPerformedEvent>(OnComboAttack);
        SubscribeLocalEvent<MartialArtsKnowledgeComponent, MeleeHitEvent>(OnMeleeHit);

        InitializeLearning();
        InitializeKravMaga();
        InitializeMoves();
    }

    /// <summary>
    /// The style makes every unarmed hit stronger.
    /// </summary>
    private void OnMeleeHit(Entity<MartialArtsKnowledgeComponent> ent, ref MeleeHitEvent args)
    {
        if (args.Weapon != ent.Owner || !args.IsHit || args.HitEntities.Count == 0)
            return;

        var style = Proto.Index(ent.Comp.Style);
        if (style.BonusDamage != null)
            args.BonusDamage += style.BonusDamage;

        if (style.MaxRandomDamage > 0)
            args.BonusDamage += new DamageSpecifier(Proto.Index(style.RandomDamageType), _random.Next(style.MaxRandomDamage + 1));
    }

    private void OnComboAttack(Entity<MartialArtsKnowledgeComponent> ent, ref ComboAttackPerformedEvent args)
    {
        var comp = ent.Comp;
        if (args.Target == ent.Owner || !HasComp<MobStateComponent>(args.Target))
            return;

        if (args.Weapon != ent.Owner)
        {
            comp.LastAttacks.Clear();
            return;
        }

        if (!CanUseStyle(ent))
            return;

        if (comp.CurrentTarget != args.Target || Timing.CurTime > comp.ComboEnd)
        {
            comp.LastAttacks.Clear();
            comp.ConsecutiveBites = 0;
        }

        comp.CurrentTarget = args.Target;
        comp.ComboEnd = Timing.CurTime + comp.ComboTime;
        comp.LastAttacks.Add(args.Type);
        if (comp.LastAttacks.Count > MaxAttacks)
            comp.LastAttacks.RemoveAt(0);

        var style = Proto.Index(comp.Style);
        if (TryUseTalent(ent, args.Target, args.Type, style))
        {
            comp.LastAttacks.Clear();
            return;
        }

        foreach (var id in style.Combos)
        {
            var combo = Proto.Index(id);
            if (!comp.LastAttacks.TakeLast(combo.Attacks.Count).SequenceEqual(combo.Attacks))
                continue;

            if (!combo.CanDoWhileProne && Standing.IsDown(ent.Owner))
            {
                Popup.PopupEntity(Loc.GetString("martial-arts-fail-prone"), ent, ent);
                continue;
            }

            if (!TryPerform(ent, args.Target, combo, style))
                continue;

            comp.LastAttacks.Clear();
            ShowMove(ent, args.Target, Loc.GetString(combo.Name));
            return;
        }
    }

    /// <summary>
    /// The style works only in the kitchen for chefs and never next to a weapon it rejects.
    /// </summary>
    private bool CanUseStyle(Entity<MartialArtsKnowledgeComponent> ent)
    {
        foreach (var item in _inventory.GetHandOrInventoryEntities(ent.Owner))
        {
            if (TryComp<MartialArtBlockedComponent>(item, out var blocked) && blocked.Style == ent.Comp.Style)
                return false;
        }

        return !ent.Comp.KitchenBound || IsInKitchen(ent);
    }

    private bool IsInKitchen(Entity<MartialArtsKnowledgeComponent> ent)
    {
        var position = Transform(ent).Coordinates;
        var query = EntityQueryEnumerator<SpawnPointComponent, TransformComponent>();
        while (query.MoveNext(out var spawn, out var xform))
        {
            if (spawn.Job == ChefJob && _transform.InRange(xform.Coordinates, position, ent.Comp.KitchenRange))
                return true;
        }

        return false;
    }

    /// <summary>
    /// What a style does with single attacks.
    /// </summary>
    /// <returns>Whether the attack ended the fight for the target, so it is not a part of a combo.</returns>
    private bool TryUseTalent(Entity<MartialArtsKnowledgeComponent> ent, EntityUid target, ComboAttackType type, MartialArtPrototype style)
    {
        if (type == ComboAttackType.Disarm && style.DisarmStaminaDamage > 0)
            _stamina.TakeStaminaDamage(target, style.DisarmStaminaDamage, source: ent);

        if (type != ComboAttackType.Harm)
            return false;

        // Chefs know the style for free, so they have to read the manual before they can kill with it.
        if (style.NeckSnap && !ent.Comp.KitchenBound && CanSnapNeck(ent, target) && _threshold.TryGetDeadThreshold(target, out var lethal))
        {
            StopPull(target, ent);
            _damageable.TryChangeDamage(target,
                new DamageSpecifier(Proto.Index(Blunt), lethal.Value),
                ignoreResistances: true,
                origin: ent);
            ShowMove(ent, target, Loc.GetString("martial-arts-move-neck-snap"));
            return true;
        }

        if (style.LegSweepTime is { } time && Standing.IsDown(ent.Owner) && !Standing.IsDown(target))
        {
            GetUp(ent);
            _stun.TryKnockdown(target, time);
            ShowMove(ent, target, Loc.GetString("martial-arts-move-leg-sweep"));
        }

        return false;
    }

    private bool CanSnapNeck(EntityUid user, EntityUid target)
    {
        return !MobState.IsDead(target)
               && !HasComp<GodmodeComponent>(target)
               && _pulling.GetPulling(user) == target
               && TryComp<GrabIntentComponent>(user, out var grab)
               && grab.Stage == GrabStage.Suffocate
               && TryComp<StaminaComponent>(target, out var stamina)
               && stamina.Critical
               && TryComp<TargetingComponent>(user, out var targeting)
               && targeting.Target == TargetBodyPart.Head;
    }

    private void GetUp(EntityUid uid)
    {
        RemComp<KnockedDownComponent>(uid);
        Standing.Stand(uid);
    }

    private bool IsHeldByOther(EntityUid target, EntityUid user)
    {
        return _pulling.GetPuller(target) is { } puller && puller != user;
    }

    /// <summary>
    /// Ends the user's own hold on the target. Nobody can end the hold of somebody else this way.
    /// </summary>
    private void StopPull(EntityUid target, EntityUid user)
    {
        if (TryComp<PullableComponent>(target, out var pullable) && pullable.Puller == user)
            _pulling.TryStopPull(target, pullable, user);
    }

    private void Hurt(EntityUid user, EntityUid target, ProtoId<DamageTypePrototype> type, float amount)
    {
        if (amount > 0)
            _damageable.TryChangeDamage(target, new DamageSpecifier(Proto.Index(type), amount), origin: user);
    }

    private void ShowMove(EntityUid user, EntityUid target, string move)
    {
        Popup.PopupEntity(
            Loc.GetString("martial-arts-action-sender", ("name", Identity.Entity(target, EntityManager)), ("move", move)),
            user,
            user);
        Popup.PopupEntity(
            Loc.GetString("martial-arts-action-receiver", ("name", Identity.Entity(user, EntityManager)), ("move", move)),
            target,
            target,
            PopupType.MediumCaution);
        _adminLog.Add(LogType.MeleeHit,
            LogImpact.Medium,
            $"{ToPrettyString(user):actor} performed the martial arts move {move} on {ToPrettyString(target):subject}");
    }
}
