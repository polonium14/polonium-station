// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Actions.Components;
using Content.Shared.Body;
using Content.Shared.Cloning.Events;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Forensics;
using Content.Shared.Forensics.Components;
using Content.Shared.GameTicking;
using Content.Shared.Mobs.Systems;
using Content.Shared.Polymorph;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;
using Content.Shared.Trigger.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Robust.Shared.Utility;
using System.Linq;
using System.Text;

namespace Content.Shared._Polonium.Genetics.Mutations;

/// <summary>
/// Adds, removes and moves mutations between mobs.
/// Every change is made by the server only, because it depends on data that clients must not know (dormant genome, bases).
/// </summary>
public sealed partial class MutationSystem : EntitySystem
{
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MobStateSystem _mob = default!;
    [Dependency] private MutationRelaySystem _relay = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private StatusEffectsSystem _status = default!;
    [Dependency] private EntityQuery<ActionComponent> _actionQuery = default!;
    [Dependency] private EntityQuery<DnaComponent> _dnaQuery = default!;
    [Dependency] private EntityQuery<MutatableComponent> _mutatableQuery = default!;
    [Dependency] private EntityQuery<MutationComponent> _query = default!;
    [Dependency] private EntityQuery<RemovesMutationComponent> _removesQuery = default!;

    /// <summary>
    /// All mutation prototypes and their respective <see cref="MutationComponent"/>.
    /// </summary>
    public Dictionary<EntProtoId<MutationComponent>, MutationComponent> AllMutations = new();

    /// <summary>
    /// How many mutation prototypes there are in total.
    /// </summary>
    public int MutationCount;

    /// <summary>
    /// All mutation ids which don't have <c>locked: true</c> and have no mutation recipe.
    /// </summary>
    public HashSet<EntProtoId<MutationComponent>> UnlockedMutations = new();

    /// <summary>
    /// Per-round data for each mutation, e.g. its bases.
    /// Server only as clients knowing every mutation would be silly.
    /// </summary>
    /// <remarks>
    /// Round entities WYCI
    /// </remarks>
    public Dictionary<EntProtoId<MutationComponent>, MutationData> RoundData = new();
    private HashSet<int> MutationNumbers = new();

    private static readonly ProtoId<DamageTypePrototype> Cellular = "Cellular";

    public override void Initialize()
    {
        base.Initialize();

        LoadRecipes();
        LoadPrototypes();
    }

    [SubscribeLocalEvent(after: [typeof(BodySystem)])]
    private void OnMapInit(Entity<MutatableComponent> ent, ref MapInitEvent args)
    {
        var container = _container.EnsureContainer<Container>(ent.Owner, ent.Comp.ContainerId);
        container.OccludesLight = false; // let glowy mutation shine

        if (_net.IsClient) // no rolling stuff
            return;

        AddRandomDormant(ent); // give random dormant mutations

        foreach (var (id, chance) in ent.Comp.DefaultMutations)
        {
            if (_random.Prob(chance))
                AddMutation(ent.AsNullable(), id, automatic: true);
        }

    }

    [SubscribeLocalEvent]
    private void OnPolymorphed(Entity<MutatableComponent> ent, ref PolymorphedEvent args)
    {
        var target = args.NewEntity;
        if (ent.Owner != args.OldEntity || !_mutatableQuery.TryComp(target, out var comp))
            return;

        Log.Debug($"Transferring {ent.Comp.Mutations.Count} mutations to {ToPrettyString(target)}!");
        var dna = GetDna(ent);
        TransferMutations(ent, (target, comp));
        if (dna is {} oldDna)
            SetDna(target, oldDna); // don't change dna by reapplying mutations
    }

    [SubscribeLocalEvent]
    private void OnDnaScrambled(Entity<MutatableComponent> ent, ref DnaScrambledEvent args)
    {
        ClearMutations(ent.AsNullable()); // currently it's only raised on server
        Scramble(ent);
    }

