using System.Diagnostics.CodeAnalysis;
using Content.Server.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction.Events;
using Content.Shared.Inventory;
using Content.Shared.Mind;
using Content.Shared.Objectives.Components;
using Content.Shared.Popups;
using Content.Shared.Storage;
using Content.Shared.Storage.EntitySystems;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Objectives.Traitor;

/// <summary>
/// Hands out objective equipment and keeps track of which objective it belongs to.
/// </summary>
public sealed partial class ObjectiveItemSystem : EntitySystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStorageSystem _storage = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GiveObjectiveItemsComponent, ObjectiveAfterAssignEvent>(OnAfterAssign);
        SubscribeLocalEvent<ObjectiveDeployerComponent, UseInHandEvent>(OnDeploy);
    }

    private void OnAfterAssign(Entity<GiveObjectiveItemsComponent> ent, ref ObjectiveAfterAssignEvent args)
    {
        if (args.Mind.OwnedEntity is not { } body)
            return;

        foreach (var item in ent.Comp.Items)
        {
            GiveItem(body, item, ent);
        }
    }

    private void OnDeploy(Entity<ObjectiveDeployerComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        var deployed = SpawnAtPosition(ent.Comp.Prototype, Transform(args.User).Coordinates);
        if (TryComp<ObjectiveItemComponent>(ent, out var link))
            Link(deployed, link.Objective);

        _popup.PopupEntity(Loc.GetString("traitor-objective-deployer-used", ("item", deployed)), deployed, args.User);
        _adminLog.Add(LogType.EntitySpawn, LogImpact.High,
            $"{ToPrettyString(args.User):player} used {ToPrettyString(ent):entity} to deploy {ToPrettyString(deployed):entity}");
        QueueDel(ent);
    }

    /// <summary>
    /// Spawns an item for an objective and puts it in the mob's bag, hands or on the floor.
    /// </summary>
    public EntityUid GiveItem(EntityUid mob, EntProtoId proto, EntityUid? objective)
    {
        var item = SpawnAtPosition(proto, Transform(mob).Coordinates);
        Link(item, objective);

        if (_inventory.TryGetSlotEntity(mob, "back", out var bag)
            && TryComp<StorageComponent>(bag, out var storage)
            && _storage.Insert(bag.Value, item, out _, storageComp: storage, playSound: false))
            return item;

        _hands.PickupOrDrop(mob, item, checkActionBlocker: false, dropNear: true);
        return item;
    }

    /// <summary>
    /// Makes an item belong to an objective.
    /// </summary>
    public void Link(EntityUid item, EntityUid? objective)
    {
        EnsureComp<ObjectiveItemComponent>(item).Objective = objective;
    }

    /// <summary>
    /// Gets the condition of the objective an item was given for.
    /// </summary>
    public bool TryGetObjective<T>(EntityUid item, [NotNullWhen(true)] out Entity<T>? objective) where T : IComponent
    {
        objective = null;
        if (!TryComp<ObjectiveItemComponent>(item, out var link) || !TryComp<T>(link.Objective, out var comp))
            return false;

        objective = (link.Objective.Value, comp);
        return true;
    }

    /// <summary>
    /// Whether the mob's mind has this objective.
    /// </summary>
    public bool OwnsObjective(EntityUid mob, EntityUid objective)
    {
        return _mind.TryGetMind(mob, out _, out var mind) && mind.Objectives.Contains(objective);
    }
}
