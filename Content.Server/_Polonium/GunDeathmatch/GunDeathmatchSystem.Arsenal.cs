using System.Linq;
using Content.Shared._Polonium.GunDeathmatch;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.DoAfter;
using Content.Shared.Hands;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction.Components;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Power.Components;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Weapons.Ranged.Systems;
using Content.Shared.Wieldable;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.GunDeathmatch;

public sealed partial class GunDeathmatchSystem
{
    [Dependency] private ItemSlotsSystem _slots = default!;
    [Dependency] private ItemToggleSystem _toggle = default!;
    [Dependency] private SharedBatterySystem _battery = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedGunSystem _gun = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedWieldableSystem _wieldable = default!;

    private static readonly EntProtoId ReloadAction = "ActionGunDeathmatchReload";

    private void InitializeArsenal()
    {
        SubscribeLocalEvent<GunDeathmatchBodyComponent, GunDeathmatchReloadActionEvent>(OnReloadAction);
        SubscribeLocalEvent<GunDeathmatchBodyComponent, GunDeathmatchReloadDoAfterEvent>(OnReloaded);
        SubscribeLocalEvent<GunDeathmatchWeaponComponent, GunShotEvent>(OnShot);
        SubscribeLocalEvent<GunDeathmatchWeaponComponent, OnEmptyGunShotEvent>(OnEmptyShot);
        SubscribeLocalEvent<GunDeathmatchWeaponComponent, GotUnequippedHandEvent>(OnLeftHand);
    }

    private void UpdateArsenal(Entity<GunDeathmatchRuleComponent, GunDeathmatchMatchComponent> match)
    {
        foreach (var contestant in match.Comp1.Contestants.Values)
        {
            if (contestant.Body is not { } uid || !IsFighting(uid) || !TryComp<GunDeathmatchBodyComponent>(uid, out var body))
                continue;

            if (body.NeedsWeapon && (Timing.CurTime >= body.WeaponDeadline || Timing.CurTime >= body.FoughtAt + match.Comp1.WeaponCalm))
                GiveStep((uid, body), match.Comp2, contestant);
            else if (body.NextThrown is { } time && time <= Timing.CurTime)
                GiveThrown((uid, body), GetLadder(match.Comp2));
        }
    }

    /// <summary>
    /// Takes the weapons of the previous step away and puts those of the current one into the hands, ready to use.
    /// </summary>
    private void GiveStep(Entity<GunDeathmatchBodyComponent> body, GunDeathmatchMatchComponent match, GunDeathmatchContestant contestant)
    {
        var level = contestant.Level;
        var ladder = GetLadder(match);
        body.Comp.NeedsWeapon = false;
        _doAfter.Cancel(body.Comp.Reload);
        body.Comp.Reload = null;

        if (body.Comp.Step is { } previous)
            EntityManager.RemoveComponents(body, previous.FighterComponents);

        foreach (var held in _hands.EnumerateHeld(body.Owner).ToList())
        {
            if (HasComp<GunDeathmatchWeaponComponent>(held))
                Del(held);
        }

        var step = ladder.GetStep(level);
        body.Comp.Step = step;
        body.Comp.StepWeapon = GetWeapon(match, contestant);
        body.Comp.Weapon = null;
        body.Comp.ThrownLeft = step.Thrown?.Count;
        body.Comp.NextThrown = null;
        EntityManager.AddComponents(body, step.FighterComponents);

        if (step.Thrown?.Weapon != body.Comp.StepWeapon)
            GiveWeapon(body, level == ladder.LastLevel ? null : ladder.KnifeComponents);

        GiveThrown(body, ladder);
    }

    private static EntProtoId GetWeapon(GunDeathmatchMatchComponent match, GunDeathmatchContestant contestant)
    {
        return GetWeapon(match, contestant.Level, contestant.Side.Team?.ID);
    }

