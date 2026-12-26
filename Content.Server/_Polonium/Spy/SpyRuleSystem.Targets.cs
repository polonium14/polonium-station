using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Server.Station.Systems;
using Content.Shared._Polonium.Spy;
using Content.Shared._Shitmed.Body;
using Content.Shared.Access.Systems;
using Content.Shared.Body;
using Content.Shared.Humanoid;
using Content.Shared.Inventory;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Objectives.Components;
using Content.Shared.PDA;
using Content.Shared.Pinpointer;
using Content.Shared.Roles;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Spy;

/// <summary>
/// Finds the exact target for each kind of bounty. Runs only when the list is refreshed.
/// </summary>
public sealed partial class SpyRuleSystem
{
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private NavMapSystem _navMap = default!;
    [Dependency] private SharedIdCardSystem _idCard = default!;
    [Dependency] private ServerStationSystem _station = default!;

    private const string IdSlot = "id";

    private static readonly EntProtoId PhotoIcon = "PoloniumCamera";

    /// <summary>
    /// Machines on the station that bounties can be for. Exists only while a list is being made.
    /// </summary>
    private Dictionary<string, List<EntityUid>>? _machines;

    private SpyBounty? CreateBounty(Entity<SpyRuleComponent> ent, SpyBountyPrototype proto)
    {
        return proto.Target switch
        {
            SpyItemTarget target => CreateItemBounty(proto, target),
            SpyMachineTarget target => CreateMachineBounty(proto, target),
            SpyIdCardTarget => CreateIdCardBounty(ent, proto),
            SpyPdaTarget => CreatePdaBounty(ent, proto),
            SpyOrganTarget target => CreateOrganBounty(ent, proto, target),
            SpyPhotoTarget target => CreatePhotoBounty(ent, proto, target),
            _ => throw new NotImplementedException($"Unknown spy bounty target {proto.Target.GetType()}"),
        };
    }