    /// <summary>
    /// A clone gets the genome of the original, but none of its active mutations.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnCloning(Entity<MutatableComponent> ent, ref CloningEvent args)
    {
        // changelings clone onto themselves when transforming, don't mess up genomes that are already in use
        if (_mutatableQuery.TryComp(args.CloneUid, out var comp) && comp.Mutations.Count == 0)
        {
            comp.Dormant = new(ent.Comp.Dormant);
            RemComp<ScannedGenomeComponent>(args.CloneUid);
        }

        // here and not in the relay system, because an event can have only one subscriber for each component
        _relay.RelayEvent(ent.AsNullable(), ref args);
    }

    private void MutationAdded(Entity<MutatableComponent> ent, Entity<MutationComponent> mutation, EntityUid? user, bool automatic)
    {
        var id = GetID(mutation);
        ent.Comp.Mutations[id] = mutation;
        DirtyField(ent, ent.Comp, nameof(MutatableComponent.Mutations));
        mutation.Comp.Target = ent.Owner;
        Dirty(mutation);

        // before anything else reacts to the new mutation, because both of them can change the same thing
        if (_removesQuery.TryComp(mutation, out var removes))
        {
            foreach (var other in removes.Removes)
            {
                RemoveMutation(ent.AsNullable(), other, user, automatic: automatic);
            }
        }

        RefreshInstability(ent, automatic);
        if (!automatic)
            _popup.PopupEntity(Loc.GetString(id + "-mutated"), ent, ent, PopupType.MediumCaution);

        // the mob goes first, because the mutation itself can polymorph it and move everything to a new body
        var ev = new MutationAddedEvent(ent, mutation, id, user, automatic);
        RaiseLocalEvent(ent, ref ev);
        RaiseLocalEvent(mutation, ref ev);
    }

    private void MutationRemoved(Entity<MutatableComponent> ent, Entity<MutationComponent> mutation, EntityUid? user, bool automatic)
    {
        // this is done before the events are raised so monkified is removed from the original body properly
        var id = GetID(mutation);
        ent.Comp.Mutations.Remove(id);
        DirtyField(ent, ent.Comp, nameof(MutatableComponent.Mutations));

        RefreshInstability(ent, automatic);
        if (!automatic && Loc.TryGetString(id + "-removed", out var popup))
            _popup.PopupEntity(popup, ent, ent, PopupType.MediumCaution);

        var ev = new MutationRemovedEvent(ent, mutation, id, user, automatic);
        RaiseLocalEvent(ent, ref ev);
        RaiseLocalEvent(mutation, ref ev);

        // it can still exist until the end of the tick, but it must not do anything to the mob anymore
        if (mutation.Comp.Target == ent.Owner)
            mutation.Comp.Target = null;
    }

    [SubscribeLocalEvent]
    private void OnRoundRestart(RoundRestartCleanupEvent args)
    {
        RoundData.Clear();
        MutationNumbers.Clear();
    }

    [SubscribeLocalEvent]
    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        if (!args.WasModified<MutationRecipePrototype>() && !args.WasModified<EntityPrototype>())
            return;

