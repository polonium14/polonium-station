// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Server._Polonium.BloodCult.Components;
using Content.Shared.Antag;
using Content.Server.Mind;
using Content.Server.Revolutionary.Components;
using Content.Shared._Polonium.BloodCult.Components;
using Content.Shared._Polonium.BloodCult.Prototypes;
using Content.Shared.Bible.Components;
using Content.Shared.Cuffs;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Database;
using Content.Shared.Gibbing;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.Mind;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Roles.Jobs;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stunnable;
using Robust.Server.Player;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.BloodCult;

/// <summary>
/// The rune of offering: conversion, prisoners of a full cult and sacrifices.
/// </summary>
public sealed partial class BloodCultRuneSystem
{
    [Dependency] private AntagSelectionSystem _antag = default!;
    [Dependency] private GibbingSystem _gibbing = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private MindSystem _mind = default!;
    [Dependency] private MobThresholdSystem _threshold = default!;
    [Dependency] private SharedCuffableSystem _cuffable = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedJobSystem _jobs = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private StatusEffectsSystem _status = default!;

    private static readonly ProtoId<DamageGroupPrototype>[] HealedGroups = ["Brute", "Burn"];
    private static readonly ProtoId<DamageTypePrototype> SacrificeDamage = "Slash";
    private static readonly EntProtoId Muted = "StatusEffectMuted";
    private static readonly LocId SacrificeIncantation = "blood-cult-incantation-sacrifice";

    private readonly HashSet<Entity<MobStateComponent>> _mobs = new();

    [SubscribeLocalEvent]
    private void OnOffering(Entity<CultRuneOfferingComponent> ent, ref CultRuneInvokedEvent args)
    {
        if (!_rule.TryGetRule(args.User, out var rule))
            return;

        if (FindVictim(ent, args.Invokers) is not { } victim)
        {
            args.Problem = Loc.GetString("blood-cult-offering-empty");
            return;
        }

        if (_mobState.IsDead(victim) || !HasComp<HumanoidProfileComponent>(victim) && !HasComp<BorgChassisComponent>(victim))
        {
            args.Incantation = SacrificeIncantation;
            Sacrifice(ent, victim, args.User, rule);
            return;
        }

        if (!CanConvert(ent, victim))
        {
            if (args.Invokers.Count < ent.Comp.SacrificeInvokers)
            {
                args.Problem = Loc.GetString(_rule.IsShielded(victim) ? "blood-cult-offering-shielded" : "blood-cult-offering-sacrifice-more",
                    ("name", Name(victim)),
                    ("count", ent.Comp.SacrificeInvokers - args.Invokers.Count));
                return;
            }

            args.Incantation = SacrificeIncantation;
            Sacrifice(ent, victim, args.User, rule);
            return;
        }

        if (args.Invokers.Count < ent.Comp.ConvertInvokers)
        {
            args.Problem = Loc.GetString("blood-cult-offering-convert-more", ("name", Name(victim)), ("count", ent.Comp.ConvertInvokers - args.Invokers.Count));
            return;
        }

        if (_rule.IsFull(rule))
            Imprison(ent, victim, args.User, args.Invokers, rule);
        else
            Convert(ent, victim, args.User, args.Invokers, rule);
    }

    private EntityUid? FindVictim(Entity<CultRuneOfferingComponent> ent, List<EntityUid> invokers)
    {
        EntityUid? found = null;
        _mobs.Clear();
        _lookup.GetEntitiesInRange(Transform(ent).Coordinates, ent.Comp.Range, _mobs);
        foreach (var mob in _mobs)
        {
            if (_cult.IsMember(mob) || invokers.Contains(mob) || HasComp<CultConstructComponent>(mob))
                continue;

            // Somebody brought back to life can be offered again
            if (_mobState.IsDead(mob) && HasComp<BloodCultSacrificedComponent>(mob))
                continue;

            // A person goes before a mouse that ran over the rune
            if (HasComp<HumanoidProfileComponent>(mob))
                return mob;

            found = mob;
        }

        return found;
    }

    /// <summary>
    /// Whether the cult can take over somebody's mind.
    /// </summary>
    public bool CanConvert(Entity<CultRuneOfferingComponent> ent, EntityUid victim)
    {
        if (!HasComp<HumanoidProfileComponent>(victim) || _rule.IsShielded(victim) || HasComp<BibleUserComponent>(victim))
            return false;

        if (!_mind.TryGetMind(victim, out var mindId, out var mind) || mind.UserId == null)
            return false;

        return !_jobs.MindTryGetJobId(mindId, out var job) || job == null || !ent.Comp.UnconvertibleJobs.Contains(job.Value);
    }

