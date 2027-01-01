using Content.Client._Polonium.Xenobiology.UI;
using Content.Shared._Polonium.Xenobiology;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Player;

namespace Content.Client._Polonium.Xenobiology;

/// <summary>
/// Keeps the stock of a xenobiology console on the screen of whoever is using it.
/// </summary>
public sealed partial class XenobiologyConsoleStatusSystem : EntitySystem
{
    private const int ScreenMargin = 12;

    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IUserInterfaceManager _ui = default!;

    private XenobiologyConsoleStatus? _status;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<XenobiologyOperatorComponent, AfterAutoHandleStateEvent>(OnState);
        SubscribeLocalEvent<XenobiologyOperatorComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<LocalPlayerAttachedEvent>(OnAttached);
        SubscribeLocalEvent<LocalPlayerDetachedEvent>(OnDetached);
        _ui.OnScreenChanged += OnScreenChanged;
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _ui.OnScreenChanged -= OnScreenChanged;
        Hide();
    }

    private void OnState(Entity<XenobiologyOperatorComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        Refresh();
    }

    private void OnShutdown(Entity<XenobiologyOperatorComponent> ent, ref ComponentShutdown args)
    {
        if (_player.LocalEntity == ent.Owner)
            Hide();
    }

    private void OnAttached(LocalPlayerAttachedEvent args)
    {
        Refresh();
    }

    private void OnDetached(LocalPlayerDetachedEvent args)
    {
        Hide();
    }

    private void OnScreenChanged((UIScreen? Old, UIScreen? New) args)
    {
        Hide();
        Refresh();
    }

    private void Refresh()
    {
        if (!TryComp<XenobiologyOperatorComponent>(_player.LocalEntity, out var stock) || _ui.ActiveScreen is not { } screen)
        {
            Hide();
            return;
        }

        if (_status == null)
        {
            _status = new XenobiologyConsoleStatus();
            screen.AddChild(_status);
            LayoutContainer.SetAnchorAndMarginPreset(
                _status,
                LayoutContainer.LayoutPreset.CenterLeft,
                margin: ScreenMargin);
        }

        _status.Update(stock);
    }

    private void Hide()
    {
        _status?.Orphan();
        _status = null;
    }
}