        // mutations with a recipe aren't unlocked, so it has to be loaded first
        LoadRecipes();
        LoadPrototypes();
    }

    private void LoadPrototypes()
    {
        MutationCount = 0;
        AllMutations.Clear();
        UnlockedMutations.Clear();
        var name = Factory.CompName<MutationComponent>();
        foreach (var proto in ProtoMan.EnumeratePrototypes<EntityPrototype>())
        {
            if (!proto.TryComp<MutationComponent>(name, out var comp))
                continue;

            MutationCount++;
            AllMutations[proto.ID] = comp;
            if (comp.Locked || HasRecipe(proto.ID))
                continue;

            UnlockedMutations.Add(proto.ID);
        }
    }

    private LocId? InstabilityPopup(int instability)
        => instability switch
        {
            // 0-10
            < 10 => null,
            // 10-30
            < 30 => "genetics-instability-warning-shiver",
            // 30-40
            < 40 => "genetics-instability-warning-cold",
            // 40-60
            < 60 => "genetics-instability-warning-sick",
            // 60-80
            < 80 => "genetics-instability-warning-skin-moving",
            // 80-100
            < 100 => "genetics-instability-warning-cells-burning",
            // 100+
            _ => "genetics-instability-warning-dna-exploding"
        };

    #region Public API

    /// <summary>
    /// On server, gets the round data for a given mutation or creates it if it doesn't exist.
    /// On client, this always returns null, it can only be gotten through BUI state.
    /// </summary>
    public MutationData? GetRoundData([ForbidLiteral] EntProtoId<MutationComponent>? id)
    {
        if (_net.IsClient || id is null) return null;

        if (RoundData.TryGetValue(id.Value, out var data))
            return data;

        data = new MutationData();
        int number = _random.Next(1, MutationCount);
        while (MutationNumbers.Contains(number))
        {
            // double the number space so it doesnt take a really long time with a lot of mutations trying to roll 1/N chance
            number = _random.Next(1, MutationCount * 2);
        }
        data.Scramble(_random, number);
        RoundData[id.Value] = data;
        MutationNumbers.Add(number);
        return data;
    }

    public MutationData? GetRoundData(EntityUid uid)
        => GetRoundData(GetID(uid));

    /// <summary>
    /// Returns the rarity of a mutation, throwing if the id is invalid.
    /// </summary>
    public MutationRarity GetRarity([ForbidLiteral] EntProtoId<MutationComponent> id)
        => AllMutations[id].Rarity;

    /// <summary>
    /// Gets the ID of a mutation, or throws if it isn't valid.
    /// </summary>
    public EntProtoId<MutationComponent> GetID(EntityUid mutation)
    {
        DebugTools.Assert(_query.HasComp(mutation), $"GetID called with non-mutation entity {ToPrettyString(mutation)}");
        if (Prototype(mutation)?.ID is not {} id)
            throw new InvalidOperationException($"GetID called with non-prototyped entity {ToPrettyString(mutation)}");
        // it's assumed that if the entity has the component the prototype also has it.
        return id;
    }

    /// <summary>
    /// Returns true if a mutation is foreign to an entity, i.e. not present in Dormant.
    /// </summary>
    public bool IsForeign(MutatableComponent comp, [ForbidLiteral] EntProtoId<MutationComponent> id)
        => !comp.Dormant.Contains(id);

    /// <summary>
    /// Get the total instability of a mutatable entity.
    /// Returns 0 if the entity is not mutatable.
    /// </summary>
    public int GetInstability(EntityUid uid)
        => _mutatableQuery.CompOrNull(uid)?.TotalInstability ?? 0;

    /// <summary>
    /// Returns true if an entity has <see cref="MutatableComponent"/>.
    /// </summary>
    public bool IsMutatable(EntityUid uid) => _mutatableQuery.HasComp(uid);

    /// <summary>
    /// Returns true if an entity has a specific mutation active.
    /// </summary>
    public bool HasMutation(Entity<MutatableComponent?> ent, [ForbidLiteral] EntProtoId<MutationComponent> id)
        => _mutatableQuery.Resolve(ent, ref ent.Comp) && ent.Comp.Mutations.ContainsKey(id);

    /// <summary>
    /// Returns true if an entity can currently mutate.
    /// Corpses cannot mutate because the body has to do work to change every cell.
    /// </summary>
    public bool CanMutate(EntityUid uid)
        => IsMutatable(uid) && !_mob.IsDead(uid);

    public Entity<MutatableComponent>? GetMutatable(EntityUid uid, bool force = true)
        => _mutatableQuery.TryComp(uid, out var comp) && (force || !_mob.IsDead(uid))
           ? (uid, comp)
           : null;

    /// <summary>
    /// Returns the mob a mutation is applied to, or null if the entity is not a mutation.
    /// </summary>
    public EntityUid? GetMutationTarget(EntityUid uid)
        => _query.CompOrNull(uid)?.Target;

    /// <summary>
    /// Tries to add a mutation to an entity, returning true if it succeeded.
    /// Instability increases if the mutation <see cref="IsForeign"/>.
    /// Automatic mutations (from DefaultMutations etc) don't show a popup or polymorph etc.
    /// Does nothing on the client.
    /// </summary>
    public bool AddMutation(Entity<MutatableComponent?> ent, [ForbidLiteral] EntProtoId<MutationComponent> id,
        EntityUid? user = null, bool automatic = false)
    {
        if (_net.IsClient || !_mutatableQuery.Resolve(ent, ref ent.Comp))
            return false;

        if (_mob.IsDead(ent))
            return false;

        if (ent.Comp.Mutations.ContainsKey(id))
            return false; // already have it chuddy

        if (!AllMutations.TryGetValue(id, out var mutation))
            return false; // doesn't exist

        foreach (var good in mutation.Required)
        {
            if (!ent.Comp.Mutations.ContainsKey(good))
                return false; // required mutation missing
        }

        foreach (var bad in mutation.Conflicts)
        {
            if (ent.Comp.Mutations.ContainsKey(bad))
                return false; // conflicting mutation found
        }

        if (!TrySpawnInContainer(id, ent, ent.Comp.ContainerId, out var mutEnt))
            return false; // inserting failed

        var uid = mutEnt.Value;
        Log.Debug($"Added mutation {ToPrettyString(uid)} to {ToPrettyString(ent)}");
        MutateDna(ent, mutation.Difficulty / 4);
        MutationAdded((ent, ent.Comp), (uid, _query.Comp(uid)), user, automatic);
        return true;
    }

    /// <summary>
    /// Add multiple mutations, returning true if any of them succeeded.
    /// </summary>
    public bool AddMutations(Entity<MutatableComponent?> ent, [ForbidLiteral] IEnumerable<EntProtoId<MutationComponent>> ids, EntityUid? user = null)
    {
        var added = false;
        foreach (var id in ids)
        {
            added |= AddMutation(ent, id, user);
        }
        return added;
    }

    /// <summary>
    /// Tries to activate a dormant mutation, does nothing if the mutation is not present in Dormant.
    /// Won't add instability to the entity.
    /// </summary>
    public bool ActivateMutation(Entity<MutatableComponent?> ent, [ForbidLiteral] EntProtoId<MutationComponent> id, EntityUid? user = null)
    {
        if (!_mutatableQuery.Resolve(ent, ref ent.Comp))
            return false;

        return !IsForeign(ent.Comp, id) && AddMutation(ent, id, user);
    }

    /// <summary>
    /// <see cref="AddMutations"/> for activation.
    /// Returns true if any dormant mutations were added.
    /// </summary>
    public bool ActivateMutations(Entity<MutatableComponent?> ent, [ForbidLiteral] IEnumerable<EntProtoId<MutationComponent>> ids, EntityUid? user = null)
    {
        var activated = false;
        foreach (var id in ids)
        {
            activated |= ActivateMutation(ent, id, user);
        }

        return activated;
    }

    /// <summary>
    /// Get a mutation by id, or null if it isn't present.
    /// </summary>
    public Entity<MutationComponent>? GetMutation(Entity<MutatableComponent> ent, [ForbidLiteral] EntProtoId<MutationComponent> id)
        => ent.Comp.Mutations.TryGetValue(id, out var uid) && _query.TryComp(uid, out var comp)
            ? (uid, comp)
            : null;

    /// <summary>
    /// Removes a mutation from the given mob, returning true if it succeeded.
    /// Does nothing on the client.
    /// </summary>
    public bool RemoveMutation(Entity<MutatableComponent?> ent, [ForbidLiteral] EntProtoId<MutationComponent> id,
        EntityUid? user = null, bool automatic = false)
    {
        if (_net.IsClient || !_mutatableQuery.Resolve(ent, ref ent.Comp))
            return false;

        if (_mob.IsDead(ent))
            return false;

        if (GetMutation((ent, ent.Comp), id) is not {} mutation)
            return false; // didn't have it anyways chuddy

        foreach (var existing in ent.Comp.Mutations.Values)
        {
            var comp = _query.Comp(existing);
            if (comp.Required.Contains(id))
                return false; // other mutations depend on it
        }

        Log.Debug($"Removed mutation {ToPrettyString(mutation)} from {ToPrettyString(ent)}");
        MutateDna(ent);
        MutationRemoved((ent, ent.Comp), mutation, user, automatic);

        QueueDel(mutation);
        return true;
    }

    /// <summary>
    /// Removes multiple mutations, returning true if any of them succeeded.
    /// </summary>
    public bool RemoveMutations(Entity<MutatableComponent?> ent, [ForbidLiteral] IEnumerable<EntProtoId<MutationComponent>> ids, EntityUid? user = null)
    {
        var removed = false;
        foreach (var id in ids)
        {
            removed |= RemoveMutation(ent, id, user);
        }
        return removed;
    }

    /// <summary>
    /// Removes all active and dormant mutations from a mob, even if it's dead.
    /// </summary>
    public void ClearMutations(Entity<MutatableComponent?> ent, EntityUid? user = null)
    {
        if (_net.IsClient || !_mutatableQuery.Resolve(ent, ref ent.Comp))
            return;

        // copied because the event handlers can change it
        foreach (var uid in ent.Comp.Mutations.Values.ToArray())
        {
            if (_query.TryComp(uid, out var comp))
                MutationRemoved((ent, ent.Comp), (uid, comp), user, automatic: true);
            QueueDel(uid);
        }

        ent.Comp.Dormant.Clear();
    }

    /// <summary>
    /// Removes all dormant mutations from a mob which are not activated.
    /// </summary>
    public void ClearUnusedDormant(Entity<MutatableComponent> ent)
    {
        ent.Comp.Dormant.RemoveAll(id => !ent.Comp.Mutations.ContainsKey(id));
    }

    /// <summary>
    /// Add random dormant mutations until there are enough of them.
    /// </summary>
    public void AddRandomDormant(Entity<MutatableComponent> ent)
    {
        if (_net.IsClient)
            return;

        // active foreign mutations can't be picked, or they would stop counting towards instability
        var pool = new List<EntProtoId<MutationComponent>>();
        foreach (var id in UnlockedMutations)
        {
            if (!ent.Comp.Dormant.Contains(id) && !ent.Comp.Mutations.ContainsKey(id))
                pool.Add(id);
        }

        // add enough random dormant mutations so there will be enough sequences.
        while (ent.Comp.Dormant.Count < ent.Comp.MaxDormant && pool.Count > 0)
        {
            ent.Comp.Dormant.Add(_random.PickAndTake(pool));
        }

        // don't have dormant mutation as first item
        _random.Shuffle(ent.Comp.Dormant);
    }

    /// <summary>
    /// DNA scrambling logic for scrambler implant and console scramble button.
    /// </summary>
    public void Scramble(Entity<MutatableComponent> ent)
    {
        AddRandomDormant(ent);
        MutateDna(ent, rolls: 16);
        RemComp<ScannedGenomeComponent>(ent); // have to rescan it now chud
    }

    /// <summary>
    /// Moves the whole genome, active and dormant, from one mob to another. The old genome of the target is lost.
    /// </summary>
    public void TransferMutations(Entity<MutatableComponent> ent, Entity<MutatableComponent> target, EntityUid? user = null)
    {
        if (_net.IsClient)
            return;

        // remove any mutations it had previously
        ClearMutations(target.AsNullable(), user);

        target.Comp.Dormant.AddRange(ent.Comp.Dormant);

        // changing bodies doesn't buy more time
        TimeSpan? meltingEnd = null;
        if (IsUnstable(ent.Comp) && _status.TryGetTime(ent, ent.Comp.MeltingEffect, out var melting))
            meltingEnd = melting.EndEffectTime;

        // transfer the mutation entities
        Log.Debug($"Transferring {ent.Comp.Mutations.Count} mutations from {ToPrettyString(ent)} to {ToPrettyString(target)}");
        var container = _container.EnsureContainer<Container>(target.Owner, target.Comp.ContainerId);
        foreach (var mutation in ent.Comp.Mutations.Values.ToArray())
        {
            Log.Debug($"- {ToPrettyString(mutation)}");
            var comp = _query.Comp(mutation);
            MutationRemoved(ent, (mutation, comp), user, automatic: true);
            if (_container.Insert(mutation, container, force: true))
                MutationAdded(target, (mutation, comp), user, automatic: true);
            else
                QueueDel(mutation);
        }

        if (meltingEnd is { } end && IsUnstable(target.Comp))
        {
            var left = end - _timing.CurTime;
            _status.TrySetStatusEffectDuration(target, target.Comp.MeltingEffect, left > TimeSpan.Zero ? left : TimeSpan.FromSeconds(1));
        }

        ent.Comp.Dormant.Clear();
    }

    /// <summary>
    /// Randomizes <c>rolls</c> letters of the entity's forensics DNA.
    /// </summary>
    public void MutateDna(EntityUid uid, int rolls = 4)
    {
        if (_net.IsClient || !_dnaQuery.TryComp(uid, out var comp) || comp.DNA is not {} dna)
            return;

        var builder = new StringBuilder(dna);
        var max = dna.Length;
        for (int i = 0; i < rolls; i++)
        {
            var n = _random.Next(0, max);
            builder[n] = _random.Pick(MutationData.ATGC);
        }

        SetDna((uid, comp), builder.ToString());
    }

    public string? GetDna(EntityUid uid)
        => _dnaQuery.CompOrNull(uid)?.DNA;

    public void SetDna(Entity<DnaComponent?> ent, string dna)
    {
        if (!_dnaQuery.Resolve(ent, ref ent.Comp, false) || ent.Comp.DNA == dna)
            return;

        ent.Comp.DNA = dna;
        Dirty(ent, ent.Comp);

        var ev = new GenerateDnaEvent()
        {
            Owner = ent.Owner,
            DNA = ent.Comp.DNA
        };
        RaiseLocalEvent(ent, ref ev);
    }

    /// <summary>
    /// Gets the total genetic damage of a mob, 0 if it isn't damageable.
    /// </summary>
    public int GetGeneticDamage(EntityUid mob)
    {
        if (!TryComp<DamageableComponent>(mob, out var damageable))
            return 0;

        var damage = _damageable.GetPositiveDamage((mob, damageable));
        return damage.DamageDict.TryGetValue(Cellular, out var value)
            ? value.Int()
            : 0;
    }

    /// <summary>
    /// Counts the instability of all foreign mutations again and starts or stops the DNA melting.
    /// </summary>
    private void RefreshInstability(Entity<MutatableComponent> ent, bool automatic)
    {
        var total = 0;
        foreach (var (id, uid) in ent.Comp.Mutations)
        {
            if (IsForeign(ent.Comp, id) && _query.TryComp(uid, out var comp))
                total += comp.Instability;
        }

        if (total == ent.Comp.TotalInstability)
            return;

        ent.Comp.TotalInstability = total;
        DirtyField(ent, ent.Comp, nameof(MutatableComponent.TotalInstability));

        if (!automatic && InstabilityPopup(total) is {} key)
            _popup.PopupEntity(Loc.GetString(key), ent, ent);

        if (!IsUnstable(ent.Comp))
            _status.TryRemoveStatusEffect(ent, ent.Comp.MeltingEffect);
        else if (!_status.HasStatusEffect(ent, ent.Comp.MeltingEffect)) // more mutations don't buy more time
            _status.TrySetStatusEffectDuration(ent, ent.Comp.MeltingEffect, ent.Comp.MeltDuration);
    }

    /// <summary>
    /// Returns true if there is so much instability that the DNA melts.
    /// </summary>
    public static bool IsUnstable(MutatableComponent comp)
        => comp.TotalInstability >= comp.MaxInstability;

    /// <summary>
    /// Helper for abilities to get the mutation from their action.
    /// </summary>
    public Entity<MutationComponent>? GetActionMutation(EntityUid uid)
    {
        if (_actionQuery.CompOrNull(uid)?.Container is not {} mutation)
            return null;

        if (!_query.TryComp(mutation, out var comp))
            return null;

        return (mutation, comp);
    }

    #endregion
}
