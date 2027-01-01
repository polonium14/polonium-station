using System.Linq;
using Content.Server.Research.Components;
using Content.Server.Research.Systems;
using Content.Shared._Polonium.Research;
using Content.Shared.CCVar;
using Content.Shared.GameTicking;
using Content.Shared.Research.Components;
using Content.Shared.Research.Prototypes;
using Robust.Server.GameObjects;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Research;

/// <summary>
/// Keeps the round's random research tree and decides what R&amp;D consoles show of it.
/// </summary>
public sealed partial class ResearchTreeSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ResearchExperimentSystem _experiments = default!;
    [Dependency] private ResearchSystem _research = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private ResearchTree? _tree;
    private int? _seed;

    /// <summary>
    /// Whether consoles use the tree. If not, they offer random technology cards.
    /// </summary>
    public bool Enabled { get; private set; }

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(OnPrototypesReloaded);
        Subs.CVar(_cfg, CCVars.ResearchTreeMode, OnTreeModeChanged, true);
    }

    private void OnTreeModeChanged(int mode)
    {
        var enabled = mode != (int) ResearchTreeMode.Disabled;
        if (enabled != Enabled)
        {
            Enabled = enabled;

            var servers = EntityQueryEnumerator<ResearchServerComponent, TechnologyDatabaseComponent>();
            while (servers.MoveNext(out var uid, out _, out var database))
            {
                _research.UpdateTechnologyCards(uid, database);
                _experiments.Refresh(uid); // They may point at technologies that cannot be bought or seen now
            }

            // The tree and the cards have different windows.
            var consoles = EntityQueryEnumerator<ResearchConsoleComponent>();
            while (consoles.MoveNext(out var uid, out _))
            {
                _ui.CloseUi(uid, ResearchConsoleUiKey.Key);
            }
        }

        UpdateConsoles();
    }

    private void UpdateConsoles()
    {
        // Closed consoles too, because clients nearby keep the last state they were sent.
        var query = EntityQueryEnumerator<ResearchConsoleComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            _research.SyncClientWithServer(uid);
            _research.UpdateConsoleInterface(uid); // Syncing does nothing without a server
        }
    }

    private void OnRoundRestart(RoundRestartCleanupEvent args)
    {
        _tree = null;
        _seed = null;
    }

    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        if (!args.WasModified<TechnologyPrototype>())
            return;

        // The seed stays, so links only change if the technologies did.
        _tree = null;

        var servers = EntityQueryEnumerator<ResearchExperimentsComponent>();
        while (servers.MoveNext(out var uid, out _))
        {
            _experiments.Refresh(uid); // Their technologies may have new requirements
        }

        UpdateConsoles();
    }

    /// <summary>
    /// The tree of this round, shared by all research servers.
    /// </summary>
    public ResearchTree GetTree()
    {
        if (_tree != null)
            return _tree;

        var seed = _seed ??= _random.Next();
        var random = new RobustRandom();
        random.SetSeed(seed);

        var maxRequired = _cfg.GetCVar(CCVars.ResearchTreeMaxRequired);
        var generator = new ResearchTreeGenerator(random, _cfg.GetCVar(CCVars.ResearchTreeStarters), maxRequired);
        _tree = generator.Generate(ProtoMan.EnumeratePrototypes<TechnologyPrototype>(), out var withinLimit);

        Log.Info($"Generated a research tree with seed {seed}.");
        if (!withinLimit)
            Log.Error($"{CCVars.ResearchTreeMaxRequired.Name} is {maxRequired}, which is too low for the current technologies. Some require more.");

        return _tree;
    }

    /// <summary>
    /// Whether everything that this round's tree puts before a technology was researched. Always true if the tree is disabled.
    /// </summary>
    public bool ArePrerequisitesMet(TechnologyDatabaseComponent database, ProtoId<TechnologyPrototype> technology)
    {
        if (!Enabled)
            return true;

        return GetTree().TryGetEntry(technology, out var entry)
               && entry.Prerequisites.All(database.UnlockedTechnologies.Contains);
    }

    /// <summary>
    /// What a console shows for a research server. Hidden technologies are not identified in any way.
    /// </summary>
    /// <param name="server">Null if the console has no server.</param>
    public ResearchTreeBoundInterfaceState GetConsoleState(EntityUid? server, TechnologyDatabaseComponent? database, int points)
    {
        if (server == null || database == null)
            return new ResearchTreeBoundInterfaceState(points, null, [], []);

        var tree = GetTree();
        var mode = (ResearchTreeMode) _cfg.GetCVar(CCVars.ResearchTreeMode);
        var unlocked = database.UnlockedTechnologies.ToHashSet();
        var openTiers = _research.GetDisciplineTiers(database);

        var nodes = new ResearchTreeNode[tree.Entries.Count];
        for (var i = 0; i < nodes.Length; i++)
        {
            var entry = tree.Entries[i];
            var technology = ProtoMan.Index(entry.Technology);
            var revealed = mode is not (ResearchTreeMode.Hidden or ResearchTreeMode.HiddenExceptTopTier)
                           || unlocked.Contains(entry.Technology)
                           || entry.Prerequisites.Count == 0
                           || entry.Prerequisites.Any(unlocked.Contains)
                           || mode == ResearchTreeMode.HiddenExceptTopTier
                           && technology.Tier >= ProtoMan.Index(technology.Discipline).LockoutTier;

            nodes[i] = new ResearchTreeNode(
                revealed ? (ProtoId<TechnologyPrototype>?) entry.Technology : null,
                technology.Discipline,
                technology.Tier,
                entry.Position,
                revealed ? GetStatus(entry, technology, database, unlocked, openTiers) : ResearchTreeStatus.Unknown,
                tree.PrerequisiteIndices[i],
                revealed ? _experiments.GetCost(server.Value, technology) : null);
        }

        var tiers = database.SupportedDisciplines
            .Select(d => GetTierProgress(ProtoMan.Index(d), database, unlocked, openTiers[d]))
            .ToArray();

        return new ResearchTreeBoundInterfaceState(points, database.MainDiscipline, nodes, tiers);
    }

    private ResearchTreeStatus GetStatus(
        ResearchTreeEntry entry,
        TechnologyPrototype technology,
        TechnologyDatabaseComponent database,
        HashSet<ProtoId<TechnologyPrototype>> unlocked,
        Dictionary<string, int> openTiers)
    {
        if (unlocked.Contains(entry.Technology))
            return ResearchTreeStatus.Researched;

        if (!openTiers.TryGetValue(technology.Discipline, out var openTier)
            || IsLockedByMainDiscipline(ProtoMan.Index(technology.Discipline), technology.Tier, database))
            return ResearchTreeStatus.DisciplineLocked;

        if (!entry.Prerequisites.All(unlocked.Contains))
            return ResearchTreeStatus.MissingPrerequisites;

        return technology.Tier > openTier ? ResearchTreeStatus.TierClosed : ResearchTreeStatus.Available;
    }

    private static bool IsLockedByMainDiscipline(TechDisciplinePrototype discipline, int tier, TechnologyDatabaseComponent database)
    {
        return database.MainDiscipline is { } main && main != discipline.ID && tier >= discipline.LockoutTier;
    }

    private ResearchTierProgress GetTierProgress(
        TechDisciplinePrototype discipline,
        TechnologyDatabaseComponent database,
        HashSet<ProtoId<TechnologyPrototype>> unlocked,
        int openTier)
    {
        var researched = 0;
        var total = 0;
        foreach (var technology in ProtoMan.EnumeratePrototypes<TechnologyPrototype>())
        {
            if (technology.Hidden || technology.Discipline != discipline.ID || technology.Tier != openTier)
                continue;

            total++;
            if (unlocked.Contains(technology.ID))
                researched++;
        }

        int? needed = null;
        if (discipline.TierPrerequisites.TryGetValue(openTier + 1, out var share)
            && !IsLockedByMainDiscipline(discipline, openTier + 1, database))
            needed = (int) MathF.Ceiling(total * share);

        return new ResearchTierProgress(discipline.ID, openTier, researched, needed);
    }
}
