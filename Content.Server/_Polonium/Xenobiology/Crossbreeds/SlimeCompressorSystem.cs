using System.Linq;
using Content.Server.Power.EntitySystems;
using Content.Shared._Polonium.Xenobiology;
using Content.Shared._Polonium.Xenobiology.Crossbreeds;
using Content.Shared.Administration.Logs;
using Content.Shared.Audio;
using Content.Shared.Climbing.Events;
using Content.Shared.Construction.Components;
using Content.Shared.Database;
using Content.Shared.Examine;
using Content.Shared.Jittering;
using Content.Shared.Mind;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Events;
using Content.Shared.Popups;
using Content.Shared.Power;
using Content.Shared.Verbs;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Xenobiology.Crossbreeds;

/// <summary>
/// Two slimes of one breed decide what kind of crossbreed comes out, and the third one gives it its colour.
/// </summary>
public sealed partial class SlimeCompressorSystem : EntitySystem
{
    /// <summary>
    /// How many slimes of the same breed choose the kind of crossbreed.
    /// </summary>
    private const int FamilySlimes = SlimeCompressorComponent.Capacity - 1;

    [Dependency] private AppearanceSystem _appearance = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private PowerReceiverSystem _power = default!;
    [Dependency] private SharedAmbientSoundSystem _ambient = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedJitteringSystem _jitter = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    private readonly List<Entity<SlimeCompressorComponent>> _done = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SlimeCompressorComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<SlimeCompressorComponent, ClimbedOnEvent>(OnClimbedOn);
        SubscribeLocalEvent<SlimeCompressorComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<SlimeCompressorComponent, GetVerbsEvent<AlternativeVerb>>(OnGetVerbs);
        SubscribeLocalEvent<SlimeCompressorComponent, PowerChangedEvent>(OnPowerChanged);
        SubscribeLocalEvent<SlimeCompressorComponent, EntRemovedFromContainerMessage>(OnSlimeRemoved);
        SubscribeLocalEvent<SlimeCompressorComponent, ContainerRelayMovementEntityEvent>(OnRelayMovement);
        SubscribeLocalEvent<SlimeCompressorComponent, EntityTerminatingEvent>(OnTerminating);
        SubscribeLocalEvent<ActiveSlimeCompressorComponent, UnanchorAttemptEvent>(OnUnanchorAttempt);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _done.Clear();
        var passed = TimeSpan.FromSeconds(frameTime);
        var query = EntityQueryEnumerator<ActiveSlimeCompressorComponent, SlimeCompressorComponent>();
        while (query.MoveNext(out var uid, out _, out var compressor))
        {
            compressor.Remaining -= passed;
            if (compressor.Remaining <= TimeSpan.Zero)
                _done.Add((uid, compressor));
        }

