using System.Diagnostics.CodeAnalysis;
using Content.Server.Power.EntitySystems;
using Content.Shared.Administration.Logs;
using Content.Shared.Climbing.Events;
using Content.Shared.Database;
using Content.Shared.Humanoid;
using Content.Shared.Inventory;
using Content.Shared.Mind;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Speech.Components;
using Robust.Shared.Audio.Systems;

namespace Content.Server._Polonium.Xenobiology;

public sealed partial class MonkeyRecyclerSystem : EntitySystem
{
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private PowerReceiverSystem _power = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MonkeyRecyclerComponent, ClimbedOnEvent>(OnClimbedOn);
    }

    private void OnClimbedOn(Entity<MonkeyRecyclerComponent> ent, ref ClimbedOnEvent args)
    {
        if (!IsWorking(ent))
            return;

        if (TryRecycle(ent, args.Climber, args.Instigator, out var cube))
            _transform.DropNextTo(cube.Value, ent.Owner);
        else
            _popup.PopupEntity(Loc.GetString("monkey-recycler-refuses"), ent, args.Instigator);
    }

    /// <summary>
    /// Whether the machine is in place and has power.
    /// </summary>
    public bool IsWorking(EntityUid uid)
    {
        return Transform(uid).Anchored && _power.IsPowered(uid);
    }

    /// <summary>
    /// Whether this is a dead monkey that nobody could come back to.
    /// </summary>
    public bool IsRecyclable(EntityUid target)
    {
        return !TerminatingOrDeleted(target)
            && HasComp<MonkeyAccentComponent>(target)
            && !HasComp<HumanoidProfileComponent>(target)
            && _mobState.IsDead(target)
            && !_mind.TryGetMind(target, out _, out _);
    }

    /// <summary>
    /// Turns a dead monkey into a cube, which appears next to the machine.
    /// </summary>
    public bool TryRecycle(
        Entity<MonkeyRecyclerComponent> ent,
        EntityUid monkey,
        EntityUid user,
        [NotNullWhen(true)] out EntityUid? cube)
    {
        cube = null;
        if (!IsRecyclable(monkey))
            return false;

        // Whatever the monkey wore stays behind.
        if (_inventory.TryGetContainerSlotEnumerator(monkey, out var slots))
        {
            while (slots.MoveNext(out var slot))
            {
                _inventory.TryUnequip(monkey, slot.ID, true, true);
            }
        }

        _adminLog.Add(LogType.Gib, LogImpact.Low, $"{ToPrettyString(user):user} recycled {ToPrettyString(monkey):target} in {ToPrettyString(ent):entity}");
        _audio.PlayPvs(ent.Comp.Sound, ent);
        QueueDel(monkey);
        cube = SpawnNextToOrDrop(ent.Comp.Cube, ent);
        return true;
    }
}
