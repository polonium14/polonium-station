using System.Linq;
using Content.Server.Power.EntitySystems;
using Content.Shared._Polonium.Xenobiology;
using Content.Shared.Administration.Logs;
using Content.Shared.Audio;
using Content.Shared.Body;
using Content.Shared.Climbing.Events;
using Content.Shared.Construction;
using Content.Shared.Construction.Components;
using Content.Shared.Database;
using Content.Shared.Destructible;
using Content.Shared.Item;
using Content.Shared.Jittering;
using Content.Shared.Mind;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Power;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Xenobiology;

public sealed partial class SlimeGrinderSystem : EntitySystem
{
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private PowerReceiverSystem _power = default!;
    [Dependency] private SharedAmbientSoundSystem _ambient = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedJitteringSystem _jitter = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    private readonly HashSet<Entity<XenoSlimeComponent>> _nearby = new();
    private readonly List<Entity<SlimeGrinderComponent>> _done = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SlimeGrinderComponent, ClimbedOnEvent>(OnClimbedOn);
        SubscribeLocalEvent<SlimeGrinderComponent, PowerChangedEvent>(OnPowerChanged);
        SubscribeLocalEvent<SlimeGrinderComponent, MachineDeconstructedEvent>(OnDeconstructed);
        SubscribeLocalEvent<SlimeGrinderComponent, DestructionEventArgs>(OnDestroyed);
        SubscribeLocalEvent<ActiveSlimeGrinderComponent, UnanchorAttemptEvent>(OnUnanchorAttempt);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var scanning = EntityQueryEnumerator<SlimeGrinderComponent>();
        while (scanning.MoveNext(out var uid, out var grinder))
        {
            if (now < grinder.NextScan)
                continue;

            grinder.NextScan = now + grinder.ScanInterval;
            if (CanWork(uid))
                Collect((uid, grinder));
        }

        _done.Clear();
        var passed = TimeSpan.FromSeconds(frameTime);
        var working = EntityQueryEnumerator<ActiveSlimeGrinderComponent, SlimeGrinderComponent>();
        while (working.MoveNext(out var uid, out _, out var grinder))
        {
            grinder.Remaining -= passed;
            if (grinder.Remaining <= TimeSpan.Zero)
                _done.Add((uid, grinder));
        }

        foreach (var ent in _done)
        {
            Stop(ent);
            Release(ent);
        }
    }

    private bool CanWork(EntityUid uid)
    {
        return Transform(uid).Anchored && _power.IsPowered(uid);
    }

    private void Collect(Entity<SlimeGrinderComponent> ent)
    {
        _nearby.Clear();
        _lookup.GetEntitiesInRange(Transform(ent).Coordinates, ent.Comp.Range, _nearby, LookupFlags.Uncontained);
        foreach (var slime in _nearby)
        {
            if (CanGrind(slime))
                Grind(ent, slime);
        }
    }

    /// <summary>
    /// Whether the slime is a corpse that nobody could come back to.
    /// </summary>
    private bool CanGrind(EntityUid slime)
    {
        return !TerminatingOrDeleted(slime)
            && HasComp<XenoSlimeComponent>(slime)
            && _mobState.IsDead(slime)
            && !_mind.TryGetMind(slime, out _, out _);
    }

    private void OnClimbedOn(Entity<SlimeGrinderComponent> ent, ref ClimbedOnEvent args)
    {
        if (!TryComp<XenoSlimeComponent>(args.Climber, out var slime) || !CanWork(ent))
            return;

        if (CanGrind(args.Climber))
            Grind(ent, (args.Climber, slime));
        else
            _popup.PopupEntity(Loc.GetString("slime-grinder-refuses"), ent, args.Instigator);
    }

    private void Grind(Entity<SlimeGrinderComponent> ent, Entity<XenoSlimeComponent> slime)
    {
        var extract = _prototype.Index(slime.Comp.Breed).Extract;
        ent.Comp.Yield[extract] = ent.Comp.Yield.GetValueOrDefault(extract) + slime.Comp.Extracts;
        ent.Comp.Remaining += ent.Comp.TimePerSlime;

        _adminLog.Add(LogType.Gib, LogImpact.Low, $"{ToPrettyString(ent):entity} ground {ToPrettyString(slime):target}");
        foreach (var container in _container.GetAllContainers(slime))
        {
            // Its own organs go with it. Anything else was only stored there.
            if (container.ID == BodyComponent.ContainerID)
                continue;

            // Actions, solutions and status effects are entities in containers as well. Those must stay where they are.
            foreach (var item in container.ContainedEntities.ToArray())
            {
                if (HasComp<ItemComponent>(item))
                    _container.Remove(item, container, force: true, destination: Transform(ent).Coordinates);
            }
        }

        QueueDel(slime);
        Start(ent);
    }

    private void Start(EntityUid uid)
    {
        if (HasComp<ActiveSlimeGrinderComponent>(uid) || !TryComp<SlimeGrinderComponent>(uid, out var grinder))
            return;

        AddComp<ActiveSlimeGrinderComponent>(uid);
        _jitter.AddJitter(uid, -10, 100);
        _audio.PlayPvs(grinder.Sound, uid);
        _ambient.SetAmbience(uid, true);
    }

    private void Stop(EntityUid uid)
    {
        if (!RemComp<ActiveSlimeGrinderComponent>(uid))
            return;

        RemComp<JitteringComponent>(uid);
        _ambient.SetAmbience(uid, false);
    }

    private void Release(Entity<SlimeGrinderComponent> ent)
    {
        foreach (var (extract, count) in ent.Comp.Yield)
        {
            for (var i = 0; i < count; i++)
            {
                SpawnNextToOrDrop(extract, ent);
            }
        }

        ent.Comp.Yield.Clear();
        ent.Comp.Remaining = TimeSpan.Zero;
    }

    private void OnPowerChanged(Entity<SlimeGrinderComponent> ent, ref PowerChangedEvent args)
    {
        if (!args.Powered)
            Stop(ent);
        else if (ent.Comp.Remaining > TimeSpan.Zero)
            Start(ent);
    }

    private void OnUnanchorAttempt(Entity<ActiveSlimeGrinderComponent> ent, ref UnanchorAttemptEvent args)
    {
        args.Cancel();
    }

    // Taking the machine apart in the middle of its work should not waste the slimes.
    private void OnDeconstructed(Entity<SlimeGrinderComponent> ent, ref MachineDeconstructedEvent args)
    {
        Release(ent);
    }

    private void OnDestroyed(Entity<SlimeGrinderComponent> ent, ref DestructionEventArgs args)
    {
        Release(ent);
    }
}
