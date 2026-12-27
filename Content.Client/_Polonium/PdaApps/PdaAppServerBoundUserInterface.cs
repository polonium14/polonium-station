using Content.Shared._Polonium.PdaApps;
using Content.Shared.Access.Systems;
using JetBrains.Annotations;
using Robust.Client.Player;
using Robust.Client.UserInterface;

namespace Content.Client._Polonium.PdaApps;

[UsedImplicitly]
public sealed partial class PdaAppServerBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [Dependency] private IPlayerManager _player = default!;

    [ViewVariables]
    private PdaAppServerWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<PdaAppServerWindow>();
        if (EntMan.TryGetComponent<PdaAppServerComponent>(Owner, out var server))
            _window.SetAccessGroups(server.AccessGroups);

        _window.OnSetAccess += (cartridge, levels, enabled) => SendMessage(new PdaAppServerSetAccessMessage(cartridge, levels, enabled));
        _window.OnResetAccess += cartridge => SendMessage(new PdaAppServerResetAccessMessage(cartridge));
        _window.OnEject += cartridge => SendMessage(new PdaAppServerEjectMessage(cartridge));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is not PdaAppServerUiState serverState)
            return;

        var canManage = _player.LocalEntity is { } player && EntMan.System<AccessReaderSystem>().IsAllowed(player, Owner);
        _window?.UpdateState(serverState, canManage);
    }
}
