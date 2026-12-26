using System.Linq;
using Content.Server._Polonium.Objectives.Traitor; // Polonium
using Content.Server.Administration;
using Content.Shared.Administration;
using JetBrains.Annotations;
using Robust.Shared.Console;

namespace Content.Server.Nuke.Commands;

[UsedImplicitly]
[AdminCommand(AdminFlags.Fun)]
public sealed partial class ToggleNukeCommand : LocalizedCommands
{
    [Dependency] private IEntityManager _entManager = default!;

    public override string Command => "nukearm";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        EntityUid? bombUid = null;
        NukeComponent? bomb = null;

        if (args.Length >= 2)
        {
            if (!_entManager.TryParseNetEntity(args[1], out bombUid))
            {
                shell.WriteError(Loc.GetString("shell-entity-uid-must-be-number"));
                return;
            }
        }
        else
        {
            var query = _entManager.EntityQueryEnumerator<NukeComponent>();

            while (query.MoveNext(out var bomba, out bomb))
            {
                bombUid = bomba;
                break;
            }

            if (bombUid == null)
            {
                shell.WriteError(Loc.GetString("cmd-nukearm-not-found"));
                return;
            }
        }

        var nukeSys = _entManager.System<NukeSystem>();

        // Polonium: arming is refused without the core, so don't touch the timer either
        if (!_entManager.System<StationSecretsSystem>().HasCore(bombUid.Value))
        {
            shell.WriteError(Loc.GetString("traitor-objective-nuke-core-examine-removed"));
            return;
        }

        if (args.Length >= 1)
        {
            if (!float.TryParse(args[0], out var timer))
            {
                shell.WriteError("shell-argument-must-be-number");
                return;
            }

            nukeSys.SetRemainingTime(bombUid.Value, timer, bomb);
        }

        nukeSys.ToggleBomb(bombUid.Value, bomb);
    }

    public override CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        if (args.Length == 1)
        {
            return CompletionResult.FromHint(Loc.GetString("cmd-nukearm-1-help"));
        }

        if (args.Length == 2)
        {
            return CompletionResult.FromHintOptions(CompletionHelper.Components<NukeComponent>(args[1]), Loc.GetString("cmd-nukearm-2-help"));
        }

        return CompletionResult.Empty;
    }
}