    /// <summary>
    /// The level has changed. A lone fighter gets the new weapon at once, a member of a team as soon as it does not interrupt a fight.
    /// </summary>
    private void QueueWeapon(GunDeathmatchRuleComponent rule, GunDeathmatchContestant contestant)
    {
        if (contestant.Body is not { } uid || !IsFighting(uid) || !TryComp<GunDeathmatchBodyComponent>(uid, out var body) || body.NeedsWeapon)
            return;

        body.NeedsWeapon = true;
        body.WeaponDeadline = contestant.Side.Team == null ? TimeSpan.Zero : Timing.CurTime + rule.WeaponPatience;
    }

    private void GiveWeapon(Entity<GunDeathmatchBodyComponent> body, ComponentRegistry? knife)
    {
        if (body.Comp.StepWeapon is not { } drawn || PutInHand(body, drawn, knife, thrown: false) is not { } weapon)
            return;

        body.Comp.Weapon = weapon;
        EnsureComp<UnremoveableComponent>(weapon);
        if (TryComp<ItemSlotsComponent>(weapon, out var slots))
            _slots.SetLock((weapon, slots), SharedGunSystem.MagazineSlot, true);

        Chamber(weapon);
        _wieldable.TryWield(weapon, body);
        _toggle.TryActivate(weapon, body, showPopup: false);
    }

    private void GiveThrown(Entity<GunDeathmatchBodyComponent> body, GunDeathmatchLadderPrototype ladder)
    {
        body.Comp.NextThrown = null;
        if (body.Comp.Step?.Thrown is not { } thrown || body.Comp.ThrownLeft <= 0)
            return;

        if (PutInHand(body, thrown.Weapon, ladder.KnifeComponents, thrown: true) != null)
            body.Comp.ThrownLeft--;
        else
            body.Comp.NextThrown = Timing.CurTime + thrown.Delay;
    }

    private EntityUid? PutInHand(Entity<GunDeathmatchBodyComponent> body, EntProtoId proto, ComponentRegistry? knife, bool thrown)
    {
        var item = SpawnAtPosition(proto, Transform(body).Coordinates);
        if (knife != null)
            EntityManager.AddComponents(item, knife);

        var weapon = EnsureComp<GunDeathmatchWeaponComponent>(item);
        weapon.Fighter = body;
        weapon.Knife = knife != null;
        weapon.Thrown = thrown;

        if (_hands.TryPickupAnyHand(body, item, checkActionBlocker: false, animate: false))
            return item;

        Del(item);
        return null;
    }

    private void OnLeftHand(Entity<GunDeathmatchWeaponComponent> ent, ref GotUnequippedHandEvent args)
    {
        if (!ent.Comp.Thrown || Terminating(ent) || !TryGetMatch(out var match))
            return;

        // It may end up in a wall or a body, where nothing else would clean it up.
        AddLitter(ent, match.Value.Comp1.TrashTime);

        if (!TryComp<GunDeathmatchBodyComponent>(ent.Comp.Fighter, out var body) || body.Step?.Thrown is not { } thrown)
            return;

        body.FoughtAt = Timing.CurTime;
        if (TryComp<GunDeathmatchFighterComponent>(ent.Comp.Fighter, out var fighter))
            EndProtection((ent.Comp.Fighter.Value, fighter));

        if (body.ThrownLeft is null or > 0)
            body.NextThrown = Timing.CurTime + thrown.Delay;
    }

    private void OnShot(Entity<GunDeathmatchWeaponComponent> ent, ref GunShotEvent args)
    {
        if (!TryComp<GunDeathmatchBodyComponent>(ent.Comp.Fighter, out var body))
            return;

        body.FoughtAt = Timing.CurTime;

        // Shooting goes before reloading, otherwise a reload could be started ahead of time and never lose a shot.
        _doAfter.Cancel(body.Reload);
        body.Reload = null;

        if (GetRounds(ent) == 0)
            StartReload((ent.Comp.Fighter.Value, body));
    }

    private void OnEmptyShot(Entity<GunDeathmatchWeaponComponent> ent, ref OnEmptyGunShotEvent args)
    {
        if (TryComp<GunDeathmatchBodyComponent>(ent.Comp.Fighter, out var body))
            StartReload((ent.Comp.Fighter.Value, body));
    }

