using Content.Server.Administration;
using Content.Shared.Administration;
using Robust.Shared.Console;

namespace Content.Server._Polonium.Spy;

/// <summary>
/// Makes a new list of spy bounties right away.
/// </summary>
[AdminCommand(AdminFlags.Fun)]
public sealed partial class SpyRefreshCommand : LocalizedEntityCommands
{
    [Dependency] private SpyRuleSystem _rule = default!;

    public override string Command => "spyrefresh";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        var count = 0;
        var query = EntityManager.EntityQueryEnumerator<SpyRuleComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            _rule.Refresh((uid, comp));
            count++;
        }

        shell.WriteLine(Loc.GetString("cmd-spyrefresh-done", ("count", count)));
    }
}
