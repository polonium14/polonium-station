using Content.Server.Atmos.EntitySystems;
using Content.Server.Fluids.EntitySystems;
using Content.Server.Hands.Systems;
using Content.Shared._Polonium.Aquarian;
using Content.Shared.Administration.Logs;
using Content.Shared._Shitmed.Medical.Surgery.Wounds.Components;
using Content.Shared.Alert;
using Content.Shared.Atmos;
using Content.Shared.Body;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Content.Shared.Humanoid;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Temperature.Components;
using Content.Shared.Tools.Systems;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Aquarian;

/// <summary>
/// Keeps the fish of an aquarian alive in the water of its dome, or lets it suffocate without it, whether the dome sits
/// on a chassis, lies on the floor or is broken. The water leaks through a cracked dome and a dented chassis,
/// evaporates when it is hot and slows the fish down when it is cold.
/// </summary>
public sealed partial class AquariumDomeSystem : EntitySystem
{
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private AtmosphereSystem _atmosphere = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private HandsSystem _hands = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MobThresholdSystem _thresholds = default!;
    [Dependency] private MovementSpeedModifierSystem _movement = default!;
    [Dependency] private OrganRelationSystem _relation = default!;
    [Dependency] private PuddleSystem _puddle = default!;
    [Dependency] private SharedAquarianSystem _aquarian = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private SharedToolSystem _tool = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    /// <summary>
    /// The solution of the dome. It is the same as a stomach's, so whatever an aquarian eats or drinks ends up in the water.
    /// </summary>
    public const string DomeSolution = "stomach";

    private static readonly ProtoId<DamageTypePrototype> Asphyxiation = "Asphyxiation";
    private static readonly ProtoId<DamageGroupPrototype> Airloss = "Airloss";
    private static readonly ProtoId<DamageGroupPrototype> Toxin = "Toxin";
    private static readonly ProtoId<DamageGroupPrototype> Brute = "Brute";
    private static readonly ProtoId<OrganCategoryPrototype> Head = "Head";
    private static readonly ProtoId<AlertPrototype> WaterAlert = "AquarianWater";
    private static readonly ProtoId<AlertPrototype> LeakAlert = "AquarianLeak";

