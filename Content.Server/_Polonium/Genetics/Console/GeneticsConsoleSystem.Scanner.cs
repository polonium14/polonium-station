// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server.Medical.Components;
using Content.Shared._Polonium.Genetics.Console;
using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Database;
using Content.Shared.DeviceLinking;
using Content.Shared.DeviceLinking.Components;
using Content.Shared.DeviceLinking.Events;
using Content.Shared.DoAfter;
using Content.Shared.UserInterface;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Genetics.Console;

public sealed partial class GeneticsConsoleSystem
{
    [Dependency] private EntityQuery<DeviceLinkSinkComponent> _sinkQuery = default!;
    [Dependency] private EntityQuery<DeviceLinkSourceComponent> _sourceQuery = default!;
    [Dependency] private EntityQuery<HandheldGeneticsScannerComponent> _handheldQuery = default!;
    [Dependency] private EntityQuery<MedicalScannerComponent> _medicalScannerQuery = default!;

    private static readonly ProtoId<SourcePortPrototype> ScannerPort = "MedicalScannerSender";

    private void InitializeScanner()
    {
        SubscribeLocalEvent<GeneticsScannerComponent, MapInitEvent>(OnScannerMapInit);
        SubscribeLocalEvent<GeneticsScannerComponent, NewLinkEvent>(OnNewLink);
        SubscribeLocalEvent<GeneticsScannerComponent, SourcePortDisconnectedEvent>(OnPortDisconnected);
        SubscribeLocalEvent<GeneticsScannerComponent, AnchorStateChangedEvent>(OnAnchorChanged);
        SubscribeLocalEvent<GeneticsScannerComponent, ScanDoAfterEvent>(OnScanDoAfter);
        SubscribeLocalEvent<GeneticsScannerComponent, DoAfterAttemptEvent<ScanDoAfterEvent>>(OnScanCheck);
        SubscribeLocalEvent<GeneticsScannerComponent, AfterActivatableUIOpenEvent>(OnUIOpened);
        SubscribeLocalEvent<MedicalScannerComponent, EntInsertedIntoContainerMessage>(OnMedicalScannerInserted);
        SubscribeLocalEvent<MedicalScannerComponent, EntRemovedFromContainerMessage>(OnMedicalScannerRemoved);
        Subs.BuiEvents<GeneticsScannerComponent>(GeneticsConsoleUiKey.Key, subs =>
        {
            subs.Event<GeneticsConsoleScanMessage>(OnScan);
        });
    }

    private void OnScannerMapInit(Entity<GeneticsScannerComponent> ent, ref MapInitEvent args)
    {
        // handheld scanners don't need a medical scanner
        if (_handheldQuery.HasComp(ent))
            SetScanner(ent, ent.Owner, null);
        else
            UpdateLinkedScanner(ent);
    }

    private void OnNewLink(Entity<GeneticsScannerComponent> ent, ref NewLinkEvent args)
    {
        if (args.SourcePort == ScannerPort)
            UpdateLinkedScanner(ent);
    }

    private void OnPortDisconnected(Entity<GeneticsScannerComponent> ent, ref SourcePortDisconnectedEvent args)
    {
        if (args.Port == ScannerPort)
            SetScanner(ent, null, null);
    }

    private void OnAnchorChanged(Entity<GeneticsScannerComponent> ent, ref AnchorStateChangedEvent args)
    {
        if (args.Anchored)
            UpdateLinkedScanner(ent);
        else
            SetScanner(ent, null, null);
    }

