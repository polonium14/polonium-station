using Content.Client.CartridgeLoader;
using Content.Client.PDA;
using Robust.Client.GameObjects;
using Robust.Client.Player;

namespace Content.Client._Polonium.CartridgeLoader;

/// <summary>
/// Keeps open PDAs showing the program that is really active and the right home screen. Done once per frame,
/// after prediction has settled, because both go back and forth while predicted ticks are reset and replayed.
/// </summary>
public sealed partial class CartridgeLoaderUiSystem : EntitySystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private readonly List<CartridgeLoaderBoundUserInterface> _open = new();

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (_player.LocalEntity is not { } player)
            return;

        // Switching programs sends messages, so the open UIs are collected first.
        _open.Clear();
        foreach (var (uid, key) in _ui.GetActorUis(player))
        {
            if (_ui.TryGetOpenUi(uid, key, out var bui) && bui is CartridgeLoaderBoundUserInterface loader)
                _open.Add(loader);
        }

        foreach (var bui in _open)
        {
            bui.SyncActiveProgram();
            if (bui is PdaBoundUserInterface pda)
                pda.SyncHomeScreen();
        }
    }
}