        foreach (var ent in _done)
        {
            Finish(ent);
        }
    }

    private void OnInit(Entity<SlimeCompressorComponent> ent, ref ComponentInit args)
    {
        _container.EnsureContainer<Container>(ent, SlimeCompressorComponent.SlimeContainer);
    }

    private BaseContainer GetSlimes(EntityUid uid)
    {
        return _container.GetContainer(uid, SlimeCompressorComponent.SlimeContainer);
    }

    private List<ProtoId<SlimeBreedPrototype>> GetBreeds(EntityUid uid)
    {
        var breeds = new List<ProtoId<SlimeBreedPrototype>>(SlimeCompressorComponent.Capacity);
        foreach (var slime in GetSlimes(uid).ContainedEntities)
        {
            if (TryComp<XenoSlimeComponent>(slime, out var comp))
                breeds.Add(comp.Breed);
        }

        return breeds;
    }

    #region Recipes

    /// <summary>
    /// What a full compressor makes, or null if the slimes do not go together.
    /// </summary>
    public EntProtoId? GetResult(List<ProtoId<SlimeBreedPrototype>> breeds)
    {
        if (breeds.Count != SlimeCompressorComponent.Capacity)
            return null;

        foreach (var family in _prototype.EnumeratePrototypes<SlimeCrossFamilyPrototype>())
        {
            var others = Without(breeds, family);
            if (others.Count == 1 && family.Crosses.TryGetValue(others[0], out var cross))
                return cross;
        }

        return null;
    }

    /// <summary>
    /// Whether adding more slimes to these can still make a crossbreed.
    /// </summary>
    public bool CanLeadToCross(List<ProtoId<SlimeBreedPrototype>> breeds)
    {
        foreach (var family in _prototype.EnumeratePrototypes<SlimeCrossFamilyPrototype>())
        {
            var others = Without(breeds, family);
            if (others.Count == 0 || others.Count == 1 && family.Crosses.ContainsKey(others[0]))
                return true;
        }

        return false;
    }

    /// <summary>
    /// The breeds that are left after the ones that choose the family.
    /// </summary>
    private static List<ProtoId<SlimeBreedPrototype>> Without(
        List<ProtoId<SlimeBreedPrototype>> breeds,
        SlimeCrossFamilyPrototype family)
    {
        var others = new List<ProtoId<SlimeBreedPrototype>>(breeds);
        for (var i = 0; i < FamilySlimes; i++)
        {
            others.Remove(family.Breed);
        }

        return others;
    }

    #endregion

    private void OnClimbedOn(Entity<SlimeCompressorComponent> ent, ref ClimbedOnEvent args)
    {
        if (!HasComp<XenoSlimeComponent>(args.Climber))
            return;

        if (TryInsert(ent, args.Climber) is { } refusal)
            _popup.PopupEntity(Loc.GetString(refusal), ent, args.Instigator);
        else
            _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(args.Instigator):user} put {ToPrettyString(args.Climber):target} into {ToPrettyString(ent):entity}");
    }

    /// <summary>
    /// Puts a slime in and starts the machine once it is full.
    /// </summary>
    /// <returns>The reason why the slime does not go in, or null if it did.</returns>
    public LocId? TryInsert(Entity<SlimeCompressorComponent> ent, EntityUid slime)
    {
        if (!TryComp<XenoSlimeComponent>(slime, out var comp)
            || comp.Stage == XenoSlimeStage.Baby
            || !_mobState.IsAlive(slime)
            || _mind.TryGetMind(slime, out _, out _))
        {
            return "slime-compressor-refuses";
        }

        var breeds = GetBreeds(ent);
        if (breeds.Count >= SlimeCompressorComponent.Capacity)
            return "slime-compressor-full";

        breeds.Add(comp.Breed);
        if (!CanLeadToCross(breeds))
            return "slime-compressor-no-recipe";

        if (!_container.Insert(slime, GetSlimes(ent)))
            return "slime-compressor-refuses";

        if (breeds.Count == SlimeCompressorComponent.Capacity)
        {
            ent.Comp.Remaining = ent.Comp.Duration;
            TryStart(ent);
        }

        return null;
    }

    private void TryStart(Entity<SlimeCompressorComponent> ent)
    {
        if (ent.Comp.Remaining <= TimeSpan.Zero
            || !_power.IsPowered(ent)
            || !Transform(ent).Anchored
            || EnsureComp<ActiveSlimeCompressorComponent>(ent, out _))
        {
            return;
        }

        _jitter.AddJitter(ent, -10, 100);
        _audio.PlayPvs(ent.Comp.StartSound, ent);
        _ambient.SetAmbience(ent, true);
        _appearance.SetData(ent, SlimeCompressorVisuals.Running, true);
    }

    private void Stop(EntityUid uid)
    {
        if (!RemComp<ActiveSlimeCompressorComponent>(uid))
            return;

        RemComp<JitteringComponent>(uid);
        _ambient.SetAmbience(uid, false);
        _appearance.SetData(uid, SlimeCompressorVisuals.Running, false);
    }

    private void Finish(Entity<SlimeCompressorComponent> ent)
    {
        Stop(ent);
        ent.Comp.Remaining = TimeSpan.Zero;

        // While they wait, slimes can change their breed and ghosts can take them over.
        if (GetResult(GetBreeds(ent)) is not { } result
            || GetSlimes(ent).ContainedEntities.Any(slime => _mind.TryGetMind(slime, out _, out _)))
        {
            Eject(ent);
            return;
        }

        foreach (var slime in GetSlimes(ent).ContainedEntities.ToArray())
        {
            Del(slime);
        }

        var count = _random.Prob(ent.Comp.BonusChance) ? 2 : 1;
        for (var i = 0; i < count; i++)
        {
            SpawnNextToOrDrop(result, ent);
        }

        _audio.PlayPvs(ent.Comp.FinishSound, ent);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(ent):entity} made {count} x {result}");
    }

    private void Eject(EntityUid uid)
    {
        _container.EmptyContainer(GetSlimes(uid), true, Transform(uid).Coordinates);
    }

    private void OnSlimeRemoved(Entity<SlimeCompressorComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID != SlimeCompressorComponent.SlimeContainer)
            return;

        Stop(ent);
        ent.Comp.Remaining = TimeSpan.Zero;
    }

    // Only players try to walk out.
    private void OnRelayMovement(Entity<SlimeCompressorComponent> ent, ref ContainerRelayMovementEntityEvent args)
    {
        Eject(ent);
    }

    private void OnPowerChanged(Entity<SlimeCompressorComponent> ent, ref PowerChangedEvent args)
    {
        if (args.Powered)
            TryStart(ent);
        else
            Stop(ent);
    }

    private void OnUnanchorAttempt(Entity<ActiveSlimeCompressorComponent> ent, ref UnanchorAttemptEvent args)
    {
        args.Cancel();
    }

    // Losing the machine should not cost anybody their slimes.
    private void OnTerminating(Entity<SlimeCompressorComponent> ent, ref EntityTerminatingEvent args)
    {
        if (!TerminatingOrDeleted(Transform(ent).ParentUid))
            Eject(ent);
    }

    private void OnExamined(Entity<SlimeCompressorComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        var breeds = GetBreeds(ent);
        if (breeds.Count == 0)
        {
            args.PushMarkup(Loc.GetString("slime-compressor-examine-empty"));
            return;
        }

        var names = string.Join(", ", breeds.Select(breed => Loc.GetString(_prototype.Index(breed).Name)));
        args.PushMarkup(Loc.GetString("slime-compressor-examine-slimes", ("slimes", names)));
        if (GetResult(breeds) is { } result)
            args.PushMarkup(Loc.GetString("slime-compressor-examine-result", ("result", _prototype.Index(result).Name)));
    }

    private void OnGetVerbs(Entity<SlimeCompressorComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanInteract || !args.CanComplexInteract || !args.CanAccess || GetSlimes(ent).Count == 0)
            return;

        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("slime-compressor-verb-eject"),
            Category = VerbCategory.Eject,
            Act = () => Eject(ent),
        });
    }
}