    private void OnReloadAction(Entity<GunDeathmatchBodyComponent> ent, ref GunDeathmatchReloadActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        StartReload(ent);
    }

    private void StartReload(Entity<GunDeathmatchBodyComponent> body)
    {
        // There is no point in filling up a weapon that is about to be replaced.
        if (body.Comp.NeedsWeapon)
        {
            body.Comp.WeaponDeadline = TimeSpan.Zero;
            return;
        }

        if (body.Comp.Weapon is not { } weapon
            || body.Comp.Step is not { } step
            || !IsFighting(body)
            || !HasComp<GunComponent>(weapon)
            || _doAfter.IsRunning(body.Comp.Reload)
            || GetRounds(weapon) >= _gun.GetAmmoCapacity(weapon))
            return;

        var args = new DoAfterArgs(EntityManager, body, step.ReloadTime, new GunDeathmatchReloadDoAfterEvent(), body, used: weapon)
        {
            NeedHand = false,
            BreakOnMove = false,
            BreakOnWeightlessMove = false,
            BreakOnDamage = false,
            BreakOnHandChange = false,
            BreakOnDropItem = false,
            RequireCanInteract = false,
        };
        _doAfter.TryStartDoAfter(args, out body.Comp.Reload);
    }

    private void OnReloaded(Entity<GunDeathmatchBodyComponent> ent, ref GunDeathmatchReloadDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || ent.Comp.Weapon is not { } weapon || args.Used != weapon)
            return;

        args.Handled = true;
        ent.Comp.Reload = null;
        Refill(ent, weapon);
    }

    private void Refill(Entity<GunDeathmatchBodyComponent> body, EntityUid weapon)
    {
        if (TryComp<ItemSlotsComponent>(weapon, out var slots)
            && _slots.TryGetSlot((weapon, slots), SharedGunSystem.MagazineSlot, out var slot)
            && slot.ContainerSlot is { } magazine)
        {
            if (slot.Item is { } old)
            {
                _containers.Remove(old, magazine, force: true);
                EnsureComp<GunDeathmatchWeaponComponent>(old).Fighter = body;
            }

            if (slot.StartingItem != null)
                _containers.Insert(SpawnAtPosition(slot.StartingItem, Transform(weapon).Coordinates), magazine);

            _audio.PlayPvs(slot.InsertSound, weapon);
            Chamber(weapon);
        }
        else if (TryComp<BallisticAmmoProviderComponent>(weapon, out var ballistic))
        {
            _gun.SetBallisticUnspawned((weapon, ballistic), ballistic.Capacity - ballistic.Container.ContainedEntities.Count);
            _audio.PlayPvs(ballistic.SoundInsert, weapon);
        }
        else if (TryComp<BatteryComponent>(weapon, out var battery))
        {
            _battery.SetCharge((weapon, battery), battery.MaxCharge);
        }
        else if (TryComp<RevolverAmmoProviderComponent>(weapon, out var revolver))
        {
            // Rounds go into a cylinder one by one, so a fresh revolver takes the place of the emptied one.
            _gun.EmptyRevolver((weapon, revolver));
            _audio.PlayPvs(revolver.SoundInsert, body);
            body.Comp.NeedsWeapon = true;
            body.Comp.WeaponDeadline = TimeSpan.Zero;
        }
    }

    private int GetRounds(EntityUid weapon)
    {
        // The gun system counts the spent cases of a revolver as well.
        return TryComp<RevolverAmmoProviderComponent>(weapon, out var revolver)
            ? revolver.Chambers.Count(loaded => loaded == true)
            : _gun.GetAmmoCount(weapon);
    }

    private void Chamber(EntityUid weapon)
    {
        if (!TryComp<ChamberMagazineAmmoProviderComponent>(weapon, out var chamber))
            return;

        // Closing the bolt loads a round as well. Some guns come with a round in and the bolt open.
        if (chamber.BoltClosed == false)
            _gun.SetBoltClosed(weapon, chamber, true);
        else if (_gun.GetChamberEntity(weapon) == null)
            _gun.UseChambered(weapon, chamber);
    }
}
