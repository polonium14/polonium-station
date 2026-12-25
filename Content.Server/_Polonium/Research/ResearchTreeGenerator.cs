using System.Linq;
using Content.Shared.Research.Prototypes;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Research;

/// <summary>
/// Randomly links technologies into a tree. Technologies keep their discipline and tier, and links stay within
/// a discipline and never lead to a higher tier. The same random seed always gives the same tree.
/// </summary>
public sealed class ResearchTreeGenerator
{
    /// <summary>
    /// How often a technology gets a second random prerequisite.
    /// </summary>
    private const float SecondPrerequisiteChance = 0.5f;

    private const int MaxPrerequisites = 2;

    /// <summary>
    /// Random links sometimes use up the limit before a fixed prerequisite chain is complete, so the discipline is linked again.
    /// </summary>
    private const int MaxAttempts = 100;

    /// <summary>
    /// Longer rows are split, so that the tree fits a window.
    /// </summary>
    private const int MaxRowWidth = 4;

    private const int DisciplineGap = 1;

    /// <summary>
    /// Science and other departments need these early, so they never require anything.
    /// </summary>
    public static readonly ProtoId<TechnologyPrototype>[] KeyTechnologies =
        ["BasicRobotics", "BasicAnomalousResearch", "SalvageEquipment"];

    private readonly IRobustRandom _random;
    private readonly int _starters;
    private readonly int _maxRequired;

    /// <param name="starters">Technologies per discipline without prerequisites, key ones first. At least one is always made.</param>
    /// <param name="maxRequired">The most technologies that links may require before any single one.</param>
    public ResearchTreeGenerator(IRobustRandom random, int starters, int maxRequired)
    {
        _random = random;
        _starters = Math.Max(1, starters);
        _maxRequired = maxRequired;
    }

    /// <param name="withinLimit">False if the limit is too low for the given technologies, so some need more than it allows.</param>
    public ResearchTree Generate(IEnumerable<TechnologyPrototype> technologies, out bool withinLimit)
    {
        withinLimit = true;
        var entries = new List<ResearchTreeEntry>();
        var column = 0;

        // Prototypes are enumerated in no particular order, so sort them to make seeds reproducible.
        var disciplines = technologies
            .Where(t => !t.Hidden)
            .OrderBy(t => t.ID, StringComparer.Ordinal)
            .GroupBy(t => t.Discipline)
            .OrderBy(g => g.Key.Id, StringComparer.Ordinal);

        foreach (var discipline in disciplines)
        {
            var techs = discipline.ToList();

            List<Node>? nodes = null;
            for (var i = 0; i < MaxAttempts && nodes == null; i++)
            {
                nodes = TryLink(techs, false);
            }

            nodes ??= TryLink(techs, true)!;
            withinLimit &= nodes.All(n => n.Required.Count <= _maxRequired);
            column += Arrange(nodes, column, entries) + DisciplineGap;
        }

        _random.Shuffle(entries);
        return new ResearchTree(entries);
    }

    /// <param name="minimal">Make only the necessary links, as short as possible, and ignore the limit.</param>
    /// <returns>Nodes in an order where prerequisites come first, or null if the limit was exceeded.</returns>
    private List<Node>? TryLink(List<TechnologyPrototype> techs, bool minimal)
    {
        var placed = new List<Node>();
        var byId = new Dictionary<ProtoId<TechnologyPrototype>, Node>();
        List<Node>? tierBelow = null;

        foreach (var tier in techs.GroupBy(t => t.Tier).OrderBy(g => g.Key))
        {
            var sameTier = new List<Node>();
            foreach (var tech in GetOrder(tier.ToList(), tierBelow == null))
            {
                var node = new Node(tech);
                foreach (var prerequisite in tech.TechnologyPrerequisites)
                {
                    if (byId.TryGetValue(prerequisite, out var fixedNode))
                        node.Require(fixedNode);
                }

                // The first tier begins with technologies that require nothing. Everything else hangs from something.
                var isStarter = tierBelow == null && node.Prerequisites.Count == 0
                                && (sameTier.Count < _starters || KeyTechnologies.Contains(tech.ID));
                if (!isStarter)
                {
                    var candidates = tierBelow ?? sameTier;
                    if (!candidates.Any(node.Required.Contains) && !TryRequireRandom(node, candidates, minimal))
                        return null;

                    if (!minimal && node.Prerequisites.Count < MaxPrerequisites && _random.Prob(SecondPrerequisiteChance))
                        TryRequireRandom(node, tierBelow == null ? sameTier : tierBelow.Concat(sameTier), false);
                }

                if (!minimal && node.Required.Count > _maxRequired)
                    return null;

                sameTier.Add(node);
                placed.Add(node);
                byId.Add(tech.ID, node);
            }

            tierBelow = sameTier;
        }

        return placed;
    }

