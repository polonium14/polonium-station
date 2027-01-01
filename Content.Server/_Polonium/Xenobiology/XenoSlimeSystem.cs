using Content.Server._Polonium.Xenobiology.Crossbreeds;
using Content.Shared._Polonium.Xenobiology;
using Content.Shared._Polonium.Xenobiology.Crossbreeds;
using Content.Shared.Administration.Logs;
using Content.Shared.CCVar;
using Content.Shared.Database;
using Content.Shared.Examine;
using Content.Shared.Interaction.Events;
using Content.Shared.Jittering;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.NameModifier.EntitySystems;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Containers;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Xenobiology;

/// <summary>
/// The life of a slime: growing up, splitting, mutating and making friends.
/// </summary>
public sealed partial class XenoSlimeSystem : SharedXenoSlimeSystem
{
    private const int MinOffspring = 2;

    private static readonly EntProtoId BabyPrototype = "MobXenoSlime";

    /// <summary>
    /// How much the mutation chance of an offspring can drift from its parent's.
    /// </summary>
    private const float MutationDrift = 0.05f;

    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private NameModifierSystem _nameModifier = default!;
    [Dependency] private SatiationSystem _satiation = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedJitteringSystem _jitter = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SlimeSpecialMutationSystem _special = default!;
    [Dependency] private StatusEffectsSystem _status = default!;
    [Dependency] private XenoSlimeAgeingSystem _ageing = default!;
    [Dependency] private XenoSlimeBehaviorSystem _behavior = default!;
    [Dependency] private XenoSlimeTraitSystem _trait = default!;

    private readonly List<Entity<XenoSlimeComponent>> _splitting = new();
    private readonly HashSet<Entity<ActorComponent>> _witnesses = new();

    /// <summary>
    /// The limit on living slimes.
    /// </summary>
    public int MaxPopulation { get; private set; }

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<XenoSlimeComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<XenoSlimeComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<XenoSlimeComponent, InteractionSuccessEvent>(OnPetted);

        Subs.CVar(_cfg, CCVars.XenobiologyMaxSlimes, value => MaxPopulation = value, true);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _splitting.Clear();
        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<XenoSlimeComponent, SatiationComponent>();
        while (query.MoveNext(out var uid, out var slime, out var satiation))
        {
            if (now < slime.NextUpdate)
                continue;

            slime.NextUpdate = now + slime.UpdateInterval;
            var dead = _mobState.IsDead(uid);
            var stored = _container.IsEntityInContainer(uid);
            if (_ageing.UpdateOffer((uid, slime), !dead && !stored) || dead)
                continue;

            // Slimes in tanks and consoles are on hold, or they would split or starve inside.
            if (stored)
            {
                slime.HeldHunger ??= MathF.Max(GetHunger(uid), slime.MinHeldHunger);
                _satiation.SetValue((uid, satiation), SatiationSystem.Hunger, slime.HeldHunger.Value);
                continue;
            }

            slime.HeldHunger = null;

            _behavior.UpdateOrders((uid, slime));
            _special.Update((uid, slime));

            var hunger = _satiation.GetValueOrNull((uid, satiation), SatiationSystem.Hunger) ?? 0f;
            if (slime.Docile)
            {
                // A docile slime never feeds, so it is not allowed to starve either.
                if (hunger < slime.HuntPeopleHunger)
                    _satiation.ModifyValue((uid, satiation), SatiationSystem.Hunger, slime.HuntPeopleHunger - hunger);
                continue;
            }

            if (slime.Stage == XenoSlimeStage.Baby)
            {
                if (hunger < slime.GrowthHunger)
                    continue;

                _satiation.ModifyValue((uid, satiation), SatiationSystem.Hunger, -slime.GrowthCost);
                SetStage((uid, slime), XenoSlimeStage.Adult);
                continue;
            }

            if (hunger >= slime.SplitHunger)
                _splitting.Add((uid, slime));
            else if (hunger >= slime.SplitHunger - slime.ShakeMargin)
                _jitter.DoJitter(uid, slime.UpdateInterval, true);
        }

        if (_splitting.Count == 0)
            return;

