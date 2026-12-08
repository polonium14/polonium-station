using Content.Shared.Body.Components;
using Content.Shared.Body.Events;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Content.Shared.Forensics;
using Content.Shared.Forensics.Components;
using Content.Shared.Forensics.Systems;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Body;

/// <summary>
/// Blood groups. A body's group follows from its DNA, so donated blood, which carries the donor's DNA, keeps
/// its group in a bag or a syringe. Blood that fits stays in the bloodstream and counts as blood; blood that
/// does not is metabolised like any foreign blood and harms the recipient. Blood of another reagent can fit
/// too (human blood in a Vox): it turns into the recipient's own blood, at a loss.
/// </summary>
public sealed partial class BloodGroupSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private ForensicsSystem _forensics = default!;
    [Dependency] private SharedSolutionContainerSystem _solutions = default!;

    public override void Initialize()
    {
        base.Initialize();

        // Bloodstream itself keeps the body's own blood out of metabolism; this adds blood from donors that fits.
        SubscribeLocalEvent<DnaComponent, MetabolismExclusionEvent>(OnMetabolismExclusion);
        SubscribeLocalEvent<DnaComponent, SolutionChangedEvent>(OnSolutionChanged);
        SubscribeLocalEvent<BloodGroupTraitComponent, MapInitEvent>(OnTraitMapInit);
    }

    /// <summary>
    /// The group follows from the DNA, which donated blood carries, so the chosen group is made by rerolling the
    /// DNA until it gives that group.
    /// </summary>
    private void OnTraitMapInit(Entity<BloodGroupTraitComponent> ent, ref MapInitEvent args)
    {
        // Random, and traits are applied by the server anyway.
        if (_net.IsClient
            || !TryComp<BloodstreamComponent>(ent, out var bloodstream)
            || !TryComp<DnaComponent>(ent, out var dna)
            || bloodstream.BloodReferenceSolution.Contents.Count == 0)
            return;

        var reagent = bloodstream.BloodReferenceSolution.Contents[0].Reagent.Prototype;
        if (!_proto.TryIndex<BloodGroupSetPrototype>(reagent, out var set))
            return;

        // Only the antigens this blood knows: a Vox choosing A Rh+ is Rh+.
        var wanted = new HashSet<string>(ent.Comp.Antigens);
        wanted.RemoveWhere(a => !set.Groups.Exists(g => g.Antigens.Contains(a)));
        if (!set.Groups.Exists(g => g.Antigens.SetEquals(wanted)))
            return;

        // The rarest group is 1 in 100; a thousand tries miss it about once in twenty thousand spawns.
        for (var i = 0; i < 1000; i++)
        {
            var candidate = _forensics.GenerateDNA();
            if (GetGroup(reagent, candidate)?.Antigens.SetEquals(wanted) != true)
                continue;

            dna.DNA = candidate;
            var ev = new GenerateDnaEvent { Owner = ent.Owner, DNA = candidate };
            RaiseLocalEvent(ent.Owner, ref ev);
            Dirty(ent.Owner, dna);
            return;
        }

        Log.Warning($"No DNA found for the chosen blood group of {ToPrettyString(ent)}.");
    }

    /// <summary>
    /// Fitting blood of another reagent turns into the body's own blood as soon as it enters the bloodstream,
    /// since only a body's own blood counts towards its blood level.
    /// </summary>
    private void OnSolutionChanged(Entity<DnaComponent> ent, ref SolutionChangedEvent args)
    {
        if (!TryComp<BloodstreamComponent>(ent, out var bloodstream)
            || bloodstream.BloodReferenceSolution.Contents.Count == 0
            || !_solutions.ResolveSolution(ent.Owner, bloodstream.BloodSolutionName, ref bloodstream.BloodSolution, out var blood)
            || args.Solution.Owner != bloodstream.BloodSolution.Value.Owner)
            return;

        var own = bloodstream.BloodReferenceSolution.Contents[0].Reagent;
        List<(ReagentId Reagent, FixedPoint2 Quantity, float Efficiency)>? convert = null;
        foreach (var (reagent, quantity) in blood.Contents)
        {
            if (reagent.Prototype == own.Prototype
                || !_proto.TryIndex<BloodGroupSetPrototype>(reagent.Prototype, out var set)
                || set.ForeignEfficiency <= 0
                || !Fits((ent, bloodstream, ent.Comp), reagent))
                continue;

            convert ??= new();
            convert.Add((reagent, quantity, set.ForeignEfficiency));
        }

        if (convert == null)
            return;

        foreach (var (reagent, quantity, efficiency) in convert)
        {
            _solutions.RemoveReagent(bloodstream.BloodSolution.Value, reagent, quantity);
            _solutions.TryAddReagent(bloodstream.BloodSolution.Value, own, quantity * efficiency, out _);
        }
    }

    private void OnMetabolismExclusion(Entity<DnaComponent> ent, ref MetabolismExclusionEvent args)
    {
        if (!TryComp<BloodstreamComponent>(ent, out var bloodstream)
            || !_solutions.TryGetSolution(ent.Owner, bloodstream.BloodSolutionName, out _, out var blood))
            return;

        foreach (var (reagent, _) in blood.Contents)
        {
            if (!args.Reagents.Contains(reagent) && Fits((ent, bloodstream, ent.Comp), reagent))
                args.Reagents.Add(reagent);
        }
    }

    /// <summary>
    /// The group of a body, or null when its blood has no groups or its DNA is unknown.
    /// </summary>
    public BloodGroup? GetGroup(Entity<BloodstreamComponent?, DnaComponent?> body)
    {
        if (!Resolve(body, ref body.Comp1, false)
            || !Resolve(body, ref body.Comp2, false)
            || body.Comp1.BloodReferenceSolution.Contents.Count == 0)
            return null;

        return GetGroup(body.Comp1.BloodReferenceSolution.Contents[0].Reagent.Prototype, body.Comp2.DNA);
    }

    /// <summary>
    /// The group of blood with this reagent and DNA. Null when the reagent has no groups or the DNA is missing
    /// or unknown: such blood fits anyone of the same reagent.
    /// </summary>
    public BloodGroup? GetGroup(string reagent, string? dna)
    {
        if (string.IsNullOrEmpty(dna)
            || dna == Loc.GetString("forensics-dna-unknown")
            || !_proto.TryIndex<BloodGroupSetPrototype>(reagent, out var set)
            || set.Groups.Count == 0)
            return null;

        var total = 0f;
        foreach (var group in set.Groups)
        {
            total += group.Weight;
        }

        var roll = StableHash(dna) / (double) uint.MaxValue * total;
        foreach (var group in set.Groups)
        {
            roll -= group.Weight;
            if (roll <= 0)
                return group;
        }

        return set.Groups[^1];
    }

    /// <summary>
    /// Whether this blood can stay in the body's bloodstream: the body's own blood, blood of the same reagent
    /// whose antigens the body also has, or blood of another reagent that may cross over, see FitsForeign.
    /// </summary>
    public bool Fits(Entity<BloodstreamComponent?, DnaComponent?> body, ReagentId blood)
    {
        if (!Resolve(body, ref body.Comp1, false))
            return false;

        if (!IsBloodOf(body.Comp1, blood.Prototype))
            return FitsForeign(body, blood);

        Resolve(body, ref body.Comp2, false);
        var donorDna = GetDna(blood);
        if (donorDna != null && donorDna == body.Comp2?.DNA)
            return true;

        if (GetGroup(blood.Prototype, donorDna) is not { } donor)
            return true;

        // A recipient of unknown group takes only universal blood.
        return GetGroup(body) is { } recipient && donor.Antigens.IsSubsetOf(recipient.Antigens);
    }

    /// <summary>
    /// Blood of another reagent fits when it may cross over at all and its antigens fit those the body's
    /// own blood knows: human A or B mean nothing to a Vox, only RhD does.
    /// </summary>
    private bool FitsForeign(Entity<BloodstreamComponent?, DnaComponent?> body, ReagentId blood)
    {
        if (!_proto.TryIndex<BloodGroupSetPrototype>(blood.Prototype, out var donorSet)
            || donorSet.ForeignEfficiency <= 0
            || body.Comp1!.BloodReferenceSolution.Contents.Count == 0
            || !_proto.TryIndex<BloodGroupSetPrototype>(body.Comp1.BloodReferenceSolution.Contents[0].Reagent.Prototype, out var ownSet))
            return false;

        if (GetGroup(blood.Prototype, GetDna(blood)) is not { } donor)
            return true;

        if (GetGroup(body) is not { } recipient)
            return false;

        foreach (var antigen in donor.Antigens)
        {
            if (!recipient.Antigens.Contains(antigen) && ownSet.Groups.Exists(g => g.Antigens.Contains(antigen)))
                return false;
        }

        return true;
    }

    private static bool IsBloodOf(BloodstreamComponent bloodstream, string reagent)
    {
        foreach (var (own, _) in bloodstream.BloodReferenceSolution)
        {
            if (own.Prototype == reagent)
                return true;
        }

        return false;
    }

    private static string? GetDna(ReagentId blood)
    {
        if (blood.Data == null)
            return null;

        foreach (var data in blood.Data)
        {
            if (data is DnaData dna)
                return dna.DNA;
        }

        return null;
    }

    /// <summary>
    /// FNV-1a: the same on client and server, unlike <see cref="string.GetHashCode()"/>.
    /// </summary>
    private static uint StableHash(string text)
    {
        var hash = 2166136261u;
        foreach (var c in text)
        {
            hash ^= c;
            hash *= 16777619u;
        }

        return hash;
    }
}
