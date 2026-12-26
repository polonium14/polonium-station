using System.Linq;
using Content.Shared._Polonium.Forensics;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Forensics.Components;
using Content.Shared.Inventory;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Forensics;

/// <summary>
/// Ages of traces, gunshot residue, chemicals in the scan report and fingerprints shown by silver nitrate.
/// </summary>
public sealed partial class ForensicTracesSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private LatentBloodSystem _latent = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedSolutionContainerSystem _solutions = default!;

    private static readonly TimeSpan OneMinute = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan FewMinutes = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan OldTrace = TimeSpan.FromMinutes(30);

    /// <summary>
    /// Age at which gunshot and cleaning residue becomes hard to make out.
    /// </summary>
    private static readonly TimeSpan ResidueFaintAfter = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Age at which gunshot and cleaning residue is gone.
    /// </summary>
    private static readonly TimeSpan ResidueGoneAfter = TimeSpan.FromMinutes(20);

    private static readonly TimeSpan SilverNitrateDuration = TimeSpan.FromMinutes(2);

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ForensicsComponent, ForensicEvidenceLeftEvent>(OnEvidenceLeft);
        SubscribeLocalEvent<ForensicsComponent, ForensicsCleanedEvent>(OnCleaned);
        SubscribeLocalEvent<ForensicTracesComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<ForensicScanEvent>(OnScan);
    }

    private void OnEvidenceLeft(Entity<ForensicsComponent> ent, ref ForensicEvidenceLeftEvent args)
    {
        EnsureComp<ForensicTracesComponent>(ent).LeftAt[args.Evidence] = _timing.CurTime;
    }

    private void OnCleaned(Entity<ForensicsComponent> ent, ref ForensicsCleanedEvent args)
    {
        // Some blood gets here without the event about leaving evidence, so the component may still be missing.
        var traces = EnsureComp<ForensicTracesComponent>(ent);

        // Gunshot residue stays, wiping only takes off prints, fibers and blood. Neither do the residues of earlier
        // cleaning go away, and without their time they would never wear off.
        foreach (var trace in traces.LeftAt.Keys.Except(ent.Comp.Residues).ToArray())
        {
            traces.LeftAt.Remove(trace);
        }

        traces.LatentDnas.UnionWith(args.Dnas);
        traces.PrintsRevealedUntil = TimeSpan.Zero;
    }

    private void OnExamined(Entity<ForensicTracesComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange
            || _timing.CurTime >= ent.Comp.PrintsRevealedUntil
            || !TryComp<ForensicsComponent>(ent, out var forensics)
            || forensics.Fingerprints.Count == 0)
            return;

        args.PushMarkup(Loc.GetString("forensic-silver-nitrate-examine",
            ("prints", string.Join(", ", forensics.Fingerprints))));
    }

    /// <summary>
    /// Makes the fingerprints on an entity visible to anyone who looks closely.
    /// </summary>
    /// <returns>False if there are no fingerprints on it.</returns>
    public bool TryRevealFingerprints(EntityUid uid)
    {
        if (!TryComp<ForensicsComponent>(uid, out var forensics) || forensics.Fingerprints.Count == 0)
            return false;

        var traces = EnsureComp<ForensicTracesComponent>(uid);
        if (_timing.CurTime >= traces.PrintsRevealedUntil)
            _popup.PopupEntity(Loc.GetString("forensic-silver-nitrate-reveal", ("target", uid)), uid);

        traces.PrintsRevealedUntil = _timing.CurTime + SilverNitrateDuration;
        return true;
    }

    /// <summary>
    /// Leaves gunshot residue on an entity.
    /// </summary>
    public void AddGunshotResidue(EntityUid uid, string round)
    {
        EnsureComp<ForensicTracesComponent>(uid).GunshotResidue[round] = _timing.CurTime;
    }

    /// <summary>
    /// Washes gunshot residue off, for soap and water on the hands or a washing machine.
    /// </summary>
    public void ClearGunshotResidue(Entity<ForensicTracesComponent?> ent)
    {
        if (Resolve(ent, ref ent.Comp, false))
            ent.Comp.GunshotResidue.Clear();
    }

    private void OnScan(ref ForensicScanEvent args)
    {
        if (TryComp<ForensicTracesComponent>(args.Target, out var traces))
            AddAges(args.Scanner, traces, args.Ages);

        foreach (var dna in args.Scanner.Comp.DNAs)
        {
            if (_latent.TryGetSpillTime(args.Target, dna, out var spilled))
                args.Ages.TryAdd(dna, DescribeAge(_timing.CurTime - spilled));
        }

        AddLatentBlood(args.Target, args.Sections);
        AddResidue(args.Target, args.Sections);
        AddReagents(args.Target, args.Sections);
    }

    private void AddAges(Entity<ForensicScannerComponent> scanner, ForensicTracesComponent traces, Dictionary<string, string> ages)
    {
        // Cleaning residue wears off, unlike the other traces.
        scanner.Comp.Residues.RemoveAll(residue =>
            traces.LeftAt.TryGetValue(residue, out var left) && _timing.CurTime - left >= ResidueGoneAfter);

        foreach (var (trace, left) in traces.LeftAt)
        {
            var age = _timing.CurTime - left;
            ages[trace] = scanner.Comp.Residues.Contains(trace) ? DescribeStrength(age) : DescribeAge(age);
        }
    }

    private string DescribeAge(TimeSpan age)
    {
        if (age < OneMinute)
            return Loc.GetString("forensic-age-just-now");

        if (age < FewMinutes)
            return Loc.GetString("forensic-age-few-minutes");

        if (age < OldTrace)
            return Loc.GetString("forensic-age-minutes", ("minutes", (int) Math.Round(age.TotalMinutes / 5) * 5));

        return Loc.GetString("forensic-age-old");
    }

    private string DescribeStrength(TimeSpan age)
    {
        return Loc.GetString(age < ResidueFaintAfter ? "forensic-residue-clear" : "forensic-residue-faint");
    }

    private void AddLatentBlood(EntityUid target, List<string> sections)
    {
        var lines = new List<string>();
        foreach (var dna in _latent.GetRevealedDna(target))
        {
            lines.Add(dna);
        }

        foreach (var item in GetWornItems(target))
        {
            foreach (var dna in _latent.GetRevealedDna(item))
            {
                lines.Add(Loc.GetString("forensic-report-on-item", ("item", item), ("trace", dna)));
            }
        }

        ForensicReport.AddSection(sections, "forensic-report-latent-blood", lines);
    }

    private void AddResidue(EntityUid target, List<string> sections)
    {
        var lines = GetResidueLines(target);
        foreach (var item in GetWornItems(target))
        {
            foreach (var line in GetResidueLines(item))
            {
                lines.Add(Loc.GetString("forensic-report-on-item", ("item", item), ("trace", line)));
            }
        }

        ForensicReport.AddSection(sections, "forensic-report-gunshot-residue", lines);
    }

    private List<string> GetResidueLines(EntityUid uid)
    {
        var lines = new List<string>();
        if (!TryComp<ForensicTracesComponent>(uid, out var traces))
            return lines;

        foreach (var (round, left) in traces.GunshotResidue)
        {
            var age = _timing.CurTime - left;
            if (age < ResidueGoneAfter)
                lines.Add(Loc.GetString("forensic-report-trace-with-age", ("trace", round), ("age", DescribeStrength(age))));
        }

        return lines;
    }

    private void AddReagents(EntityUid target, List<string> sections)
    {
        // What a person has in their blood is for the medics, not for the scanner.
        if (HasComp<MobStateComponent>(target))
            return;

        var amounts = new Dictionary<string, FixedPoint2>();
        foreach (var (_, solution) in _solutions.EnumerateSolutions(target))
        {
            foreach (var (reagent, quantity) in solution.Comp.Solution.Contents)
            {
                amounts[reagent.Prototype] = amounts.GetValueOrDefault(reagent.Prototype) + quantity;
            }
        }

        var lines = new List<string>();
        foreach (var (reagent, amount) in amounts.OrderByDescending(pair => pair.Value))
        {
            if (ProtoMan.TryIndex<ReagentPrototype>(reagent, out var proto))
                lines.Add(Loc.GetString("forensic-report-reagent", ("reagent", proto.LocalizedName), ("amount", amount)));
        }

        ForensicReport.AddSection(sections, "forensic-report-reagents", lines);
    }

    private IEnumerable<EntityUid> GetWornItems(EntityUid target)
    {
        if (!TryComp<InventoryComponent>(target, out var inventory))
            yield break;

        var slots = _inventory.GetSlotEnumerator((target, inventory), SlotFlags.WITHOUT_POCKET);
        while (slots.NextItem(out var item))
        {
            yield return item;
        }
    }
}