    private void OnMedicalScannerInserted(Entity<MedicalScannerComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID == ent.Comp.BodyContainer?.ID)
            UpdateConsoles(ent, args.Entity);
    }

    private void OnMedicalScannerRemoved(Entity<MedicalScannerComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID == ent.Comp.BodyContainer?.ID)
            UpdateConsoles(ent, null);
    }

    private void UpdateConsoles(EntityUid scanner, EntityUid? mob)
    {
        if (!_sinkQuery.TryComp(scanner, out var sink))
            return;

        foreach (var source in sink.LinkedSources)
        {
            if (ScannerQuery.TryComp(source, out var console) && console.Scanner == scanner)
                SetScanner((source, console), scanner, mob);
        }
    }

    /// <summary>
    /// Finds a linked medical scanner that is close enough to be used by the console.
    /// </summary>
    private void UpdateLinkedScanner(Entity<GeneticsScannerComponent> ent)
    {
        if (!_sourceQuery.TryComp(ent, out var source))
            return;

        foreach (var (port, sinks) in source.Outputs)
        {
            if (port != ScannerPort)
                continue;

            foreach (var sink in sinks)
            {
                if (!_medicalScannerQuery.TryComp(sink, out var scanner) || !_transform.InRange(ent.Owner, sink, source.Range))
                    continue;

                SetScanner(ent, sink, scanner.BodyContainer.ContainedEntity);
                return;
            }
        }

        SetScanner(ent, null, null);
    }

    private void OnScan(Entity<GeneticsScannerComponent> ent, ref GeneticsConsoleScanMessage args)
    {
        if (ent.Comp.ScannedMob is not {} mob)
            return;

        if (!CanScan(ent.AsNullable(), mob))
            return;

        var doAfterArgs = new DoAfterArgs(
            EntityManager,
            args.Actor,
            ent.Comp.ScanDelay,
            new ScanDoAfterEvent(GetNetEntity(mob)),
            eventTarget: ent,
            used: ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            AttemptFrequency = AttemptFrequency.EveryTick
        };
        StartWork(ent.AsNullable(), doAfterArgs, "genetics-console-chat-scanning");
    }

    private void OnScanDoAfter(Entity<GeneticsScannerComponent> ent, ref ScanDoAfterEvent args)
    {
        StopWork(ent.AsNullable());
        if (args.Cancelled)
        {
            Speak(ent, "genetics-console-chat-scan-failed");
            return;
        }

        args.Handled = true;
        var mob = GetEntity(args.Mob);
        if (!CanScan(ent.AsNullable(), mob))
        {
            Speak(ent, "genetics-console-chat-scan-failed");
            return;
        }

        var damage = Mutation.GetGeneticDamage(mob);
        if (damage > ent.Comp.MaxGeneticDamage)
        {
            Speak(ent, "genetics-console-chat-genetic-damage");
            return;
        }

        _adminLog.Add(LogType.Genetics, LogImpact.Low, $"{mob:target} was scanned by {args.User:user} with console {ent.Owner:console}");
        _audio.PlayPvs(ent.Comp.ScanSound, ent);

        Speak(ent, "genetics-console-chat-scanned");
        Genome.ScanGenome(mob);
        UpdateUI(ent.AsNullable());
    }

    private void OnScanCheck(Entity<GeneticsScannerComponent> ent, ref DoAfterAttemptEvent<ScanDoAfterEvent> args)
    {
        var mob = GetEntity(args.Event.Mob);
        if (!CanKeepWorkingOn(ent.AsNullable(), mob))
            args.Cancel();
    }

    private void OnUIOpened(Entity<GeneticsScannerComponent> ent, ref AfterActivatableUIOpenEvent args)
    {
        UpdateUI(ent.AsNullable());
    }

    private void SetScanner(Entity<GeneticsScannerComponent> ent, EntityUid? scanner, EntityUid? mob)
    {
        if (TerminatingOrDeleted(ent) || ent.Comp.Scanner == scanner && ent.Comp.ScannedMob == mob)
            return;

        ent.Comp.Scanner = scanner;
        ent.Comp.ScannedMob = mob;
        Dirty(ent);
        UpdateUI(ent.AsNullable());
    }

    /// <summary>
    /// Starts a doafter that has to end before the console can be used for anything else.
    /// It must not have a target, because a mob inside of the medical scanner is never accessible to the user.
    /// <see cref="SharedGeneticsConsoleSystem.CanKeepWorkingOn"/> checks the mob instead.
    /// </summary>
    private void StartWork(Entity<GeneticsScannerComponent?> ent, DoAfterArgs args, LocId message)
    {
        if (!ScannerQuery.Resolve(ent, ref ent.Comp))
            return;

        // it is set first because an instant doafter ends inside of TryStartDoAfter
        // it's a time and not a bool, so the console can't get stuck if the user is deleted
        ent.Comp.BusyUntil = Timing.CurTime + args.Delay;
        Dirty(ent, ent.Comp);

        if (_doAfter.TryStartDoAfter(args))
            Speak(ent, message);
        else
            StopWork(ent);
    }

    private void StopWork(Entity<GeneticsScannerComponent?> ent)
    {
        if (!ScannerQuery.Resolve(ent, ref ent.Comp))
            return;

        ent.Comp.BusyUntil = TimeSpan.Zero;
        Dirty(ent, ent.Comp);
    }

    private void UpdateUI(Entity<GeneticsScannerComponent?> ent)
    {
        if (!ScannerQuery.Resolve(ent, ref ent.Comp))
            return;

        var sequences = new List<SequenceState>();
        if (ent.Comp.ScannedMob is {} mob)
            Genome.AddSequenceStates(mob, sequences);
        _ui.SetUiState(ent.Owner, GeneticsConsoleUiKey.Key, new GeneticsConsoleState(sequences));
    }
}