    private void Convert(Entity<CultRuneOfferingComponent> ent, EntityUid victim, EntityUid user, List<EntityUid> invokers, Entity<BloodCultRuleComponent> rule)
    {
        foreach (var cuffs in _cuffable.GetAllCuffs(victim).ToArray())
        {
            _cuffable.Uncuff(victim, null, cuffs);
        }

        _rule.AddCultist(victim, rule);
        _rule.CountSoul(victim, invokers, rule);

        _status.TryRemoveStatusEffect(victim, Muted);
        _stun.TryUpdateParalyzeDuration(victim, ent.Comp.ConvertParalysis);
        foreach (var group in HealedGroups)
        {
            if (_damageable.GetDamagePerGroup(victim).TryGetValue(group, out var damage) && damage > 0)
                _damageable.HealEvenly(victim, -damage * ent.Comp.ConvertHealing, group);
        }

        var gift = Spawn(ent.Comp.ConvertGift, Transform(victim).Coordinates);
        // The convert is still stunned, so the usual check would leave the gift on the floor
        _hands.PickupOrDrop(victim, gift, checkActionBlocker: false);

        _audio.PlayPvs(ent.Comp.Sound, ent);
        _popup.PopupEntity(Loc.GetString("blood-cult-offering-converted", ("name", Name(victim))), victim, PopupType.LargeCaution);
        _adminLog.Add(LogType.Mind, LogImpact.High, $"{ToPrettyString(user):player} converted {ToPrettyString(victim):target} to the blood cult");

        if (_mind.TryGetMind(victim, out _, out var mind) && _player.TryGetSessionById(mind.UserId, out var session))
            _antag.SendBriefing(session, Loc.GetString("blood-cult-role-greeting"), Color.Red, rule.Comp.GreetingSound);
    }

    private void Imprison(Entity<CultRuneOfferingComponent> ent, EntityUid victim, EntityUid user, List<EntityUid> invokers, Entity<BloodCultRuleComponent> rule)
    {
        var shackled = false;
        foreach (var cuffs in _cuffable.GetAllCuffs(victim).ToArray())
        {
            if (Prototype(cuffs)?.ID == ent.Comp.PrisonerShackles.Id)
                shackled = true;
            else
                _cuffable.Uncuff(victim, null, cuffs);
        }

        if (!shackled)
        {
            var shackles = Spawn(ent.Comp.PrisonerShackles, Transform(victim).Coordinates);
            if (!_cuffable.TryAddNewCuffs(victim, user, shackles))
                Del(shackles);
        }

        _rule.AddPrisoner(victim, rule);
        _rule.CountSoul(victim, invokers, rule);

        _audio.PlayPvs(ent.Comp.Sound, ent);
        _popup.PopupEntity(Loc.GetString("blood-cult-prisoner-shackled", ("name", Name(victim))), victim, PopupType.MediumCaution);
        _rule.Tell(victim, Loc.GetString("blood-cult-prisoner-self"));
        foreach (var invoker in invokers)
        {
            _rule.Tell(invoker, Loc.GetString("blood-cult-prisoner-invoker",
                ("name", Name(victim)),
                ("count", _rule.CountLiving(rule)),
                ("limit", rule.Comp.Limit)));
        }
    }

    private void Sacrifice(Entity<CultRuneOfferingComponent> ent, EntityUid victim, EntityUid user, Entity<BloodCultRuleComponent> rule)
    {
        var coords = Transform(ent).Coordinates;
        var person = HasComp<HumanoidProfileComponent>(victim) || HasComp<BorgChassisComponent>(victim);
        var hasMind = _mind.TryGetMind(victim, out var mindId, out var mind);

        _adminLog.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(user):player} sacrificed {ToPrettyString(victim):target} to Nar'Sie");
        _popup.PopupCoordinates(Loc.GetString("blood-cult-offering-sacrificed", ("name", Name(victim))), coords, PopupType.LargeCaution);
        _audio.PlayPvs(ent.Comp.Sound, coords);

        rule.Comp.Souls++;
        if (person)
        {
            rule.Comp.Sacrificed++;
            // Bodies from the morgue or a cloning pod have no mind and don't count as crew
            if (hasMind)
                _rule.AddDeed(user, CultDeed.CrewSacrificed);

            if (HasComp<CommandStaffComponent>(victim))
                _rule.AddDeed(user, CultDeed.CommandSacrificed);
        }
        else
        {
            _rule.AddDeed(user, CultDeed.AnimalSacrificed);
        }

        if (hasMind)
        {
            var shard = Spawn(ent.Comp.Shard, coords);
            _rule.AddMember(shard, rule);
            _mind.TransferTo(mindId, shard, true, mind: mind);
        }

        // The crew can still bring back somebody who left a body, so only animals are torn apart
        if (!person)
        {
            _gibbing.Gib(victim);
            return;
        }

        EnsureComp<BloodCultSacrificedComponent>(victim);
        if (!_mobState.IsDead(victim) && _threshold.TryGetDeadThreshold(victim, out var deadly))
            _damageable.TryChangeDamage(victim, new DamageSpecifier(ProtoMan.Index(SacrificeDamage), deadly.Value), true);
    }
}