    /// <summary>
    /// Shuffles technologies of one tier, keeping those with fixed prerequisites after what they require.
    /// </summary>
    private List<TechnologyPrototype> GetOrder(List<TechnologyPrototype> tier, bool startersFirst)
    {
        _random.Shuffle(tier);
        if (startersFirst)
        {
            tier = tier
                .OrderBy(t => t.TechnologyPrerequisites.Count > 0)
                .ThenBy(t => !KeyTechnologies.Contains(t.ID))
                .ToList();
        }

        var byId = tier.ToDictionary(t => new ProtoId<TechnologyPrototype>(t.ID));
        var visited = new HashSet<TechnologyPrototype>();
        var order = new List<TechnologyPrototype>();
        foreach (var tech in tier)
        {
            Visit(tech);
        }

        return order;

        void Visit(TechnologyPrototype tech)
        {
            if (!visited.Add(tech))
                return;

            foreach (var prerequisite in tech.TechnologyPrerequisites)
            {
                if (byId.TryGetValue(prerequisite, out var required))
                    Visit(required);
            }

            order.Add(tech);
        }
    }

    private bool TryRequireRandom(Node node, IEnumerable<Node> candidates, bool minimal)
    {
        // Skip links that say nothing new because one prerequisite already requires the other.
        // The fallback allows them, because sometimes there are no others.
        var options = candidates
            .Where(c => !node.Required.Contains(c) && (minimal || !node.Prerequisites.Any(c.Required.Contains)))
            .Select(c => (Node: c, Count: c.Required.Union(node.Required).Count() + 1))
            .ToList();

        if (options.Count == 0)
            return false;

        var limit = minimal ? options.Min(o => o.Count) : _maxRequired;
        options.RemoveAll(o => o.Count > limit);
        if (options.Count == 0)
            return false;

        node.Require(_random.Pick(options).Node);
        return true;
    }

    /// <summary>
    /// Places one discipline in rows, each technology below everything it requires and each tier below the previous one.
    /// </summary>
    /// <returns>The number of columns used.</returns>
    private static int Arrange(List<Node> nodes, int firstColumn, List<ResearchTreeEntry> entries)
    {
        var rows = new List<List<Node>>();
        var tier = nodes[0].Technology.Tier;
        var firstRow = 0;

        foreach (var node in nodes)
        {
            if (node.Technology.Tier != tier)
            {
                tier = node.Technology.Tier;
                firstRow = rows.Count;
            }

            var row = Math.Max(firstRow, node.Prerequisites.Select(p => p.Row + 1).DefaultIfEmpty(0).Max());
            while (row < rows.Count && rows[row].Count >= MaxRowWidth)
            {
                row++;
            }

            while (row >= rows.Count)
            {
                rows.Add(new List<Node>());
            }

            node.Row = row;
            rows[row].Add(node);
        }

        var width = rows.Max(r => r.Count);
        foreach (var row in rows)
        {
            // Technologies go roughly under what they require, so that fewer lines cross.
            var ordered = row
                .OrderBy(n => n.Prerequisites.Select(p => (double) p.Column).DefaultIfEmpty(0).Average())
                .ToList();

            var offset = (width - ordered.Count) / 2;
            for (var i = 0; i < ordered.Count; i++)
            {
                var node = ordered[i];
                node.Column = offset + i;
                entries.Add(new ResearchTreeEntry(
                    node.Technology.ID,
                    node.Prerequisites.Select(p => new ProtoId<TechnologyPrototype>(p.Technology.ID)).ToArray(),
                    new Vector2i(firstColumn + node.Column, node.Row)));
            }
        }

        return width;
    }

    private sealed class Node(TechnologyPrototype technology)
    {
        public readonly TechnologyPrototype Technology = technology;
        public readonly List<Node> Prerequisites = new();

        /// <summary>
        /// Everything that must be researched first, directly or not.
        /// </summary>
        public readonly HashSet<Node> Required = new();

        public int Row;
        public int Column;

        public void Require(Node other)
        {
            Prerequisites.Add(other);
            Required.Add(other);
            Required.UnionWith(other.Required);
        }
    }
}
