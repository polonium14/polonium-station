using Content.Client.UserInterface;
using Content.Shared._Polonium.PdaApps;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using JetBrains.Annotations;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Shared.Timing;

namespace Content.Client._Polonium.PdaApps;

[UsedImplicitly]
public sealed partial class PdaAppServerBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey), IBuiPreTickUpdate
{
    /// <summary>
    /// How often the player's access is checked again, because it changes with the ID card they hold or wear.
    /// </summary>
    private static readonly TimeSpan AccessCheckInterval = TimeSpan.FromSeconds(0.25);

    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _player = default!;

    [ViewVariables]
    private PdaAppServerWindow? _window;

    private bool _canManage;
    private TimeSpan _nextAccessCheck;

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

        _canManage = CanManage();
        _window?.UpdateState(serverState, _canManage);
    }

    void IBuiPreTickUpdate.PreTickUpdate()
    {
        if (_timing.RealTime < _nextAccessCheck)
            return;

        _nextAccessCheck = _timing.RealTime + AccessCheckInterval;
        if (State is { } state && CanManage() != _canManage)
            UpdateState(state);
    }

    private bool CanManage()
    {
        if (_player.LocalEntity is not { } player)
            return false;

        if (!EntMan.TryGetComponent<AccessReaderComponent>(Owner, out var reader))
            return true;

        // The overload that takes the user would add an entry to the access log with every check.
        var access = EntMan.System<AccessReaderSystem>();
        var items = access.FindPotentialAccessItems(player);
        access.FindStationRecordKeys(player, out var recordKeys, items);
        return access.IsAllowed(access.FindAccessTags(player, items), recordKeys, Owner, reader);
    }
}
