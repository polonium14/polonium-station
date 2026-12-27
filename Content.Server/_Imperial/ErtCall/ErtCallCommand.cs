using Robust.Shared.Console;
using Content.Shared.Administration;
using Content.Server.Administration;
using Robust.Shared.Prototypes;
using System.Linq;
using Robust.Shared.Audio;
using Robust.Shared.Player;
using Robust.Shared.Audio.Systems;
using Content.Shared._Imperial.ErtCall;
using Content.Server.Chat.Systems;


namespace Content.Server._Imperial.ErtCall;

[AdminCommand(AdminFlags.Admin)]
public sealed partial class CallErt : LocalizedCommands
{
    public override string Description => Loc.GetString("callertcommand-desc");
    public override string Help => Loc.GetString("callertcommand-help");
    [Dependency] private IEntityManager _entity = default!;
    [Dependency] private IPrototypeManager _prototype = default!;

    public override string Command => "callert";

    public override CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        if (args.Length == 1)
        {
            var options = _prototype
                .EnumeratePrototypes<ErtCallPresetPrototype>()
                .Select(p => new CompletionOption(p.ID, p.Desc));

            return CompletionResult.FromHintOptions(options.OrderBy(x => x.Value, StringComparer.Ordinal).ToArray(), Loc.GetString("callertcommand-id-preset"));
        }

        return CompletionResult.Empty;
    }

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        var chatSystem = IoCManager.Resolve<IEntitySystemManager>().GetEntitySystem<ChatSystem>();

        if (args.Length == 0)
        {
            shell.WriteError(Loc.GetString("callertcommand-error-args0"));
            _entity.System<SharedAudioSystem>().PlayGlobal("/Audio/_Polonium/ErtCall/noert.ogg", Filter.Broadcast(), true, AudioParams.Default.WithVolume(10f));
            return;
        }
        if (args.Length > 1)
        {
            shell.WriteError(Loc.GetString("callertcommand-error-args1"));
            return;
        }
        var ertSpawnSystem = _entity.System<CallErtSystem>();
        var protoId = args[0];
        var prototypeManager = _prototype;
        if (!prototypeManager.TryIndex<ErtCallPresetPrototype>(protoId, out var proto))
        {
            shell.WriteError(Loc.GetString("callertcommand-error-prest-not-found", ("protoid", protoId)));
            return;
        }
        if (ertSpawnSystem.SpawnErt(proto))
        {
            _entity.System<SharedAudioSystem>().PlayGlobal(proto.Sound, Filter.Broadcast(), true, AudioParams.Default.WithVolume(10f)); // Polonium: sound from the preset
            shell.WriteLine(Loc.GetString("callertcommand-preset-loaded", ("protoid", protoId)));
            return;
        }
        else
        {
            shell.WriteError(Loc.GetString("callertcommand-error-when-load-grid"));
            return;
        }
    }
}

