// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.Genetics.Console;
using Content.Shared.Database;
using Content.Shared.DoAfter;

namespace Content.Server._Polonium.Genetics.Console;

public sealed partial class GeneticsConsoleSystem
{
    [Dependency] private UniqueEnzymesSystem _enzymes = default!;

    private void InitializeEnzymes()
    {
        SubscribeLocalEvent<GeneticsConsoleEnzymesComponent, MapInitEvent>(OnEnzymesMapInit);
        SubscribeLocalEvent<GeneticsConsoleEnzymesComponent, ApplyEnzymesDoAfterEvent>(OnApplyEnzymesDoAfter);
        SubscribeLocalEvent<GeneticsConsoleEnzymesComponent, DoAfterAttemptEvent<ApplyEnzymesDoAfterEvent>>(OnApplyEnzymesCheck);
        Subs.BuiEvents<GeneticsConsoleEnzymesComponent>(GeneticsConsoleUiKey.Key, subs =>
        {
            subs.Event<GeneticsConsoleSaveEnzymesMessage>(OnSaveEnzymes);
            subs.Event<GeneticsConsoleApplyEnzymesMessage>(OnApplyEnzymes);
        });
    }

    private void OnEnzymesMapInit(Entity<GeneticsConsoleEnzymesComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.NextApply = Timing.CurTime + ent.Comp.ApplyDelay;
        Dirty(ent);
    }

    private void OnSaveEnzymes(Entity<GeneticsConsoleEnzymesComponent> ent, ref GeneticsConsoleSaveEnzymesMessage args)
    {
        if (GetWorkableMob(ent.Owner) is not {} mob ||
            _disk.GetDisk(ent.Owner) is not {} disk)
            return;

        var name = Name(mob);
        if (disk.Comp.Enzymes?.Name == name) // do nothing if it's the same as on disk
            return;

        _disk.SetEnzymes(disk, _enzymes.GetEnzymes(mob));

        _adminLog.Add(LogType.Genetics, LogImpact.Low, $"{args.Actor:user} saved {name:name}'s unique enzymes to {disk.Owner:disk} with console {ent.Owner:console}");

        _audio.PlayPvs(ent.Comp.SaveSound, ent);
    }

    private void OnApplyEnzymes(Entity<GeneticsConsoleEnzymesComponent> ent, ref GeneticsConsoleApplyEnzymesMessage args)
    {
        if (Timing.CurTime < ent.Comp.NextApply ||
            _disk.GetDisk(ent.Owner)?.Comp.Enzymes == null ||
            GetWorkableMob(ent.Owner) is not {} mob ||
            !Genome.IsScanned(mob)) // need to scan before applying unique enzymes
            return;

        var doAfterArgs = new DoAfterArgs(EntityManager,
            args.Actor,
            ent.Comp.ApplyDuration,
            new ApplyEnzymesDoAfterEvent(GetNetEntity(mob)),
            eventTarget: ent,
            used: ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            AttemptFrequency = AttemptFrequency.EveryTick
        };
        StartWork(ent.Owner, doAfterArgs, "genetics-console-chat-applying-enzymes");
    }

    private void OnApplyEnzymesDoAfter(Entity<GeneticsConsoleEnzymesComponent> ent, ref ApplyEnzymesDoAfterEvent args)
    {
        StopWork(ent.Owner);
        if (args.Cancelled)
        {
            Speak(ent, "genetics-console-chat-apply-enzymes-failed");
            return;
        }

        args.Handled = true;
        var mob = GetEntity(args.Mob);
        if (!CanWorkOn(ent.Owner, mob))
        {
            Speak(ent, "genetics-console-chat-apply-enzymes-failed");
            return;
        }

        var damage = Mutation.GetGeneticDamage(mob);
        if (damage > ent.Comp.MaxGeneticDamage)
        {
            Speak(ent, "genetics-console-chat-genetic-damage");
            return;
        }

        var now = Timing.CurTime;
        if (now < ent.Comp.NextApply || _disk.GetDisk(ent.Owner)?.Comp.Enzymes is not {} enzymes)
            return; // should be impossible

        ent.Comp.NextApply = now + ent.Comp.ApplyDelay;
        Dirty(ent);

        Speak(ent, "genetics-console-chat-applied-enzymes");
        _enzymes.ChangeEnzymes(mob, enzymes);

        _adminLog.Add(LogType.Genetics, LogImpact.High, $"{args.User:user} applied unique enzymes of '{enzymes.Name:name}' to {mob:target} with console {ent.Owner:console}");

        _audio.PlayPvs(ent.Comp.ApplySound, ent);
    }

    private void OnApplyEnzymesCheck(Entity<GeneticsConsoleEnzymesComponent> ent, ref DoAfterAttemptEvent<ApplyEnzymesDoAfterEvent> args)
    {
        var mob = GetEntity(args.Event.Mob);
        if (!CanKeepWorkingOn(ent.Owner, mob))
            args.Cancel();
    }
}
