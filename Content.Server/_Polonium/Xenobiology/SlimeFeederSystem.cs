using Content.Server.Power.EntitySystems;
using Content.Shared._Polonium.Xenobiology;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Systems;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.Tag;
using Content.Shared.Verbs;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Xenobiology;

/// <summary>
/// Machines that feed slimes on their own.
/// </summary>
public sealed partial class SlimeFeederSystem : EntitySystem
{
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private PowerReceiverSystem _power = default!;
    [Dependency] private SatiationSystem _satiation = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private TagSystem _tag = default!;
    [Dependency] private XenobiologyStockSystem _stock = default!;
    [Dependency] private XenoSlimeSystem _slime = default!;

    private readonly HashSet<Entity<XenoSlimeComponent>> _nearby = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SlimeFeederComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<SlimeFeederComponent, EntityTerminatingEvent>(OnTerminating);
        SubscribeLocalEvent<SlimeFeederComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<SlimeFeederComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<SlimeFeederComponent, GetVerbsEvent<AlternativeVerb>>(OnGetVerbs);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<SlimeFeederComponent>();
        while (query.MoveNext(out var uid, out var feeder))
        {
            if (now < feeder.NextCheck)
                continue;

            feeder.NextCheck = now + (TryFeed((uid, feeder)) ? feeder.FeedDelay : feeder.CheckDelay);
        }
    }

    private void OnInit(Entity<SlimeFeederComponent> ent, ref ComponentInit args)
    {
        _container.EnsureContainer<Container>(ent, SlimeFeederComponent.CubeContainer);
    }

    private void OnTerminating(Entity<SlimeFeederComponent> ent, ref EntityTerminatingEvent args)
    {
        _stock.DropContents(GetCubes(ent));
    }

    private BaseContainer GetCubes(EntityUid uid)
    {
        return _container.GetContainer(uid, SlimeFeederComponent.CubeContainer);
    }

    private void OnInteractUsing(Entity<SlimeFeederComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        var tag = ent.Comp.CubeTag;
        if (!_stock.TryLoad(args.Used, GetCubes(ent), ent.Comp.MaxCubes, item => _tag.HasTag(item, tag), out var stored))
            return;

        args.Handled = true;
        var message = stored == 0
            ? Loc.GetString("xenobiology-cubes-full")
            : Loc.GetString("xenobiology-cubes-stored", ("count", stored));
        _popup.PopupEntity(message, ent, args.User);
    }

    private void OnExamined(Entity<SlimeFeederComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        args.PushMarkup(Loc.GetString("slime-feeder-examine-cubes", ("count", GetCubes(ent).Count), ("max", ent.Comp.MaxCubes)));
        args.PushMarkup(ent.Comp.Mode == SlimeFeederMode.Breed
            ? Loc.GetString("slime-feeder-examine-breed", ("limit", ent.Comp.BreedLimit))
            : Loc.GetString("slime-feeder-examine-maintain"));
    }

    private void OnGetVerbs(Entity<SlimeFeederComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanInteract || !args.CanComplexInteract || !args.CanAccess)
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString(ent.Comp.Mode == SlimeFeederMode.Breed
                ? "slime-feeder-verb-maintain"
                : "slime-feeder-verb-breed"),
            Act = () => ToggleMode(ent, user),
        });
    }

    private void ToggleMode(Entity<SlimeFeederComponent> ent, EntityUid user)
    {
        var breed = ent.Comp.Mode == SlimeFeederMode.Maintain;
        SetMode(ent, breed ? SlimeFeederMode.Breed : SlimeFeederMode.Maintain);
        _audio.PlayPvs(ent.Comp.ModeSound, ent);
        _popup.PopupEntity(Loc.GetString(breed ? "slime-feeder-mode-breed" : "slime-feeder-mode-maintain"), ent, user);
    }

    public void SetMode(Entity<SlimeFeederComponent> ent, SlimeFeederMode mode)
    {
        ent.Comp.Mode = mode;
    }

    /// <summary>
    /// Spends a cube on the hungriest slime around.
    /// </summary>
    /// <returns>Whether any slime was fed.</returns>
    public bool TryFeed(Entity<SlimeFeederComponent> ent)
    {
        var cubes = GetCubes(ent);
        if (cubes.Count == 0 || !Transform(ent).Anchored || !_power.IsPowered(ent))
            return false;

        _nearby.Clear();
        _lookup.GetEntitiesInRange(Transform(ent).Coordinates, ent.Comp.Range, _nearby, LookupFlags.Uncontained);

        // Maintained slimes wait until a whole cube fits, or most of the feed would go to waste.
        // Those that are meant to grow up get the last bit of what they need as well.
        var minGain = ent.Comp.Mode == SlimeFeederMode.Breed ? ent.Comp.MinHungerGain : ent.Comp.HungerPerCube;
        var count = 0;
        Entity<XenoSlimeComponent>? hungriest = null;
        var lowest = float.MaxValue;
        foreach (var slime in _nearby)
        {
            if (_mobState.IsDead(slime) || !_examine.InRangeUnOccluded(ent.Owner, slime.Owner, ent.Comp.Range))
                continue;

            count++;
            var hunger = _slime.GetHunger(slime);
            if (hunger >= lowest || !WantsFood(slime) || hunger + minGain > GetLimit(slime, ent.Comp.Mode))
                continue;

            hungriest = slime;
            lowest = hunger;
        }

        if (hungriest is not { } hungry || ent.Comp.Mode == SlimeFeederMode.Breed && count >= ent.Comp.BreedLimit)
            return false;

        if (!TryComp<SatiationComponent>(hungry, out var satiation))
            return false;

        var gain = MathF.Min(ent.Comp.HungerPerCube, GetLimit(hungry, ent.Comp.Mode) - lowest);
        _satiation.ModifyValue((hungry, satiation), SatiationSystem.Hunger, gain);
        QueueDel(cubes.ContainedEntities[0]);
        _audio.PlayPvs(ent.Comp.FeedSound, ent);
        _popup.PopupEntity(Loc.GetString("slime-feeder-fed", ("slime", hungry.Owner)), hungry);
        return true;
    }

    /// <summary>
    /// A slime that is busy with someone does not come over to the machine, and a docile one never eats.
    /// </summary>
    private bool WantsFood(Entity<XenoSlimeComponent> slime)
    {
        return !slime.Comp.Docile
            && slime.Comp.Victim == null
            && slime.Comp.Enemy == null
            && !HasComp<ActorComponent>(slime);
    }

    private static float GetLimit(Entity<XenoSlimeComponent> slime, SlimeFeederMode mode)
    {
        // Slightly over the goal, so that hunger going down in the meantime does not matter.
        const float margin = 5f;
        var comp = slime.Comp;
        var goal = comp.Stage == XenoSlimeStage.Baby ? comp.GrowthHunger : comp.SplitHunger;
        if (mode == SlimeFeederMode.Breed)
            return goal + margin;

        // An adult close to splitting shakes all the time, so it is kept below that as well.
        return comp.Stage == XenoSlimeStage.Baby ? goal - margin : goal - comp.ShakeMargin - margin;
    }
}