        var population = CountPopulation();
        foreach (var slime in _splitting)
        {
            population += Split(slime, population);
        }
    }

    private void OnMapInit(Entity<XenoSlimeComponent> ent, ref MapInitEvent args)
    {
        // Slimes that appear together should not all think in the same tick.
        ent.Comp.NextUpdate = _timing.CurTime + _random.Next(ent.Comp.UpdateInterval);
        SetBreed(ent, ent.Comp.Breed);
    }

    private void OnExamined(Entity<XenoSlimeComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        if (ent.Comp.Tamer == args.Examiner)
            args.PushMarkup(Loc.GetString("xeno-slime-examine-tamer"));
        else if (ent.Comp.Friends.Contains(args.Examiner))
            args.PushMarkup(Loc.GetString("xeno-slime-examine-friend"));
    }

    private void OnPetted(Entity<XenoSlimeComponent> ent, ref InteractionSuccessEvent args)
    {
        if (ent.Comp.Tamer is { } tamer && Exists(tamer))
        {
            if (tamer != args.User)
                _popup.PopupEntity(Loc.GetString("xeno-slime-tame-taken"), ent, args.User);
            return;
        }

        ent.Comp.Tamer = args.User;
        ent.Comp.Friends.Add(args.User);
        ent.Comp.Friendship = MathF.Max(ent.Comp.Friendship, ent.Comp.FriendshipToCommand);
        Spawn(ent.Comp.TameEffect, Transform(ent).Coordinates);
        _popup.PopupEntity(Loc.GetString("xeno-slime-tame-success"), ent, args.User);
    }

    /// <summary>
    /// Replaces an adult with its offspring.
    /// </summary>
    /// <returns>How many slimes there are more than before.</returns>
    private int Split(Entity<XenoSlimeComponent> ent, int population)
    {
        // The parent goes away, so its place is free as well.
        var room = MaxPopulation - population + 1;
        if (TerminatingOrDeleted(ent) || _ageing.TryAge(ent, room >= MinOffspring) || room < MinOffspring)
            return 0;

        var breed = _prototype.Index(ent.Comp.Breed);
        var trait = _trait.GetTrait(ent);
        var count = Math.Min(
            room,
            _random.Next(MinOffspring, Math.Max(MinOffspring, ent.Comp.MaxOffspring) + 1)
            + ent.Comp.BonusOffspring
            + (trait?.ExtraOffspring ?? 0));
        var perfect = ent.Comp.MutationChance >= 1f ? ent.Comp.PerfectMutation : null;
        var offspring = new List<EntityUid>(count);
        FindWitnesses(ent);

        for (var i = 0; i < count; i++)
        {
            var childBreed = ent.Comp.Breed;
            if (i == 0 && perfect != null)
                childBreed = perfect.Value;
            // Counted from the end, so that both promises can be kept.
            else if (count - i <= (trait?.FaithfulOffspring ?? 0))
                childBreed = ent.Comp.Breed;
            else if (trait is { OffspringBreeds.Count: > 0 })
                childBreed = _random.Pick(trait.OffspringBreeds);
            else if (ent.Comp.SpecialMutation is { } special)
                childBreed = special;
            else if (breed.Mutations.Count > 0 && _random.Prob(Math.Clamp(ent.Comp.MutationChance, 0f, 1f)))
                childBreed = _random.Pick(breed.Mutations);

            var uid = SpawnNextToOrDrop(ent.Comp.OffspringPrototype, ent);
            if (!TryComp<XenoSlimeComponent>(uid, out var child))
            {
                Log.Error($"{ent.Comp.OffspringPrototype} is not a slime and cannot be the offspring of {ToPrettyString(ent)}");
                Del(uid);
                return 0;
            }

            SetBreed((uid, child), childBreed);
            child.Tamer = ent.Comp.Tamer;
            child.Friendship = ent.Comp.Friendship;
            child.Friends.UnionWith(ent.Comp.Friends);
            foreach (var witness in _witnesses)
            {
                child.Friends.Add(witness);
            }

            // A slime that potions made fully stable stays that way.
            child.MutationChance = ent.Comp.MutationChance <= 0f
                ? 0f
                : Math.Clamp(ent.Comp.MutationChance + _random.NextFloat(-MutationDrift, MutationDrift), 0f, 1f);
            if (trait != null)
            {
                _trait.SetTrait((uid, child), trait);
                if (i < trait.AdultOffspring)
                    SetStage((uid, child), XenoSlimeStage.Adult);
            }

            offspring.Add(uid);
        }

        var ev = new XenoSlimeSplitEvent(offspring);
        RaiseLocalEvent(ent, ref ev);

        // Whoever plays the parent lives on in one of the offspring.
        if (_mind.TryGetMind(ent, out var mindId, out var mind))
            _mind.TransferTo(mindId, offspring[0], mind: mind);

        _audio.PlayPvs(ent.Comp.SplitSound, Transform(ent).Coordinates);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(ent):entity} split into {count} slimes");
        QueueDel(ent);
        return count - 1;
    }

    /// <summary>
    /// Makes a baby slime next to something, if there is still room for one.
    /// </summary>
    /// <param name="friend">Whom the slime treats as its own from the start.</param>
    public EntityUid? SpawnSlime(ProtoId<SlimeBreedPrototype> breed, EntityUid near, EntityUid? friend)
    {
        if (!HasRoomFor(1))
            return null;

        var uid = SpawnNextToOrDrop(BabyPrototype, near);
        var slime = Comp<XenoSlimeComponent>(uid);
        SetBreed((uid, slime), breed);
        if (friend != null)
            slime.Friends.Add(friend.Value);

        return uid;
    }

    private void FindWitnesses(Entity<XenoSlimeComponent> ent)
    {
        _witnesses.Clear();
        _lookup.GetEntitiesInRange(Transform(ent).Coordinates, ent.Comp.FriendRange, _witnesses);
        _witnesses.RemoveWhere(witness => witness.Owner == ent.Owner
            || witness.Owner == ent.Comp.Victim
            || !HasComp<MobStateComponent>(witness)
            || HasComp<XenoSlimeComponent>(witness)
            || !_examine.InRangeUnOccluded(ent.Owner, witness.Owner, ent.Comp.FriendRange));
    }

    /// <summary>
    /// Changes how far in its life the slime is, along with its name and looks.
    /// </summary>
    public void SetStage(Entity<XenoSlimeComponent> ent, XenoSlimeStage stage)
    {
        ent.Comp.Stage = stage;
        Dirty(ent);
        UpdateName(ent);
    }

    private void UpdateName(Entity<XenoSlimeComponent> ent)
    {
        // Someone gave this one a name of its own.
        if (ent.Comp.BreedName is { } last && _nameModifier.GetBaseName(ent.Owner) != last)
            return;

        var name = Loc.GetString(
            ent.Comp.Stage switch
            {
                XenoSlimeStage.Baby => "xeno-slime-name-baby",
                XenoSlimeStage.Old => "xeno-slime-name-old",
                XenoSlimeStage.Elder => "xeno-slime-name-elder",
                _ => "xeno-slime-name-adult",
            },
            ("breed", Loc.GetString(_prototype.Index(ent.Comp.Breed).Name)));
        ent.Comp.BreedName = name;
        _metaData.SetEntityName(ent, name);
    }

    /// <summary>
    /// Turns a slime into another breed, with the breed's own mutation chance and number of offspring.
    /// </summary>
    public void SetBreed(Entity<XenoSlimeComponent> ent, ProtoId<SlimeBreedPrototype> breedId)
    {
        var breed = _prototype.Index(breedId);
        ent.Comp.Breed = breedId;
        ent.Comp.MutationChance = breed.MutationChance;
        ent.Comp.MaxOffspring = breed.MaxOffspring;
        ent.Comp.SpecialMutation = null;
        Dirty(ent);
        UpdateName(ent);
    }

    /// <summary>
    /// Changes what the slime is worth to a breeder.
    /// </summary>
    /// <returns>False if nothing about the slime could change.</returns>
    public bool TryImprove(Entity<XenoSlimeComponent> ent, float mutationChance, int extracts, bool docile)
    {
        var newChance = Math.Clamp(ent.Comp.MutationChance + mutationChance, 0f, 1f);
        var newExtracts = Math.Clamp(ent.Comp.Extracts + extracts, 0, Math.Max(ent.Comp.Extracts, ent.Comp.MaxExtracts));
        docile |= ent.Comp.Docile;
        if (newChance.Equals(ent.Comp.MutationChance) && newExtracts == ent.Comp.Extracts && docile == ent.Comp.Docile)
            return false;

        ent.Comp.MutationChance = newChance;
        ent.Comp.Extracts = newExtracts;
        ent.Comp.Docile = docile;
        if (docile)
            _behavior.Calm(ent);

        return true;
    }

    /// <summary>
    /// Counts the living slimes on the whole server.
    /// </summary>
    public int CountPopulation()
    {
        var count = 0;
        var query = EntityQueryEnumerator<XenoSlimeComponent, MobStateComponent>();
        while (query.MoveNext(out _, out _, out var state))
        {
            if (state.CurrentState != MobState.Dead)
                count++;
        }

        return count;
    }

    /// <summary>
    /// Whether this many more slimes fit in the limit.
    /// </summary>
    public bool HasRoomFor(int slimes)
    {
        return CountPopulation() + slimes <= MaxPopulation;
    }

    /// <summary>
    /// Whether the slime treats someone as its own.
    /// </summary>
    public bool IsFriend(Entity<XenoSlimeComponent> ent, EntityUid other)
    {
        return ent.Comp.Tamer == other
            || ent.Comp.Friends.Contains(other)
            || _status.HasEffectComp<SlimeFriendStatusEffectComponent>(other);
    }

    /// <summary>
    /// How much the slime has eaten.
    /// </summary>
    public float GetHunger(EntityUid uid)
    {
        return TryComp<SatiationComponent>(uid, out var satiation)
            ? _satiation.GetValueOrNull((uid, satiation), SatiationSystem.Hunger) ?? 0f
            : 0f;
    }

    /// <summary>
    /// What a scanner shows about the slime.
    /// </summary>
    public SlimeScannerSlimeState GetScannerState(Entity<XenoSlimeComponent> ent)
    {
        var goal = ent.Comp.Stage == XenoSlimeStage.Baby ? ent.Comp.GrowthHunger : ent.Comp.SplitHunger;
        return new SlimeScannerSlimeState(
            Name(ent),
            ent.Comp.Breed,
            ent.Comp.Stage,
            (int) GetHunger(ent),
            (int) goal,
            ent.Comp.MutationChance,
            ent.Comp.Extracts,
            ent.Comp.SpecialMutation,
            CountPopulation(),
            MaxPopulation);
    }
}
