using System.Text;
using Content.Server._Polonium.Medical.HealthAnalyzer;
using Content.Shared.GameTicking;
using Content.Shared._Polonium.Forensics;
using Content.Shared._Polonium.Medical.HealthAnalyzer;
using Content.Shared._Shitmed.Body;
using Content.Shared._Shitmed.Medical.Surgery.Steps.Parts;
using Content.Shared._Shitmed.Targeting;
using Content.Shared.Administration.Logs;
using Content.Shared.Body;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Systems;
using Content.Shared.Paper;
using Content.Shared.Popups;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server._Polonium.Forensics;

/// <summary>
/// The autopsy scanner: a report about the death of a body with an opened chest.
/// </summary>
public sealed partial class AutopsySystem : EntitySystem
{
    [Dependency] private BallisticsSystem _ballistics = default!;
    [Dependency] private GameTicker _ticker = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private PaperSystem _paper = default!;
    [Dependency] private PatientScanSystem _patientScan = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private WoundLogSystem _woundLog = default!;

    private const string TimeFormat = @"hh\:mm\:ss";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AutopsyScannerComponent, BeforeRangedInteractEvent>(OnBeforeInteract);
        SubscribeLocalEvent<AutopsyScannerComponent, AutopsyDoAfterEvent>(OnAutopsyDone);
    }

    private void OnBeforeInteract(Entity<AutopsyScannerComponent> ent, ref BeforeRangedInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target || !HasComp<BodyComponent>(target))
            return;

        if (!_mobState.IsDead(target))
        {
            args.Handled = true;
            _popup.PopupEntity(Loc.GetString("autopsy-scanner-alive"), target, args.User);
            return;
        }

        // Left unhandled, the click goes on to the health analyzer part of the scanner.
        if (!IsChestOpen(target) || _woundLog.IsAutopsied(target))
            return;

        args.Handled = true;
        var started = _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, args.User, ent.Comp.Delay, new AutopsyDoAfterEvent(), ent, target: target, used: ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
        });

        if (started)
        {
            _popup.PopupEntity(Loc.GetString("autopsy-scanner-start",
                    ("user", Identity.Entity(args.User, EntityManager)),
                    ("target", Identity.Entity(target, EntityManager))),
                target);
        }
    }

    private bool IsChestOpen(EntityUid body)
    {
        foreach (var (organ, part) in GetLimbs(body))
        {
            if (part == TargetBodyPart.Chest)
                return HasComp<IncisionOpenComponent>(organ);
        }

        return false;
    }

    private IEnumerable<(EntityUid Organ, TargetBodyPart Part)> GetLimbs(EntityUid body)
    {
        if (CompOrNull<BodyComponent>(body)?.Organs is not { } organs)
            yield break;

        foreach (var organ in organs.ContainedEntities)
        {
            if (CompOrNull<OrganComponent>(organ)?.Category is { } category && LimbTargetMap.TryGetTarget(category, out var part))
                yield return (organ, part);
        }
    }

    private void OnAutopsyDone(Entity<AutopsyScannerComponent> ent, ref AutopsyDoAfterEvent args)
    {
        if (args.Handled
            || args.Cancelled
            || args.Target is not { } target
            || !_mobState.IsDead(target)
            || !IsChestOpen(target)
            || _woundLog.IsAutopsied(target))
            return;

        args.Handled = true;

        var report = Spawn(ent.Comp.Report, Transform(args.User).Coordinates);
        _metaData.SetEntityName(report, Loc.GetString("autopsy-report-name", ("target", target)));
        _paper.SetContent(report, BuildReport(target, args.User));
        _hands.PickupOrDrop(args.User, report);
        _audio.PlayPvs(ent.Comp.PrintSound, ent);

        _woundLog.MarkAutopsied(target);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(args.User):user} performed an autopsy on {ToPrettyString(target):target}");
    }

    /// <summary>
    /// The whole text of the report about a dead body.
    /// </summary>
    public string BuildReport(EntityUid body, EntityUid author)
    {
        var scan = _patientScan.BuildScan(body, null);
        var text = new StringBuilder();

        var species = TryComp<HumanoidProfileComponent>(body, out var humanoid)
            ? Loc.GetString(ProtoMan.Index<SpeciesPrototype>(humanoid.Species).Name)
            : Loc.GetString("autopsy-report-unknown");
        text.AppendLine(Loc.GetString("autopsy-report-subject", ("target", FormattedMessage.EscapeText(Name(body))), ("species", species)));
        text.AppendLine(Loc.GetString("autopsy-report-death",
            ("time", _woundLog.GetTimeOfDeath(body)?.ToString(TimeFormat) ?? Loc.GetString("autopsy-report-unknown"))));
        text.AppendLine(Loc.GetString("autopsy-report-author",
            ("time", _ticker.RoundDuration().ToString(TimeFormat)),
            ("author", FormattedMessage.EscapeText(Identity.Name(author, EntityManager)))));

        AppendHeading(text, "autopsy-report-damage");
        AppendDamage(text, scan.Damage);

        AppendLimbs(text, body, scan);
        AppendOrgans(text, scan);
        AppendChemicals(text, scan);

        AppendHeading(text, "autopsy-report-blood");
        if (scan.BloodGroup is { } group)
            text.AppendLine(Loc.GetString("autopsy-report-blood-group", ("group", Loc.GetString(group))));
        if (!float.IsNaN(scan.BloodLevel))
        {
            text.AppendLine(Loc.GetString("autopsy-report-blood-volume",
                ("volume", scan.BloodVolume.Int()),
                ("percent", MathF.Round(scan.BloodLevel * 100))));
        }

        return text.ToString().TrimEnd();
    }

    private void AppendHeading(StringBuilder text, LocId heading)
    {
        text.AppendLine();
        text.AppendLine(Loc.GetString("autopsy-report-heading", ("heading", Loc.GetString(heading))));
    }

    private void AppendDamage(StringBuilder text, Dictionary<string, FixedPoint2> damage)
    {
        if (damage.Count == 0)
            text.AppendLine(Loc.GetString("autopsy-report-none"));

        foreach (var (type, amount) in damage)
        {
            text.AppendLine(Loc.GetString("autopsy-report-damage-line",
                ("type", ProtoMan.Index<DamageTypePrototype>(type).LocalizedName),
                ("amount", amount.Int())));
        }
    }

    private void AppendLimbs(StringBuilder text, EntityUid body, HealthAnalyzerScanMessage scan)
    {
        AppendHeading(text, "autopsy-report-limbs");
        foreach (var (organ, part) in GetLimbs(body))
        {
            if (!scan.Limbs.TryGetValue(part, out var limb))
                continue;

            var entries = _woundLog.GetEntries(organ);
            if (limb.Damage.Count == 0 && entries.Count == 0)
                continue;

            text.AppendLine(Loc.GetString("autopsy-report-limb", ("limb", Loc.GetString($"health-analyzer-scan-limb-{part}"))));
            AppendDamage(text, limb.Damage);

            foreach (var entry in entries)
            {
                text.AppendLine(Loc.GetString("autopsy-report-wound",
                    ("time", entry.Time.ToString(TimeFormat)),
                    ("kind", Loc.GetString(entry.Kind)),
                    ("source", FormattedMessage.EscapeText(entry.Source ?? Loc.GetString("wound-log-source-unknown"))),
                    ("damage", entry.Damage.Int())));
            }
        }

        foreach (var bullet in _ballistics.DescribeLodgedBullets(body))
        {
            text.AppendLine(Loc.GetString("autopsy-report-lodged", ("bullet", bullet)));
        }
    }

    private void AppendOrgans(StringBuilder text, HealthAnalyzerScanMessage scan)
    {
        AppendHeading(text, "autopsy-report-organs");
        foreach (var organ in scan.Organs)
        {
            LocId state = organ.Missing
                ? "autopsy-report-organ-missing"
                : organ.Dead ? "autopsy-report-organ-dead" : "autopsy-report-organ";
            var health = organ.IntegrityCap > 0 ? (organ.Integrity / organ.IntegrityCap * 100).Int() : 0;
            var name = Loc.TryGetString($"health-analyzer-scan-organ-{organ.Category}", out var localized)
                ? localized
                : organ.Category.Id;
            text.AppendLine(Loc.GetString(state, ("organ", name), ("health", health)));
        }
    }

    private void AppendChemicals(StringBuilder text, HealthAnalyzerScanMessage scan)
    {
        AppendHeading(text, "autopsy-report-chemicals");
        if (scan.BloodChemicals is not { } chemicals || chemicals.Volume <= 0)
        {
            text.AppendLine(Loc.GetString("autopsy-report-none"));
            return;
        }

        foreach (var (reagent, amount) in chemicals.Contents)
        {
            text.AppendLine(Loc.GetString("forensic-report-reagent",
                ("reagent", ProtoMan.Index<ReagentPrototype>(reagent.Prototype).LocalizedName),
                ("amount", amount)));
        }
    }
}