    private SpyBounty? CreateItemBounty(SpyBountyPrototype proto, SpyItemTarget target)
    {
        var groupId = _random.Pick(target.Groups);

        var exists = false;
        var query = EntityQueryEnumerator<StealTargetComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var steal, out var xform))
        {
            if (!steal.StealGroup.Contains(groupId) || IsPlayer(uid) || _station.GetOwningStation(uid, xform) == null)
                continue;

            exists = true;
            break;
        }

        if (!exists)
            return null;

        var group = ProtoMan.Index(groupId);
        var name = Loc.GetString(group.Name);
        return new SpyBounty
        {
            Proto = proto,
            Name = Loc.GetString("spy-bounty-item-name", ("item", name)),
            Description = Loc.GetString("spy-bounty-item-desc", ("item", name)),
            Icon = group.Sprite,
            Keys = [$"group:{groupId}"],
            Group = groupId,
        };
    }

    private SpyBounty? CreateMachineBounty(SpyBountyPrototype proto, SpyMachineTarget target)
    {
        var machineId = _random.Pick(target.Machines);

        var found = new List<(EntityUid Uid, Entity<NavMapBeaconComponent> Beacon)>();
        foreach (var uid in (_machines ??= FindMachines()).GetValueOrDefault(machineId.Id) ?? [])
        {
            if (_navMap.TryGetNearestBeacon(uid, out var beacon, out _))
                found.Add((uid, beacon.Value));
        }

        if (found.Count == 0)
            return null;

        var place = _random.Pick(found).Beacon;
        var machine = ProtoMan.Index(machineId);
        return new SpyBounty
        {
            Proto = proto,
            Name = Loc.GetString("spy-bounty-machine-name", ("machine", machine.Name)),
            Description = Loc.GetString("spy-bounty-machine-desc", ("machine", machine.Name), ("place", place.Comp.Text ?? string.Empty)),
            IconEntity = machineId,
            Keys = [$"machine:{machineId}", $"place:{place.Owner}"],
            Entities = found.Where(pair => pair.Beacon.Owner == place.Owner).Select(pair => pair.Uid).ToHashSet(),
        };
    }

    /// <summary>
    /// Machines have no component in common, so this goes through every entity, but only once per list.
    /// </summary>
    private Dictionary<string, List<EntityUid>> FindMachines()
    {
        var machines = new Dictionary<string, List<EntityUid>>();
        foreach (var proto in ProtoMan.EnumeratePrototypes<SpyBountyPrototype>())
        {
            if (proto.Target is not SpyMachineTarget target)
                continue;

            foreach (var machine in target.Machines)
            {
                machines.TryAdd(machine.Id, []);
            }
        }

        var query = EntityQueryEnumerator<MetaDataComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var meta, out var xform))
        {
            if (meta.EntityPrototype is { } proto &&
                machines.TryGetValue(proto.ID, out var found) &&
                !IsPlayer(uid) &&
                _station.GetOwningStation(uid, xform) != null)
                found.Add(uid);
        }

        return machines;
    }

    private SpyBounty? CreateIdCardBounty(Entity<SpyRuleComponent> ent, SpyBountyPrototype proto)
    {
        if (!TryPickPerson(ent, out var person, out var mind) || !_idCard.TryGetIdCardFromInventorySlot(person.Value, out var card))
            return null;

        return CreateBelongingBounty(proto, card.Value, person.Value, mind.Value);
    }

    private SpyBounty? CreatePdaBounty(Entity<SpyRuleComponent> ent, SpyBountyPrototype proto)
    {
        if (!TryPickPerson(ent, out var person, out var mind) ||
            !_inventory.TryGetSlotEntity(person.Value, IdSlot, out var pda) ||
            !HasComp<PdaComponent>(pda))
            return null;

        return CreateBelongingBounty(proto, pda.Value, person.Value, mind.Value);
    }

    private SpyBounty CreateBelongingBounty(SpyBountyPrototype proto, EntityUid item, EntityUid person, EntityUid mind)
    {
        return new SpyBounty
        {
            Proto = proto,
            Name = Loc.GetString("spy-bounty-belonging-name", ("item", Name(item)), ("person", Name(person))),
            Description = Loc.GetString("spy-bounty-belonging-desc", ("person", Name(person)), ("job", GetJobName(mind))),
            IconEntity = Prototype(item)?.ID,
            Keys = [$"person:{mind}"],
            Entities = [item],
            Person = person,
            PersonMind = mind,
        };
    }

    private SpyBounty? CreateOrganBounty(Entity<SpyRuleComponent> ent, SpyBountyPrototype proto, SpyOrganTarget target)
    {
        var category = _random.Pick(target.Organs);
        if (!TryPickPerson(ent, out var person, out var mind) ||
            !TryComp<BodyComponent>(person, out var body) ||
            !LimbTargetMap.TryGetOrganByCategory(EntityManager, body, category, out var organ))
            return null;

        return new SpyBounty
        {
            Proto = proto,
            Name = Loc.GetString("spy-bounty-organ-name", ("organ", Name(organ)), ("person", Name(person.Value))),
            Description = Loc.GetString("spy-bounty-organ-desc", ("person", Name(person.Value)), ("job", GetJobName(mind.Value))),
            IconEntity = Prototype(organ)?.ID,
            Keys = [$"person:{mind}"],
            Entities = [organ],
            Person = person,
            PersonMind = mind,
        };
    }

    private SpyBounty? CreatePhotoBounty(Entity<SpyRuleComponent> ent, SpyBountyPrototype proto, SpyPhotoTarget target)
    {
        if (!TryPickPerson(ent, out var person, out var mind))
            return null;

        SpyPhotoPlace? place = null;
        if (target.Places.Count > 0)
        {
            if (!_job.MindTryGetJobId(mind.Value, out var job) ||
                job is not { } jobId ||
                !_job.TryGetAllDepartments(jobId, out var departments))
                return null;

            place = target.Places.FirstOrDefault(entry => departments.Any(department => department.ID == entry.Department.Id));
            if (place == null || !StationHasBeacon(place.Beacon))
                return null;
        }

        var name = Name(person.Value);
        return new SpyBounty
        {
            Proto = proto,
            Name = Loc.GetString("spy-bounty-photo-name", ("person", name)),
            Description = place == null
                ? Loc.GetString("spy-bounty-photo-desc", ("person", name), ("job", GetJobName(mind.Value)))
                : Loc.GetString("spy-bounty-photo-place-desc", ("person", name), ("job", GetJobName(mind.Value)), ("place", Loc.GetString(place.Name))),
            IconEntity = PhotoIcon,
            Keys = [$"person:{mind}"],
            Person = person,
            PersonMind = mind,
            IsPhoto = true,
            PhotoBeacon = place?.Beacon,
        };
    }

    /// <summary>
    /// Draws a living crew member with a player behind them.
    /// </summary>
    private bool TryPickPerson(
        Entity<SpyRuleComponent> ent,
        [NotNullWhen(true)] out EntityUid? person,
        [NotNullWhen(true)] out EntityUid? mind)
    {
        person = null;
        mind = null;

        var people = new List<(EntityUid Person, EntityUid Mind)>();
        var query = EntityQueryEnumerator<ActorComponent, HumanoidProfileComponent, MindContainerComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out _, out var container, out var xform))
        {
            if (container.Mind is not { } mindId ||
                !_job.MindTryGetJobId(mindId, out var job) || job == null ||
                !_mobState.IsAlive(uid) ||
                _station.GetOwningStation(uid, xform) == null)
                continue;

            // Nobody can claim a bounty on themselves, so a lone spy would get one that cannot be done.
            if (ent.Comp.Spies.All(spy => spy == mindId))
                continue;

            people.Add((uid, mindId));
        }

        if (people.Count == 0)
            return false;

        var picked = _random.Pick(people);
        person = picked.Person;
        mind = picked.Mind;
        return true;
    }

    private bool StationHasBeacon(EntProtoId beacon)
    {
        var query = EntityQueryEnumerator<ConfigurableNavMapBeaconComponent, NavMapBeaconComponent, MetaDataComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var navBeacon, out var meta, out var xform))
        {
            if (navBeacon.Enabled &&
                navBeacon.Text != null &&
                IsBeacon(meta.EntityPrototype?.ID, beacon) &&
                _station.GetOwningStation(uid, xform) != null)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Whether a beacon is the wanted one or inherits from it, so that "Security" also covers the brig and the armory.
    /// </summary>
    public bool IsBeacon(EntProtoId? beacon, EntProtoId wanted)
    {
        return beacon is { } id &&
               ProtoMan.HasIndex(id) &&
               ProtoMan.EnumerateParents<EntityPrototype>(id, includeSelf: true).Any(parent => parent.ID == wanted.Id);
    }

    private bool IsPlayer(EntityUid uid)
    {
        return TryComp<MindContainerComponent>(uid, out var mind) && mind.HasMind;
    }

    private string GetJobName(EntityUid mind)
    {
        return _job.MindTryGetJobName(mind);
    }
}
