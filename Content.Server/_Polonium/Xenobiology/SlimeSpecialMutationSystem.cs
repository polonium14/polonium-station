using Content.Server.Singularity.Components;
using Content.Shared._Polonium.Xenobiology;
using Content.Shared.Damage.Systems;
using Content.Shared.Gravity;
using Content.Shared.Interaction;
using Content.Shared.Maps;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Whitelist;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Xenobiology;

/// <summary>
/// Breeds that slimes only turn into after something unusual has happened to them.
/// </summary>
public sealed partial class SlimeSpecialMutationSystem : EntitySystem
{
    private const string HeatDamage = "Heat";

    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private TurfSystem _turf = default!;

    private readonly HashSet<Entity<GravityGeneratorComponent>> _generators = new();
    private readonly HashSet<Entity<GravityWellComponent>> _wells = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<XenoSlimeComponent, XenoSlimeLatchedEvent>(OnLatched);
        SubscribeLocalEvent<XenoSlimeComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<XenoSlimeComponent, DamageChangedEvent>(OnDamageChanged);
    }

    /// <summary>
    /// Finds what the slime could turn into, unless it is dead or going to already.
    /// </summary>
    private bool TryGetPending<T>(Entity<XenoSlimeComponent> ent, out SlimeSpecialMutation special, out T trigger)
        where T : SlimeMutationTrigger
    {
        special = default!;
        trigger = default!;
        if (ent.Comp.SpecialMutation != null
            || _prototype.Index(ent.Comp.Breed).Special is not { Trigger: T found } mutation
            || _mobState.IsDead(ent))
        {
            return false;
        }

        special = mutation;
        trigger = found;
        return true;
    }

    private void Mutate(Entity<XenoSlimeComponent> ent, SlimeSpecialMutation special)
    {
        ent.Comp.SpecialMutation = special.Breed;
        _popup.PopupEntity(Loc.GetString(special.Popup, ("slime", ent.Owner)), ent, PopupType.Medium);
    }

    private void OnLatched(Entity<XenoSlimeComponent> ent, ref XenoSlimeLatchedEvent args)
    {
        if (TryGetPending<FeedOnTileTrigger>(ent, out var special, out var trigger)
            && _turf.TryGetTileRef(Transform(args.Victim).Coordinates, out var tile)
            && trigger.Tiles.Contains(_turf.GetContentTileDefinition(tile.Value).ID))
        {
            Mutate(ent, special);
        }
    }

    private void OnInteractUsing(Entity<XenoSlimeComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled
            || !TryGetPending<AbsorbItemTrigger>(ent, out var special, out var trigger)
            || !_whitelist.IsWhitelistPass(trigger.Item, args.Used))
        {
            return;
        }

        args.Handled = true;
        QueueDel(args.Used);
        Mutate(ent, special);
    }

    private void OnDamageChanged(Entity<XenoSlimeComponent> ent, ref DamageChangedEvent args)
    {
        if (args.DamageDelta is not { } delta
            || !delta.DamageDict.TryGetValue(HeatDamage, out var heat)
            || heat <= 0
            || !TryGetPending<BurnTrigger>(ent, out var special, out var trigger))
        {
            return;
        }

        ent.Comp.RecentHeat += heat.Float();
        // An update can fall in the middle of the burning, so what came right before it counts as well.
        if (ent.Comp.RecentHeat + ent.Comp.PreviousHeat >= trigger.Damage)
            Mutate(ent, special);
    }

    /// <summary>
    /// Checks what does not come with an event. Called every time a slime updates.
    /// </summary>
    public void Update(Entity<XenoSlimeComponent> ent)
    {
        ent.Comp.PreviousHeat = ent.Comp.RecentHeat;
        ent.Comp.RecentHeat = 0f;
        if (TryGetPending<StrongGravityTrigger>(ent, out var special, out var trigger) && IsGravityStrong(ent, trigger.Range))
            Mutate(ent, special);
    }

    private bool IsGravityStrong(EntityUid uid, float range)
    {
        var coordinates = Transform(uid).Coordinates;
        _wells.Clear();
        _lookup.GetEntitiesInRange(coordinates, range, _wells);
        if (_wells.Count > 0)
            return true;

        _generators.Clear();
        _lookup.GetEntitiesInRange(coordinates, range, _generators);
        foreach (var generator in _generators)
        {
            if (generator.Comp.GravityActive)
                return true;
        }

        return false;
    }
}
