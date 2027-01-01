using Content.Server.Administration;
using Content.Shared._Polonium.Exodrone;
using Content.Shared.Administration;
using Robust.Shared.Console;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Exodrone;

/// <summary>
/// Makes a site with a chosen adventure right next to the station, to test the adventure or to run an event.
/// </summary>
[AdminCommand(AdminFlags.Fun)]
public sealed partial class ExodroneAdventureCommand : LocalizedEntityCommands
{
    [Dependency] private ExodroneSystem _exodrone = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    public override string Command => "exodroneadventure";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 1 || !_proto.TryIndex<ExodroneAdventurePrototype>(args[0], out var adventure))
        {
            shell.WriteError(Help);
            return;
        }

        shell.WriteLine(Loc.GetString("cmd-exodroneadventure-success", ("site", _exodrone.CreateAdventureSite(adventure))));
    }

    public override CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return args.Length == 1
            ? CompletionResult.FromHintOptions(CompletionHelper.PrototypeIDs<ExodroneAdventurePrototype>(proto: _proto), Loc.GetString("cmd-exodroneadventure-hint"))
            : CompletionResult.Empty;
    }
}
