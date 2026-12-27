using Content.Shared.Body;
using Content.Shared.Cloning.Events;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Nutrition.Prototypes;
using Content.Shared._Polonium.Body;
using Content.Shared._Polonium.Genetics.Infusion;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Genetics.Infusion;

/// <summary>
/// Gives the effects of infused organs and the bonuses of their sets to the body.
/// </summary>
public sealed partial class InfusedOrganSystem : EntitySystem
{
    private static readonly ProtoId<SatiationTypePrototype> Hunger = "Hunger";
    private static readonly TimeSpan HungerInterval = TimeSpan.FromSeconds(5);

    [Dependency] private EntityQuery<BodyComponent> _bodyQuery = default!;
    [Dependency] private EntityQuery<InfusedOrganComponent> _infusedQuery = default!;
    [Dependency] private EntityQuery<OrganComponent> _organQuery = default!;
    [Dependency] private EntityQuery<ProstheticComponent> _prostheticQuery = default!;
    [Dependency] private EntityQuery<SatiationComponent> _satiationQuery = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private OrganRelationSystem _relation = default!;
    [Dependency] private SatiationSystem _satiation = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private StatusEffectsSystem _status = default!;

    private TimeSpan _nextHunger;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        if (now < _nextHunger)
            return;

        _nextHunger = now + HungerInterval;
        var query = EntityQueryEnumerator<InfusedBodyComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.Hunger > 0f && _satiationQuery.TryComp(uid, out var satiation))
                _satiation.ModifyValue((uid, satiation), Hunger, -comp.Hunger * (float) HungerInterval.TotalSeconds);
        }
    }

    [SubscribeLocalEvent]
    private void OnInserted(Entity<InfusedOrganComponent> ent, ref OrganGotInsertedEvent args)
    {
        Refresh(args.Target);
    }

    [SubscribeLocalEvent]
    private void OnRemoved(Entity<InfusedOrganComponent> ent, ref OrganGotRemovedEvent args)
    {
        Refresh(args.Target);
    }

    /// <summary>
    /// Cloning copies some components of the original, but the clone has normal organs so it could never lose them.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnCloning(Entity<InfusedBodyComponent> ent, ref CloningEvent args)
    {
        foreach (var (name, entry) in ent.Comp.Components)
        {
            if (args.Settings.Components.Contains(name))
                RemComp(args.CloneUid, entry.Component.GetType());
        }
    }

    private void Refresh(EntityUid uid)
    {
        if (TerminatingOrDeleted(uid) || _bodyQuery.CompOrNull(uid)?.Organs is not { } organs)
            return;

        var body = EnsureComp<InfusedBodyComponent>(uid);
        var effects = new HashSet<EntProtoId>();
        var components = new ComponentRegistry();
        var counts = new Dictionary<ProtoId<InfusionPrototype>, int>();
        body.Hunger = 0f;
        foreach (var organ in organs.ContainedEntities)
        {
            if (!_infusedQuery.TryComp(organ, out var infused))
                continue;

            counts[infused.Infusion] = counts.GetValueOrDefault(infused.Infusion) + 1;
            body.Hunger += infused.Hunger;
            foreach (var effect in infused.Effects)
            {
                effects.Add(effect);
            }
            foreach (var (name, entry) in infused.Components)
            {
                components.TryAdd(name, entry);
            }
        }

        foreach (var (id, count) in counts)
        {
            var infusion = ProtoMan.Index(id);
            if (infusion.BonusOrgans == 0 || count < infusion.BonusOrgans)
            {
                body.Bonuses.Remove(id);
                continue;
            }

            foreach (var effect in infusion.Effects)
            {
                effects.Add(effect);
            }
            foreach (var (name, entry) in infusion.Components)
            {
                components.TryAdd(name, entry);
            }

            if (body.Bonuses.Add(id) && infusion.BonusMessage is { } message)
                _popup.PopupEntity(Loc.GetString(message), uid, uid, PopupType.Large);
        }
        body.Bonuses.RemoveWhere(id => !counts.ContainsKey(id));

        UpdateEffects((uid, body), effects);
        UpdateComponents((uid, body), components);
        if (counts.Count == 0)
            RemComp(uid, body);
    }

    private void UpdateEffects(Entity<InfusedBodyComponent> ent, HashSet<EntProtoId> effects)
    {
        foreach (var effect in ent.Comp.Effects)
        {
            if (!effects.Contains(effect))
                _status.TryRemoveStatusEffect(ent, effect);
        }
        foreach (var effect in effects)
        {
            if (!ent.Comp.Effects.Contains(effect))
                _status.TrySetStatusEffectDuration(ent, effect);
        }
        ent.Comp.Effects = effects;
    }

    private void UpdateComponents(Entity<InfusedBodyComponent> ent, ComponentRegistry components)
    {
        var applied = new ComponentRegistry();
        foreach (var (name, entry) in ent.Comp.Components)
        {
            if (components.ContainsKey(name))
                applied[name] = entry;
            else
                RemComp(ent, entry.Component.GetType());
        }

        var adding = new ComponentRegistry();
        foreach (var (name, entry) in components)
        {
            if (!HasComp(ent, entry.Component.GetType()))
                adding[name] = entry;
        }
        EntityManager.AddComponents(ent, adding);

        foreach (var (name, entry) in adding)
        {
            applied[name] = entry;
        }
        ent.Comp.Components = applied;
    }

    #region Public API

    /// <summary>
    /// Replaces a random organ of the body with one from the infusion.
    /// Prosthetics and organs that are already from it are left alone.
    /// </summary>
    /// <returns>The new organ, null if there was nothing to replace.</returns>
    public EntityUid? TryInfuse(EntityUid uid, ProtoId<InfusionPrototype> id)
    {
        if (_bodyQuery.CompOrNull(uid)?.Organs is not { } organs)
            return null;

        var options = new List<(EntityUid Old, EntProtoId New)>();
        foreach (var proto in ProtoMan.Index(id).Organs)
        {
            if (!ProtoMan.Index(proto).TryComp<OrganComponent>(out var organ, Factory))
                continue;

            foreach (var old in organs.ContainedEntities)
            {
                if (_organQuery.CompOrNull(old)?.Category == organ.Category
                    && !_prostheticQuery.HasComp(old)
                    && _infusedQuery.CompOrNull(old)?.Infusion != id)
                {
                    options.Add((old, proto));
                }
            }
        }

        if (options.Count == 0)
            return null;

        var (removing, adding) = _random.Pick(options);
        var parent = CompOrNull<ChildOrganComponent>(removing)?.Parent;
        // removed right away so there are never 2 organs of the same category
        _container.Remove(removing, organs, force: true);
        QueueDel(removing);

        var spawned = SpawnAtPosition(adding, Transform(uid).Coordinates);
        if (!_container.Insert(spawned, organs, force: true))
        {
            Log.Error($"Failed to insert {ToPrettyString(spawned)} into {ToPrettyString(uid)}!");
            Del(spawned);
            return null;
        }

        if (parent is { } attached)
            _relation.Relate(attached, spawned);

        return spawned;
    }

    /// <summary>
    /// Whether the body has the bonus of the infusion.
    /// </summary>
    public bool HasBonus(EntityUid uid, ProtoId<InfusionPrototype> id)
    {
        return CompOrNull<InfusedBodyComponent>(uid)?.Bonuses.Contains(id) == true;
    }

    #endregion
}