    /// <summary>
    /// Domes that ended up in a severed head. They come out on the next update, once the head is done changing bodies.
    /// </summary>
    private readonly List<EntityUid> _comeLoose = [];

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AquariumDomeComponent, MapInitEvent>(OnMapInit);
        InitializeHousing();
    }

    private void OnMapInit(Entity<AquariumDomeComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.NextUpdate = _timing.CurTime + ent.Comp.UpdateInterval;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        foreach (var uid in _comeLoose)
        {
            if (TryComp<OrganComponent>(uid, out var organ) && organ.Body is { } body && !TerminatingOrDeleted(uid))
                Unmount(uid, body);
        }

        _comeLoose.Clear();

        var query = EntityQueryEnumerator<AquariumDomeComponent, OrganComponent>();
        while (query.MoveNext(out var uid, out var dome, out var organ))
        {
            if (_timing.CurTime < dome.NextUpdate)
                continue;

            dome.NextUpdate = _timing.CurTime + dome.UpdateInterval;

            if (organ.Body is { } body && TryComp<AquarianChassisComponent>(body, out var chassis))
                UpdateMounted((uid, dome), (body, chassis));
            else
                UpdateLoose((uid, dome));
        }
    }

    private void UpdateMounted(Entity<AquariumDomeComponent> ent, Entity<AquarianChassisComponent> body)
    {
        if (_mobState.IsDead(body))
        {
            _alerts.ClearAlert(body.Owner, WaterAlert);
            _alerts.ClearAlert(body.Owner, LeakAlert);
            // Forgotten, so that the player is told again after coming back to life.
            ent.Comp.WaterState = AquariumWaterState.Good;
            body.Comp.Leaking = false;
            SetWaterLevel(ent, GetWater(ent));
            return;
        }

        if (!_solution.TryGetSolution(ent.Owner, DomeSolution, out var solution, out _))
            return;

        var temperature = CompOrNull<TemperatureComponent>(body)?.Temperature;
        ExchangeHeat(ent, solution.Value, temperature);

        var (head, rest) = GetBrute(body);
        if (head >= body.Comp.ShatterDamage)
        {
            Shatter(ent);
            return;
        }

        Leak(ent, body, solution.Value, head, rest);

        var state = GetWaterState(ent, solution.Value.Comp.Solution);
        var suffocation = GetSuffocation(ent, state);
        SetWaterLevel(ent, GetWater(ent, solution.Value.Comp.Solution));
        TellAboutWater(ent, body, state);
        SetSpeed(body,
            state switch
            {
                AquariumWaterState.Freezing => ent.Comp.FreezingSpeed,
                AquariumWaterState.Cold => ent.Comp.ColdSpeed,
                _ => 1f,
            });

        // Last, because it can kill the chassis.
        ChangeSuffocation(body, suffocation);
    }

    /// <summary>
    /// A fish without a chassis lives as long as there is some water around it. A man-machine interface keeps it alive without.
    /// </summary>
    private void UpdateLoose(Entity<AquariumDomeComponent> ent)
    {
        if (_container.TryGetContainingContainer(ent.Owner, out var container) && HasComp<MMIComponent>(container.Owner))
            return;

        if (GetSurroundingSolution(ent) is not { } solution)
        {
            SetWaterLevel(ent, 0f);
            ChangeSuffocation(ent, ent.Comp.SuffocationEmpty);
            return;
        }

        // There is nothing to give the heat to in a vacuum.
        if (ent.Comp.HasDome && _atmosphere.GetContainingMixture(ent.Owner) is { } air && air.TotalMoles > Atmospherics.GasMinMoles)
            ExchangeHeat(ent, solution, air.Temperature);

        var water = GetWater(ent, solution.Comp.Solution);
        SetWaterLevel(ent, water);
        ChangeSuffocation(ent, water >= ent.Comp.EmptyWater ? -ent.Comp.SuffocationRecovery : ent.Comp.SuffocationEmpty);
    }

    /// <summary>
    /// The liquid the fish swims in: that of its own dome, or that of the vessel holding a bare fish.
    /// </summary>
    private Entity<SolutionComponent>? GetSurroundingSolution(Entity<AquariumDomeComponent> ent)
    {
        if (ent.Comp.HasDome)
            return _solution.TryGetSolution(ent.Owner, DomeSolution, out var own, out _) ? own : null;

        if (!_container.TryGetContainingContainer(ent.Owner, out var container)
            || container.ID != AquariumVesselComponent.ContainerId
            || !_solution.TryGetDrainableSolution(container.Owner, out var vessel, out _))
            return null;

        return vessel;
    }

    /// <summary>
    /// How much water the fish has around it.
    /// </summary>
    public float GetWater(Entity<AquariumDomeComponent> ent)
    {
        return GetSurroundingSolution(ent) is { } solution ? GetWater(ent, solution.Comp.Solution) : 0f;
    }

    private static float GetWater(Entity<AquariumDomeComponent> ent, Solution solution)
    {
        return solution.GetTotalPrototypeQuantity(ent.Comp.WaterReagent).Float();
    }

    /// <summary>
    /// Whether there is room for more water in the dome.
    /// </summary>
    public bool CanTakeWater(Entity<AquariumDomeComponent> ent)
    {
        return _solution.TryGetSolution(ent.Owner, DomeSolution, out _, out var solution) && solution.AvailableVolume > FixedPoint2.Zero;
    }

    /// <summary>
    /// Whether more than a half of a solution is what the fish breathes.
    /// </summary>
    public bool IsMostlyWater(Entity<AquariumDomeComponent> ent, Solution solution)
    {
        return GetWater(ent, solution) > solution.Volume.Float() / 2f;
    }

    /// <summary>
    /// Whether the collar is so damaged that any dome on it shatters.
    /// </summary>
    public bool IsHeadSmashed(Entity<AquarianChassisComponent> body)
    {
        return GetBrute(body).Head >= body.Comp.ShatterDamage;
    }

    /// <summary>
    /// Fills the dome with fresh water at room temperature and heals the fish.
    /// </summary>
    public void Restore(Entity<AquariumDomeComponent> ent)
    {
        ent.Comp.FishDamage = new DamageSpecifier();
        ent.Comp.FishDead = false;
        ent.Comp.HasDome = true;
        ent.Comp.Sliced = false;
        ent.Comp.WaterLevel = AquariumWaterLevel.Full;
        Dirty(ent);

        _damageable.ClearAllDamage(ent.Owner);
        if (!_solution.TryGetSolution(ent.Owner, DomeSolution, out var solution, out _))
            return;

        _solution.SetCapacity(solution.Value, ent.Comp.DomeVolume);
        _solution.RemoveAllSolution(solution.Value);
        _solution.TryAddReagent(solution.Value, ent.Comp.WaterReagent, ent.Comp.FullWater);
        _solution.SetTemperature(solution.Value, Atmospherics.T20C);
    }

    private void ExchangeHeat(Entity<AquariumDomeComponent> ent, Entity<SolutionComponent> solution, float? surroundings)
    {
        if (surroundings is not { } target || solution.Comp.Solution.Volume <= FixedPoint2.Zero)
            return;

        var temperature = solution.Comp.Solution.Temperature;
        var next = temperature + (target - temperature) * ent.Comp.TemperatureExchange;
        if (!MathHelper.CloseTo(next, temperature, 0.05f))
            _solution.SetTemperature(solution, next);

        var evaporated = next >= ent.Comp.BoilingTemperature ? ent.Comp.BoilingEvaporation
            : next >= ent.Comp.HotTemperature ? ent.Comp.HotEvaporation
            : 0f;
        if (evaporated > 0f)
            _solution.RemoveReagent(solution, ent.Comp.WaterReagent, evaporated);
    }

    private AquariumWaterState GetWaterState(Entity<AquariumDomeComponent> ent, Solution solution)
    {
        var water = GetWater(ent, solution);
        if (water < ent.Comp.EmptyWater)
            return AquariumWaterState.Empty;

        if (solution.Temperature >= ent.Comp.HotTemperature)
            return AquariumWaterState.Hot;

        if (solution.Temperature < ent.Comp.FreezingTemperature)
            return AquariumWaterState.Freezing;

        if (water < ent.Comp.LowWater)
            return AquariumWaterState.Low;

        return solution.Temperature < ent.Comp.ColdTemperature ? AquariumWaterState.Cold : AquariumWaterState.Good;
    }

    private float GetSuffocation(Entity<AquariumDomeComponent> ent, AquariumWaterState state)
    {
        return state switch
        {
            AquariumWaterState.Empty => ent.Comp.SuffocationEmpty,
            AquariumWaterState.Hot when GetSurroundingSolution(ent)?.Comp.Solution.Temperature >= ent.Comp.BoilingTemperature
                => ent.Comp.SuffocationEmpty,
            AquariumWaterState.Hot or AquariumWaterState.Freezing or AquariumWaterState.Low => ent.Comp.SuffocationLow,
            _ => -ent.Comp.SuffocationRecovery,
        };
    }

    /// <summary>
    /// A dead or healthy fish has nothing to gain, so nothing changes for it.
    /// </summary>
    private void ChangeSuffocation(Entity<AquariumDomeComponent> ent, float amount)
    {
        if (ent.Comp.FishDead)
            return;

        var current = ent.Comp.FishDamage.DamageDict.GetValueOrDefault(Asphyxiation).Float();
        var next = Math.Clamp(current + amount, 0f, ent.Comp.LethalSuffocation);
        if (next.Equals(current))
            return;

        ent.Comp.FishDamage.DamageDict[Asphyxiation] = next;
        if (next < ent.Comp.LethalSuffocation)
            return;

        KillFish(ent);
        _popup.PopupEntity(Loc.GetString("aquarian-fish-suffocated", ("fish", ent.Owner)), ent, PopupType.MediumCaution);
    }

    private void ChangeSuffocation(Entity<AquarianChassisComponent> body, float amount)
    {
        if (amount < 0f)
        {
            var current = GetFishDamage(body).DamageDict.GetValueOrDefault(Asphyxiation).Float();
            amount = MathF.Max(amount, -current);
        }

        if (amount == 0f)
            return;

        var damage = new DamageSpecifier();
        damage.DamageDict[Asphyxiation] = amount;
        _damageable.TryChangeDamage(body.Owner, damage, ignoreResistances: true, interruptsDoAfters: false);
    }

    /// <summary>
    /// The part of the body's damage that belongs to the fish rather than to the metal around it.
    /// </summary>
    private DamageSpecifier GetFishDamage(EntityUid body)
    {
        if (!TryComp<DamageableComponent>(body, out var damageable))
            return new DamageSpecifier();

        return _damageable.GetPositiveDamage((body, damageable), Airloss)
               + _damageable.GetPositiveDamage((body, damageable), Toxin);
    }

    /// <summary>
    /// A chassis that suffocated has a dead fish in its dome, and one brought back to life has a living one again.
    /// </summary>
    public void OnChassisStateChanged(Entity<AquariumDomeComponent> ent, EntityUid body, bool dead)
    {
        ent.Comp.FishDead = dead
            && GetFishDamage(body).DamageDict.GetValueOrDefault(Asphyxiation) >= ent.Comp.ChassisDeathSuffocation;
        Dirty(ent);
    }

    /// <summary>
    /// Pours everything in the dome out on the floor.
    /// </summary>
    public void Drain(Entity<AquariumDomeComponent> ent, EntityUid body)
    {
        if (_solution.TryGetSolution(ent.Owner, DomeSolution, out var solution, out _))
            Spill(body, solution.Value, solution.Value.Comp.Solution.Volume, sound: true);
    }

    private void KillFish(Entity<AquariumDomeComponent> ent)
    {
        ent.Comp.FishDead = true;
        ent.Comp.FishDamage.DamageDict[Asphyxiation] = ent.Comp.LethalSuffocation;
        Dirty(ent);
        UpdateName(ent);
    }

    /// <summary>
    /// Brute damage of the head, and of the torso and all limbs together.
    /// </summary>
    private (float Head, float Torso) GetBrute(EntityUid body)
    {
        var head = 0f;
        var rest = 0f;
        foreach (var organ in Comp<BodyComponent>(body).Organs?.ContainedEntities ?? [])
        {
            if (!HasComp<WoundableComponent>(organ))
                continue;

            var brute = _damageable.GetDamagePerGroup(organ).GetValueOrDefault(Brute).Float();
            if (CompOrNull<OrganComponent>(organ)?.Category == Head)
                head += brute;
            else
                rest += brute;
        }

        return (head, rest);
    }

    private void Leak(Entity<AquariumDomeComponent> ent,
        Entity<AquarianChassisComponent> body,
        Entity<SolutionComponent> solution,
        float head,
        float rest)
    {
        var cracked = head >= body.Comp.CrackDamage;
        var dented = rest >= body.Comp.LeakDamage;
        var leaking = (cracked || dented) && solution.Comp.Solution.Volume > FixedPoint2.Zero;

        if (leaking != body.Comp.Leaking)
        {
            body.Comp.Leaking = leaking;
            if (leaking)
            {
                _popup.PopupEntity(Loc.GetString(cracked ? "aquarian-leak-dome" : "aquarian-leak-chassis"), body, body, PopupType.LargeCaution);
                _alerts.ShowAlert(body.Owner, LeakAlert);
            }
            else
            {
                if (!cracked && !dented)
                    _popup.PopupEntity(Loc.GetString("aquarian-leak-stopped"), body, body);

                _alerts.ClearAlert(body.Owner, LeakAlert);
            }
        }

        if (!leaking)
            return;

        var amount = (cracked ? head / body.Comp.CrackDamage : 0f) + (dented ? rest / body.Comp.LeakDivisor : 0f);
        Spill(body, solution, amount);
    }

    /// <summary>
    /// Pours part of a solution out on the floor. In space it is simply lost.
    /// </summary>
    private void Spill(EntityUid from, Entity<SolutionComponent> solution, FixedPoint2 amount, bool sound = false)
    {
        var spilled = _solution.SplitSolution(solution, amount);
        if (spilled.Volume > FixedPoint2.Zero)
            _puddle.TrySpillAt(from, spilled, out _, sound);
    }

    private void TellAboutWater(Entity<AquariumDomeComponent> ent, EntityUid body, AquariumWaterState state)
    {
        if (state == ent.Comp.WaterState)
            return;

        ent.Comp.WaterState = state;
        if (state is AquariumWaterState.Low or AquariumWaterState.Empty)
            _alerts.ShowAlert(body, WaterAlert, (short) (state == AquariumWaterState.Empty ? 1 : 0));
        else
            _alerts.ClearAlert(body, WaterAlert);

        LocId? message = state switch
        {
            AquariumWaterState.Cold => "aquarian-water-cold",
            AquariumWaterState.Low => "aquarian-water-low",
            AquariumWaterState.Freezing => "aquarian-water-freezing",
            AquariumWaterState.Hot => "aquarian-water-hot",
            AquariumWaterState.Empty => "aquarian-water-empty",
            _ => null,
        };

        if (message is { } text)
            _popup.PopupEntity(Loc.GetString(text), body, body, state == AquariumWaterState.Cold ? PopupType.Medium : PopupType.LargeCaution);
    }

    private void SetSpeed(Entity<AquarianChassisComponent> body, float speed)
    {
        if (body.Comp.WaterSpeed.Equals(speed))
            return;

        body.Comp.WaterSpeed = speed;
        Dirty(body);
        _movement.RefreshMovementSpeedModifiers(body.Owner);
    }

    private void SetWaterLevel(Entity<AquariumDomeComponent> ent, float water)
    {
        var level = water < ent.Comp.EmptyWater ? AquariumWaterLevel.None
            : ent.Comp.HasDome && water < ent.Comp.LowWater ? AquariumWaterLevel.Low
            : AquariumWaterLevel.Full;
        if (ent.Comp.WaterLevel == level)
            return;

        ent.Comp.WaterLevel = level;
        Dirty(ent);
    }
}
