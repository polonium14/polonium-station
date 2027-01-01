// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.Genetics.Console;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.IdentityManagement;
using Content.Shared.Labels.EntitySystems;
using Content.Shared.Paper;
using Content.Shared._Polonium.Genetics.Mutations;

namespace Content.Server._Polonium.Genetics.Console;

public sealed partial class GeneticsConsoleSystem
{
    [Dependency] private LabelSystem _label = default!;
    [Dependency] private PaperSystem _paper = default!;
    [Dependency] private SharedHandsSystem _hands = default!;

    private void InitializePrintout()
    {
        Subs.BuiEvents<GeneticsPrintoutComponent>(GeneticsConsoleUiKey.Key, subs =>
        {
            subs.Event<GeneticsPrintScanMessage>(OnPrintScan);
        });
    }

    private void OnPrintScan(Entity<GeneticsPrintoutComponent> ent, ref GeneticsPrintScanMessage args)
    {
        if (GetWorkableMob(ent.Owner) is not {} mob ||
            !Genome.IsScanned(mob) ||
            !ResetPrintout(ent))
            return;

        var paper = SpawnAtPosition(ent.Comp.Paper, Transform(ent).Coordinates);

        var label = string.Empty;
        var text = string.Empty;
        if (args.Index is { } index &&
            Genome.GetSequence(mob, index) is { } sequence &&
            Mutation.GetRoundData(sequence.Mutation) is { } data)
        {
            label = data.Number.ToString();
            text = GetSequenceText(sequence, data);
        }
        else
        {
            label = Identity.Name(mob, EntityManager);
            text = GetScanText(mob, label);
        }
        _paper.SetContent(paper, text);
        _label.Label(paper, label);

        _hands.TryPickupAnyHand(args.Actor, paper);
    }

    private bool ResetPrintout(Entity<GeneticsPrintoutComponent> ent)
    {
        var now = Timing.CurTime;
        if (now < ent.Comp.NextPrint)
            return false;

        ent.Comp.NextPrint = now + ent.Comp.PrintDelay;
        Dirty(ent);
        return true;
    }

    private string GetScanText(EntityUid mob, string name)
    {
        var sequences = new List<SequenceState>();
        Genome.AddSequenceStates(mob, sequences);
        _builder.Clear();
        _builder.AppendLine(Loc.GetString("genetics-printout-title"));
        _builder.AppendLine(Loc.GetString("genetics-printout-subject", ("name", name)));
        _builder.AppendLine(Loc.GetString("genetics-printout-sequences", ("count", sequences.Count)));

        foreach (var s in sequences)
        {
            var rarity = s.Rarity.RarityChar();
            _builder.AppendLine(Loc.GetString("genetics-printout-sequence", ("rarity", rarity), ("number", s.Number)));
        }

        return _builder.ToString();
    }

    private string GetSequenceText(Sequence sequence, MutationData data)
    {
        var rarity = Mutation.GetRarity(sequence.Mutation);
        _builder.Clear();
        _builder.AppendLine(Loc.GetString("genetics-printout-title"));
        _builder.AppendLine(Loc.GetString("genetics-printout-sequence-title", ("number", data.Number)));
        _builder.AppendLine(Loc.GetString("genetics-printout-sequence-rarity", ("rarity", rarity)));
        // format it similar to the UI, 2 rows split on 4 bases per group
        var n = MutationData.PairCount;
        for (int o = 0; o <= n; o += n)
        {
            _builder.Append("| ");
            for (int i = 0; i < n; i += 4)
            {
                var first = o + i;
                var last = first + 4;
                _builder.Append(sequence.Bases[first..last]);
                _builder.Append(' ');
            }
            _builder.AppendLine("|");
        }
        return _builder.ToString();
    }
}
