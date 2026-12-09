// SPDX-FileCopyrightText: 2026 maciejwalendziuk <15122746+maciejwalendziuk@users.noreply.github.com>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server.Administration;
using Content.Shared._Polonium.Medical.PatientIntake;
using Content.Shared.Administration;
using Robust.Shared.Console;

namespace Content.Server._Polonium.Medical.PatientIntake;

/// <summary>
/// Ends the wait before an intake machine's next offers, so they appear on the next tick it runs.
/// </summary>
[AdminCommand(AdminFlags.Round)]
public sealed partial class PatientIntakeStartCommand : LocalizedEntityCommands
{
    public override string Command => "patientintake_start";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 1)
        {
            shell.WriteError(Help);
            return;
        }

        if (!NetEntity.TryParse(args[0], out var netMachine)
            || !EntityManager.TryGetEntity(netMachine, out var machine)
            || !EntityManager.TryGetComponent<PatientIntakeMachineComponent>(machine, out var comp))
        {
            shell.WriteError(Loc.GetString("cmd-patientintake_start-no-machine", ("uid", args[0])));
            return;
        }

        comp.UntilNextCase = TimeSpan.Zero;
        shell.WriteLine(Loc.GetString("cmd-patientintake_start-done"));
    }

    public override CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return args.Length == 1
            ? CompletionResult.FromHintOptions(CompletionHelper.Components<PatientIntakeMachineComponent>(args[0]),
                Loc.GetString("cmd-patientintake_start-arg-machine"))
            : CompletionResult.Empty;
    }
}
