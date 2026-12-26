// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.BloodCult;
using Content.Shared._Polonium.BloodCult.Components;
using Content.Shared.Cuffs;
using Content.Shared.Database;
using Content.Shared.Item;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Robust.Shared.Map;

namespace Content.Server._Polonium.BloodCult;

/// <summary>
/// Runes that move people: teleportation and summoning.
/// </summary>
public sealed partial class BloodCultRuneSystem
{
    private readonly HashSet<EntityUid> _passengers = new();

    #region Teleport rune

    [SubscribeLocalEvent]
    private void OnTeleportInvoked(Entity<CultRuneTeleportComponent> ent, ref CultRuneInvokedEvent args)
    {
        var destinations = GetTeleportRunes(args.User, ent);
        if (destinations.Count == 0)
        {
            args.Problem = Loc.GetString("blood-cult-teleport-no-runes");
            return;
        }

        _ui.SetUiState(ent.Owner, BloodCultUiKey.Destination, new BloodCultDestinationState(destinations));
        _ui.OpenUi(ent.Owner, BloodCultUiKey.Destination, args.User);
    }

    private void OnTeleportNamed(Entity<CultRuneTeleportComponent> ent, ref BloodCultNameMessage args)
    {
        _ui.CloseUi(ent.Owner, BloodCultUiKey.Name, args.Actor);
        if (!_cult.IsMember(args.Actor))
            return;

        var name = args.Name.Trim();
        if (name.Length > CultRuneTeleportComponent.MaxNameLength)
            name = name[..CultRuneTeleportComponent.MaxNameLength];

        ent.Comp.Label = name;
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(args.Actor):player} named {ToPrettyString(ent):rune} \"{name}\"");
    }

    private void OnTeleportPicked(Entity<CultRuneTeleportComponent> ent, ref BloodCultDestinationMessage args)
    {
        _ui.CloseUi(ent.Owner, BloodCultUiKey.Destination, args.Actor);
        if (!_mobState.IsAlive(args.Actor)
            || !TryGetEntity(args.Destination, out var target)
            || target == ent.Owner
            || !IsOwnTeleportRune(args.Actor, target.Value))
        {
            return;
        }

        _passengers.Clear();
        _lookup.GetEntitiesInRange(Transform(ent).Coordinates, ent.Comp.Range, _passengers, LookupFlags.Dynamic | LookupFlags.Sundries);
        var destination = Transform(target.Value).Coordinates;
        var moved = false;
        foreach (var passenger in _passengers)
        {
            if (Transform(passenger).Anchored || !HasComp<MobStateComponent>(passenger) && !HasComp<ItemComponent>(passenger))
                continue;

            Teleport(passenger, destination);
            moved = true;
        }

        if (!moved)
        {
            _popup.PopupEntity(Loc.GetString("blood-cult-teleport-empty"), ent, args.Actor);
            return;
        }

        _adminLog.Add(LogType.Teleport, LogImpact.Medium, $"{ToPrettyString(args.Actor):player} used {ToPrettyString(ent):rune} to teleport to {ToPrettyString(target.Value):destination}");
    }

    /// <summary>
    /// Lists teleport runes of the user's cult.
    /// </summary>
    /// <param name="user">Somebody from the cult.</param>
    /// <param name="except">A rune to leave out.</param>
    public List<(NetEntity Entity, string Name)> GetTeleportRunes(EntityUid user, EntityUid? except = null)
    {
        var runes = new List<(NetEntity, string)>();
        var query = EntityQueryEnumerator<CultRuneTeleportComponent>();
        while (query.MoveNext(out var uid, out var rune))
        {
            if (uid == except || !IsOwnTeleportRune(user, uid))
                continue;

            var name = rune.Label.Length > 0 ? rune.Label : Loc.GetString("blood-cult-teleport-unnamed");
            runes.Add((GetNetEntity(uid), Loc.GetString("blood-cult-teleport-entry", ("name", name), ("location", GetLocation(uid)))));
        }

        return runes;
    }

    /// <summary>
    /// Whether an entity is a teleport rune drawn by the user's cult.
    /// </summary>
    public bool IsOwnTeleportRune(EntityUid user, EntityUid rune)
    {
        return _rule.TryGetRule(user, out var rule)
            && HasComp<CultRuneTeleportComponent>(rune)
            && TryComp<CultBloodComponent>(rune, out var blood)
            && blood.Rule == rule.Owner;
    }

    #endregion

    #region Summoning rune

    [SubscribeLocalEvent]
    private void OnSummonInvoked(Entity<CultRuneSummonComponent> ent, ref CultRuneInvokedEvent args)
    {
        var cultists = new List<(NetEntity, string)>();
        var query = EntityQueryEnumerator<BloodCultistComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            if (!args.Invokers.Contains(uid) && IsSameCult(args.User, uid) && !_mobState.IsDead(uid))
                cultists.Add((GetNetEntity(uid), Name(uid)));
        }

        if (cultists.Count == 0)
        {
            args.Problem = Loc.GetString("blood-cult-summon-nobody");
            return;
        }

        _ui.SetUiState(ent.Owner, BloodCultUiKey.Destination, new BloodCultDestinationState(cultists));
        _ui.OpenUi(ent.Owner, BloodCultUiKey.Destination, args.User);
    }

    private void OnSummonPicked(Entity<CultRuneSummonComponent> ent, ref BloodCultDestinationMessage args)
    {
        _ui.CloseUi(ent.Owner, BloodCultUiKey.Destination, args.Actor);
        if (!TryGetEntity(args.Destination, out var target)
            || !_cult.IsCultist(target.Value)
            || !IsSameCult(args.Actor, target.Value)
            || !TryComp<CultRuneComponent>(ent, out var rune)
            || GetInvokers((ent, rune), args.Actor).Count < rune.RequiredInvokers)
        {
            return;
        }

        if (GetSummonProblem(ent, target.Value) is { } problem)
        {
            _popup.PopupEntity(problem, ent, args.Actor, PopupType.MediumCaution);
            return;
        }

        Teleport(target.Value, Transform(ent).Coordinates);
        _adminLog.Add(LogType.Teleport, LogImpact.Medium, $"{ToPrettyString(args.Actor):player} summoned {ToPrettyString(target.Value):target} with {ToPrettyString(ent):rune}");
    }

    private string? GetSummonProblem(EntityUid rune, EntityUid target)
    {
        if (_mobState.IsDead(target))
            return Loc.GetString("blood-cult-summon-dead", ("name", Name(target)));

        if (_cuffable.IsCuffed(target))
            return Loc.GetString("blood-cult-summon-cuffed", ("name", Name(target)));

        if (Transform(target).MapID != Transform(rune).MapID)
            return Loc.GetString("blood-cult-summon-far", ("name", Name(target)));

        return null;
    }

    private bool IsSameCult(EntityUid user, EntityUid other)
    {
        return _rule.TryGetRule(user, out var rule) && _rule.TryGetRule(other, out var otherRule) && rule.Owner == otherRule.Owner;
    }

    #endregion
}
