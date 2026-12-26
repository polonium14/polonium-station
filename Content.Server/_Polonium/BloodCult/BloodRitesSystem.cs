// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Server.Administration.Logs;
using Content.Server.Popups;
using Content.Shared._Polonium.BloodCult;
using Content.Shared._Polonium.BloodCult.Components;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Fluids.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Robust.Server.Audio;
using Robust.Server.GameObjects;

namespace Content.Server._Polonium.BloodCult;

/// <summary>
/// The blood rites spell: draining blood, healing cultists with it and turning it into items.
/// </summary>
public sealed partial class BloodRitesSystem : EntitySystem
{
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private BloodstreamSystem _bloodstream = default!;
    [Dependency] private BloodCultGearSystem _gear = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private SharedBloodCultSystem _cult = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private readonly HashSet<Entity<PuddleComponent>> _puddles = new();

    public override void Initialize()
    {
        base.Initialize();

        Subs.BuiEvents<BloodRitesAuraComponent>(BloodCultUiKey.Pick, subs =>
        {
            subs.Event<BloodCultPickMessage>(OnCraftPicked);
        });
    }

    [SubscribeLocalEvent]
    private void OnAuraExamined(Entity<BloodRitesAuraComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString("blood-cult-rites-stored", ("amount", ent.Comp.StoredBlood)));
    }

    [SubscribeLocalEvent]
    private void OnOrbExamined(Entity<BloodOrbComponent> ent, ref ExaminedEvent args)
    {
        if (_cult.CanRead(args.Examiner))
            args.PushMarkup(Loc.GetString("blood-cult-rites-stored", ("amount", ent.Comp.StoredBlood)));
    }

    #region Draining

    [SubscribeLocalEvent]
    private void OnInteract(Entity<BloodRitesAuraComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target || !_cult.IsCultist(args.User))
            return;

        if (TryComp<BloodOrbComponent>(target, out var orb))
        {
            args.Handled = true;
            DrainOrb(ent, (target, orb), args.User);
        }
        else if (HasComp<PuddleComponent>(target))
        {
            args.Handled = true;
            DrainPuddles(ent, target, args.User);
        }
        else if (_cult.IsCultist(target))
        {
            args.Handled = true;
            Heal(ent, target, args.User);
        }
        else if (HasComp<BloodstreamComponent>(target))
        {
            args.Handled = true;
            _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, args.User, ent.Comp.DrainTime, new BloodRitesDrainDoAfterEvent(), ent, target, ent)
            {
                BreakOnMove = true,
                BreakOnDamage = true,
                NeedHand = true,
            });
        }
    }

    private void DrainOrb(Entity<BloodRitesAuraComponent> ent, Entity<BloodOrbComponent> orb, EntityUid user)
    {
        AddBlood(ent, user, orb.Comp.StoredBlood);
        QueueDel(orb);
    }

    private void DrainPuddles(Entity<BloodRitesAuraComponent> ent, EntityUid target, EntityUid user)
    {
        var reagents = ent.Comp.Reagents.ToArray();
        var drained = FixedPoint2.Zero;
        _puddles.Clear();
        _lookup.GetEntitiesInRange(Transform(target).Coordinates, ent.Comp.PuddleRange, _puddles);
        foreach (var puddle in _puddles)
        {
            if (drained >= ent.Comp.DrainAmount)
                break;

            if (!_solution.ResolveSolution(puddle.Owner, puddle.Comp.SolutionName, ref puddle.Comp.Solution, out var solution))
                continue;

            var blood = solution.SplitSolutionWithOnly(ent.Comp.DrainAmount - drained, reagents);
            if (blood.Volume <= 0)
                continue;

            drained += blood.Volume;
            Spawn(ent.Comp.DrainEffect, Transform(puddle).Coordinates);
            _solution.UpdateChemicals(puddle.Comp.Solution.Value);
        }

        if (drained > 0)
            AddBlood(ent, user, drained);
        else
            _popup.PopupEntity(Loc.GetString("blood-cult-rites-no-blood"), target, user);
    }

    [SubscribeLocalEvent]
    private void OnBodyDrained(Entity<BloodRitesAuraComponent> ent, ref BloodRitesDrainDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Target is not { } target || !TryComp<BloodstreamComponent>(target, out var bloodstream))
            return;

        args.Handled = true;
        var before = GetBlood((target, bloodstream));
        _bloodstream.TryModifyBloodLevel((target, bloodstream), -ent.Comp.DrainAmount);
        var drained = before - GetBlood((target, bloodstream));
        if (drained <= 0)
        {
            _popup.PopupEntity(Loc.GetString("blood-cult-rites-no-blood"), target, args.User);
            return;
        }

        AddBlood(ent, args.User, drained);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(args.User):player} drained {drained}u of blood from {ToPrettyString(target):target}");
    }

    private FixedPoint2 GetBlood(Entity<BloodstreamComponent> ent)
    {
        return _solution.ResolveSolution(ent.Owner, ent.Comp.BloodSolutionName, ref ent.Comp.BloodSolution, out var solution)
            ? solution.Volume
            : FixedPoint2.Zero;
    }

    private void AddBlood(Entity<BloodRitesAuraComponent> ent, EntityUid user, FixedPoint2 amount)
    {
        ent.Comp.StoredBlood += amount;
        Dirty(ent);
        _audio.PlayPvs(ent.Comp.DrainSound, user);
        _popup.PopupEntity(Loc.GetString("blood-cult-rites-drained", ("amount", amount), ("total", ent.Comp.StoredBlood)), user, user);
    }

    #endregion

    #region Healing

    private void Heal(Entity<BloodRitesAuraComponent> ent, EntityUid target, EntityUid user)
    {
        if (_mobState.IsDead(target))
        {
            _popup.PopupEntity(Loc.GetString("blood-cult-rites-heal-dead"), target, user);
            return;
        }

        if (ent.Comp.StoredBlood <= 0)
        {
            _popup.PopupEntity(Loc.GetString("blood-cult-rites-empty"), target, user, PopupType.SmallCaution);
            return;
        }

        var multiplier = target == user ? ent.Comp.SelfMultiplier : 1f;
        var healed = RestoreBlood(ent, target, multiplier);
        var damage = _damageable.GetTotalDamage(target);
        var amount = FixedPoint2.Min(damage, ent.Comp.StoredBlood / (ent.Comp.HealCost * multiplier));
        if (amount > 0)
        {
            _damageable.HealEvenly(target, -amount, origin: user);
            ent.Comp.StoredBlood = FixedPoint2.Max(0, ent.Comp.StoredBlood - amount * ent.Comp.HealCost * multiplier);
            healed = true;
        }

        Dirty(ent);
        if (!healed)
        {
            _popup.PopupEntity(Loc.GetString("blood-cult-rites-healthy"), target, user);
            return;
        }

        _audio.PlayPvs(ent.Comp.DrainSound, target);
        _popup.PopupEntity(Loc.GetString("blood-cult-rites-healed", ("name", Name(target))), target, user);
    }

    private bool RestoreBlood(Entity<BloodRitesAuraComponent> ent, EntityUid target, float multiplier)
    {
        if (!TryComp<BloodstreamComponent>(target, out var bloodstream))
            return false;

        var missing = bloodstream.BloodReferenceSolution.Volume - GetBlood((target, bloodstream));
        var amount = FixedPoint2.Min(missing, ent.Comp.StoredBlood / (ent.Comp.BloodCost * multiplier));
        if (amount <= 0)
            return false;

        _bloodstream.TryModifyBleedAmount((target, bloodstream), -bloodstream.BleedAmount);
        _bloodstream.TryModifyBloodLevel((target, bloodstream), amount);
        ent.Comp.StoredBlood = FixedPoint2.Max(0, ent.Comp.StoredBlood - amount * ent.Comp.BloodCost * multiplier);
        return true;
    }

    #endregion

    #region Crafting

    [SubscribeLocalEvent(after: [typeof(SharedBloodCultSystem)])]
    private void OnUse(Entity<BloodRitesAuraComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled || !_cult.IsCultist(args.User))
            return;

        args.Handled = true;
        var entries = ent.Comp.Crafts
            .OrderBy(craft => craft.Value)
            .Select(craft => new BloodCultPickEntry(craft.Key, craft.Key, Loc.GetString("blood-cult-rites-cost", ("amount", craft.Value))))
            .ToList();
        _ui.SetUiState(ent.Owner, BloodCultUiKey.Pick, new BloodCultPickState(entries));
        _ui.OpenUi(ent.Owner, BloodCultUiKey.Pick, args.User);
    }

    private void OnCraftPicked(Entity<BloodRitesAuraComponent> ent, ref BloodCultPickMessage args)
    {
        var user = args.Actor;
        _ui.CloseUi(ent.Owner, BloodCultUiKey.Pick, user);
        if (!ent.Comp.Crafts.TryGetValue(args.Id, out var cost) || !_hands.IsHolding(user, ent))
            return;

        if (ent.Comp.StoredBlood < cost)
        {
            _popup.PopupEntity(Loc.GetString("blood-cult-rites-not-enough", ("amount", cost)), user, user);
            return;
        }

        var item = Spawn(args.Id, Transform(user).Coordinates);
        ent.Comp.StoredBlood -= cost;
        if (TryComp<BloodOrbComponent>(item, out var orb))
        {
            // The orb takes everything, so blood can be handed over to another cultist
            orb.StoredBlood = ent.Comp.StoredBlood + cost;
            ent.Comp.StoredBlood = 0;
            Dirty(item, orb);
        }
        else if (TryComp<BloodCultSpellsComponent>(user, out var spells))
        {
            spells.StoredBlood += ent.Comp.StoredBlood;
        }

        _gear.BindSpear(item, user);
        Del(ent);
        _hands.PickupOrDrop(user, item);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(user):player} created {ToPrettyString(item):item} with blood rites");
    }

    #endregion
}
