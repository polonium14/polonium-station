// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Power.EntitySystems;
using Robust.Shared.Timing;

namespace Content.Shared._Polonium.Genetics.Console;

/// <summary>
/// The part of the genetics console that the client needs for its window.
/// Everything else is done by the server.
/// </summary>
public abstract partial class SharedGeneticsConsoleSystem : EntitySystem
{
    [Dependency] protected IGameTiming Timing = default!;
    [Dependency] protected MutationSystem Mutation = default!;
    [Dependency] protected ScannedGenomeSystem Genome = default!;
    [Dependency] protected SharedPowerReceiverSystem Power = default!;
    [Dependency] protected EntityQuery<GeneticsScannerComponent> ScannerQuery = default!;

    public static char CycleBase(char b, GeneticsCycle cycle)
        => (b, cycle) switch
        {
            (_, GeneticsCycle.Reset) => 'X',
            ('A', GeneticsCycle.Next) => 'C',
            ('C', GeneticsCycle.Next) => 'G',
            ('G', GeneticsCycle.Next) => 'T',
            ('T', GeneticsCycle.Next) => 'X',
            ('X', GeneticsCycle.Next) => 'A',
            ('A', GeneticsCycle.Last) => 'X',
            ('C', GeneticsCycle.Last) => 'A',
            ('G', GeneticsCycle.Last) => 'C',
            ('T', GeneticsCycle.Last) => 'G',
            ('X', GeneticsCycle.Last) => 'T',
            _ => b // how
        };

    /// <summary>
    /// Whether the console is scanning, sequencing etc. right now.
    /// </summary>
    public bool IsBusy(GeneticsScannerComponent comp)
        => Timing.CurTime < comp.BusyUntil;

    public bool CanWorkOn(Entity<GeneticsScannerComponent?> ent, EntityUid mob)
        => ScannerQuery.Resolve(ent, ref ent.Comp) &&
            !IsBusy(ent.Comp) &&
            CanKeepWorkingOn(ent, mob);

    public bool CanKeepWorkingOn(Entity<GeneticsScannerComponent?> ent, EntityUid mob)
        => ScannerQuery.Resolve(ent, ref ent.Comp) &&
            ent.Comp.ScannedMob == mob && // no bait n switch
            Mutation.CanMutate(mob) &&
            Power.IsPowered(ent.Owner);

    public bool CanScan(Entity<GeneticsScannerComponent?> ent, EntityUid mob)
        => CanWorkOn(ent, mob)
            && !Genome.IsScanned(mob); // can't scan someone multiple times

    /// <summary>
    /// Returns a mob if one is in the scanner and it can be worked on.
    /// </summary>
    public EntityUid? GetWorkableMob(Entity<GeneticsScannerComponent?> ent)
        => ScannerQuery.Resolve(ent, ref ent.Comp) && ent.Comp.ScannedMob is {} mob && CanWorkOn(ent, mob)
            ? mob
            : null;
}
