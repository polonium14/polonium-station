using System.Linq;
using Content.Server.Administration.Logs;
using Content.Server.Research.Systems;
using Content.Shared._Polonium.Research;
using Content.Shared.Database;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Research.Components;
using Content.Shared.Research.Prototypes;
using Content.Shared.Tag;
using Content.Shared.UserInterface;
using Content.Shared.Whitelist;
using Robust.Server.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Research;

/// <summary>
/// Gives scientists objects to scan. A finished experiment makes one technology cheaper, or pays points back if it was already researched.
/// </summary>
public sealed partial class ResearchExperimentSystem : EntitySystem
{
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ResearchSystem _research = default!;
    [Dependency] private ResearchTreeSystem _tree = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private TagSystem _tag = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ResearchExperimentsComponent, MapInitEvent>(OnMapInit, after: [typeof(ResearchSystem)]); // It picks the first cards
        SubscribeLocalEvent<ResearchExperimentsComponent, TechnologyDatabaseModifiedEvent>(OnDatabaseModified);
        SubscribeLocalEvent<ResearchExperimentScannerComponent, BeforeRangedInteractEvent>(OnScan);
        SubscribeLocalEvent<ResearchExperimentScannerComponent, AfterInteractEvent>(OnNothingScanned);
        SubscribeLocalEvent<ResearchExperimentConsoleComponent, BeforeActivatableUIOpenEvent>(OnConsoleOpen);
        SubscribeLocalEvent<ResearchExperimentConsoleComponent, ResearchRegistrationChangedEvent>(OnConsoleRegistrationChanged);
    }

    private void OnMapInit(Entity<ResearchExperimentsComponent> ent, ref MapInitEvent args)
    {
        Refresh(ent.AsNullable());
    }

    private void OnDatabaseModified(Entity<ResearchExperimentsComponent> ent, ref TechnologyDatabaseModifiedEvent args)
    {
        // Purchases refresh once the new cards are ready. This is for losing technologies, for example to a ninja.
        if (args.NewlyUnlockedRecipes == null)
            Refresh(ent.AsNullable());
    }

    // Runs before the target reacts, so a scan does not also put the scanner into it.
    private void OnScan(Entity<ResearchExperimentScannerComponent> ent, ref BeforeRangedInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        foreach (var server in _research.GetServers(ent))
        {
            if (!TryComp<ResearchExperimentsComponent>(server.Owner, out var experiments)
                || !experiments.Scanned.Contains(target) && GetFitting((server.Owner, experiments), target).Count == 0)
                continue;

            // Also when the scan is rejected, because a supermatter would destroy the scanner.
            args.Handled = true;
            TryScan((server.Owner, experiments), target, args.User);
        }
    }

    // Runs only if the click did nothing else.
    private void OnNothingScanned(Entity<ResearchExperimentScannerComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        var servers = _research.GetServers(ent);

        // Tables and disposal units only take the scanner after this event, so let the target react before calling the scan useless.
        var targetEvent = new AfterInteractUsingEvent(args.User, ent, target, args.ClickLocation, args.CanReach);
        RaiseLocalEvent(target, targetEvent);
        args.Handled = targetEvent.Handled; // Not for the message, because handled clicks leave fingerprints on the target
        if (args.Handled)
            return;

        _popup.PopupEntity(
            Loc.GetString(servers.Count == 0 ? "research-experiment-popup-no-server" : "research-experiment-popup-not-needed"),
            target,
            args.User);
    }

    private void OnConsoleOpen(Entity<ResearchExperimentConsoleComponent> ent, ref BeforeActivatableUIOpenEvent args)
    {
        UpdateConsole(ent);
    }

    private void OnConsoleRegistrationChanged(Entity<ResearchExperimentConsoleComponent> ent, ref ResearchRegistrationChangedEvent args)
    {
        UpdateConsole(ent);
    }

    /// <summary>
    /// What a technology costs on this server, including the discount of a finished experiment.
    /// </summary>
    public int GetCost(Entity<ResearchExperimentsComponent?> server, TechnologyPrototype technology)
    {
        if (!Resolve(server, ref server.Comp, false) || !server.Comp.Discounted.Contains(technology.ID))
            return technology.Cost;

        return technology.Cost - GetReward(server.Comp, technology);
    }

    /// <summary>
    /// The new prices of all technologies with a discount.
    /// </summary>
    public Dictionary<string, int> GetDiscountedCosts(EntityUid? server)
    {
        return TryComp<ResearchExperimentsComponent>(server, out var component)
            ? component.Discounted.ToDictionary(t => t.Id, t => GetCost((server.Value, component), ProtoMan.Index(t)))
            : [];
    }

    /// <summary>
    /// Gives every discipline without an experiment a new one, and moves the others to technologies that can be bought right now.
    /// </summary>
    public void Refresh(Entity<ResearchExperimentsComponent?> server)
    {
        if (!Resolve(server, ref server.Comp, false) || !TryComp<TechnologyDatabaseComponent>(server, out var database))
            return;

        var tiers = _research.GetDisciplineTiers(database);
        var available = ProtoMan.EnumeratePrototypes<TechnologyPrototype>()
            .Where(t => _research.IsTechnologyAvailable(database, t, tiers) && _tree.ArePrerequisitesMet(database, t.ID))
            .ToList();

        // Purchases change the cards, and choosing a main discipline locks the highest tiers of the others. The progress stays.
        foreach (var active in server.Comp.Active.ToArray())
        {
            var isAvailable = available.Any(t => t.ID == active.Technology); // Cards can be outdated after a prototype reload
            if (_research.IsTechnologyUnlocked(server, active.Technology, database)
                || isAvailable && database.CurrentTechnologyCards.Any(c => c == active.Technology.Id))
                continue;

            var technologies = GetTargets(server.Comp, database, available, active.Experiment.Discipline, out var onCards);
            if (!onCards && isAvailable)
                continue;

            server.Comp.Targeted.Remove(active.Technology);
            if (technologies.Count == 0)
            {
                server.Comp.Active.Remove(active);
                server.Comp.Scanned.ExceptWith(active.Kinds.Values); // The progress is lost, so these can count again
                continue;
            }

            active.Technology = _random.Pick(technologies).ID;
            server.Comp.Targeted.Add(active.Technology);
        }

        foreach (var discipline in database.SupportedDisciplines)
        {
            if (server.Comp.Active.Any(a => a.Experiment.Discipline == discipline))
                continue;

            var technologies = GetTargets(server.Comp, database, available, discipline, out _);
            var experiments = ProtoMan.EnumeratePrototypes<ResearchExperimentPrototype>().Where(e => e.Discipline == discipline).ToList();
            if (technologies.Count == 0 || experiments.Count == 0)
                continue;

            var technology = _random.Pick(technologies);
            var others = experiments.Where(e => server.Comp.Last.GetValueOrDefault(discipline) != e.ID).ToList();
            var experiment = _random.Pick(others.Count > 0 ? others : experiments);
            server.Comp.Last[discipline] = experiment.ID;
            server.Comp.Targeted.Add(technology.ID);
            server.Comp.Active.Add(new ActiveResearchExperiment(experiment, technology.ID));
        }

        UpdateConsoles(server);
    }

    /// <summary>
    /// Technologies that a discipline's experiment can make cheaper. Without the tree, only those on cards can be bought right away,
    /// so they come first.
    /// </summary>
    private static List<TechnologyPrototype> GetTargets(
        ResearchExperimentsComponent component,
        TechnologyDatabaseComponent database,
        List<TechnologyPrototype> available,
        ProtoId<TechDisciplinePrototype> discipline,
        out bool onCards)
    {
        var technologies = available.Where(t => t.Discipline == discipline && !component.Targeted.Contains(t.ID)).ToList();
        var offered = technologies.IntersectBy(database.CurrentTechnologyCards, t => t.ID).ToList();
        onCards = offered.Count > 0;
        return onCards ? offered : technologies;
    }

    /// <summary>
    /// Counts an object towards every experiment of the server that it fits.
    /// </summary>
    /// <returns>Whether it counted.</returns>
    public bool TryScan(Entity<ResearchExperimentsComponent?> server, EntityUid target, EntityUid user)
    {
        if (!Resolve(server, ref server.Comp, false))
            return false;

        if (server.Comp.Scanned.Contains(target))
        {
            _popup.PopupEntity(Loc.GetString("research-experiment-popup-already-scanned"), target, user);
            return false;
        }

        var fitting = GetFitting(server, target);
        if (fitting.Count == 0)
            return false;

        fitting.RemoveAll(a => !a.Kinds.TryAdd(GetKind(a.Experiment, target), target));
        if (fitting.Count == 0)
        {
            _popup.PopupEntity(Loc.GetString("research-experiment-popup-same-kind"), target, user);
            return false;
        }

        server.Comp.Scanned.Add(target);
        foreach (var active in fitting)
        {
            if (active.Kinds.Count >= active.Experiment.Amount)
            {
                Finish((server, server.Comp), active, target, user);
                continue;
            }

            _popup.PopupEntity(
                Loc.GetString("research-experiment-popup-progress", ("progress", active.Kinds.Count), ("amount", active.Experiment.Amount)),
                target,
                user);
        }

        Refresh(server);
        return true;
    }

    /// <summary>
    /// Whether an object counts towards an experiment.
    /// </summary>
    public bool Fits(ResearchExperimentPrototype experiment, EntityUid target)
    {
        return _whitelist.IsWhitelistPass(experiment.Whitelist, target)
            && (Prototype(target) is not { } proto || !experiment.Excluded.Contains(proto.ID));
    }

    /// <summary>
    /// What an object counts as. An experiment needs a different kind each time.
    /// </summary>
    public string GetKind(ResearchExperimentPrototype experiment, EntityUid target)
    {
        foreach (var tag in experiment.KindTags)
        {
            if (_tag.HasTag(target, tag))
                return tag;
        }

        // One species can have several prototypes, for example a human and a human corpse from a wreck.
        return CompOrNull<HumanoidProfileComponent>(target)?.Species.Id ?? Prototype(target)?.ID ?? string.Empty;
    }

    private List<ActiveResearchExperiment> GetFitting(Entity<ResearchExperimentsComponent?> server, EntityUid target)
    {
        return Resolve(server, ref server.Comp, false)
            ? server.Comp.Active.Where(a => Fits(a.Experiment, target)).ToList()
            : [];
    }

    private void Finish(Entity<ResearchExperimentsComponent> server, ActiveResearchExperiment active, EntityUid target, EntityUid user)
    {
        server.Comp.Active.Remove(active);
        var technology = ProtoMan.Index(active.Technology);
        var reward = GetReward(server.Comp, technology);
        var refund = _research.IsTechnologyUnlocked(server, technology);

        if (refund)
        {
            _research.ModifyServerPoints(server, reward);
        }
        else
        {
            server.Comp.Discounted.Add(technology.ID);
            SyncClients(server);
        }

        _popup.PopupEntity(
            Loc.GetString(refund ? "research-experiment-popup-refund" : "research-experiment-popup-discount",
                ("technology", Loc.GetString(technology.Name)),
                ("points", reward)),
            target,
            user,
            PopupType.Medium);

        _adminLog.Add(LogType.Action, LogImpact.Low,
            $"{ToPrettyString(user):player} finished experiment {active.Experiment.ID} by scanning {ToPrettyString(target)}, {(refund ? "refunding" : "discounting")} {reward} points of {technology.ID} on server {ToPrettyString(server)}.");
    }

    private static int GetReward(ResearchExperimentsComponent component, TechnologyPrototype technology)
    {
        return (int) MathF.Round(technology.Cost * component.Discount);
    }

    /// <summary>
    /// Makes R&amp;D consoles show new prices.
    /// </summary>
    private void SyncClients(EntityUid server)
    {
        foreach (var client in Comp<ResearchServerComponent>(server).Clients)
        {
            _research.SyncClientWithServer(client);
        }
    }

    private void UpdateConsoles(EntityUid server)
    {
        if (!TryComp<ResearchServerComponent>(server, out var component))
            return;

        foreach (var client in component.Clients)
        {
            if (HasComp<ResearchExperimentConsoleComponent>(client))
                UpdateConsole(client);
        }
    }

    private void UpdateConsole(EntityUid console)
    {
        var hasServer = _research.TryGetClientServer(console, out var server, out _);
        ResearchExperimentEntry[] entries = [];
        if (TryComp<ResearchExperimentsComponent>(server, out var experiments))
        {
            entries = experiments.Active
                .Select(a => new ResearchExperimentEntry(
                    a.Experiment.ID,
                    a.Kinds.Count,
                    a.Technology,
                    GetReward(experiments, ProtoMan.Index(a.Technology)),
                    _research.IsTechnologyUnlocked(server!.Value, a.Technology)))
                .ToArray();
        }

        _ui.SetUiState(console, ResearchExperimentConsoleUiKey.Key, new ResearchExperimentBoundInterfaceState(hasServer, entries));
    }
}
