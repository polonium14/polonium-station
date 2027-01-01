// SPDX-FileCopyrightText: 2022 Julian Giebel <juliangiebel@live.de>
// SPDX-FileCopyrightText: 2022 Nemanja <98561806+EmoGarbage404@users.noreply.github.com>
// SPDX-FileCopyrightText: 2023 TemporalOroboros <TemporalOroboros@gmail.com>
// SPDX-FileCopyrightText: 2023 metalgearsloth <31366439+metalgearsloth@users.noreply.github.com>
// SPDX-FileCopyrightText: 2026 maciejwalendziuk <15122746+maciejwalendziuk@users.noreply.github.com>
// SPDX-FileCopyrightText: 2026 pathetic meowmeow <uhhadd@gmail.com>
// SPDX-FileCopyrightText: 2026 taydeo <tay@funkystation.org>
// SPDX-FileCopyrightText: 2026 taydeo <td12233a@gmail.com>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Client.UserInterface.Fragments;
using Content.Shared.CartridgeLoader;
using Robust.Client.UserInterface;
using Robust.Shared.Timing;

namespace Content.Client.CartridgeLoader;

/// <summary>
/// A BUI for cartridge loaders like the PDA. Wraps <see cref="UIFragment"/> for each app/menu.
/// </summary>
/// <seealso cref="CartridgeLoaderComponent"/>
public abstract partial class CartridgeLoaderBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [Dependency] private IGameTiming _timing = default!;

    [ViewVariables]
    private EntityUid? _activeProgram;

    [ViewVariables]
    private UIFragment? _activeCartridgeUI;

    [ViewVariables]
    private Control? _activeUiFragment;

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is not CartridgeLoaderUiState loaderUiState)
        {
            _activeCartridgeUI?.UpdateState(state);
            return;
        }

        // TODO move this to a component state and ensure the net ids.
        var programs = GetCartridgeComponents(EntMan.GetEntityList(loaderUiState.Programs));
        UpdateAvailablePrograms(programs);

        SetActiveProgram(EntMan.GetEntity(loaderUiState.ActiveUI)); // Polonium: split off, see SyncActiveProgram
    }

    // Polonium: the loader and its programs share one UI state, and only the last one set in a tick reaches the client.
    // A program that opens sends its own state right away, so the loader's state that names it as active gets lost,
    // and resetting the prediction closes the program again.
    /// <summary>
    /// Shows the program that's active according to the component, if the UI state didn't tell about it.
    /// </summary>
    public void SyncActiveProgram()
    {
        if (!EntMan.TryGetComponent<CartridgeLoaderComponent>(Owner, out var loader) || loader.ActiveProgram == _activeProgram)
            return;

        SetActiveProgram(loader.ActiveProgram);

        if (State is { } state and not CartridgeLoaderUiState)
            _activeCartridgeUI?.UpdateState(state);
    }

    private void SetActiveProgram(EntityUid? activeUI)
    {
        // Polonium end
        // Prevent the active program's UI from getting rebuilt and attached multiple times.
        if (_activeProgram == activeUI && _activeUiFragment is not null)
            return;

        _activeProgram = activeUI;

        var ui = RetrieveCartridgeUI(activeUI);
        var comp = RetrieveCartridgeComponent(activeUI);
        var control = ui?.GetUIFragmentRoot();

        if (_activeUiFragment is not null)
            DetachCartridgeUI(_activeUiFragment);

        if (control is not null && _activeProgram.HasValue)
            AttachCartridgeUI(control, Loc.GetString(comp?.ProgramName ?? "default-program-name"));

        _activeCartridgeUI = ui;
        _activeUiFragment?.Orphan();
        _activeUiFragment = control;

        if (control is not null && _activeProgram.HasValue)
            SendCartridgeUiReadyEvent(_activeProgram.Value);
    }

    protected void ActivateCartridge(EntityUid cartridgeUid)
    {
        var message = new CartridgeLoaderUiMessage(EntMan.GetNetEntity(cartridgeUid), CartridgeUiMessageAction.Activate);
        SendPredictedMessage(message);
    }

    protected void DeactivateActiveCartridge()
    {
        if (!_activeProgram.HasValue)
            return;

        var message = new CartridgeLoaderUiMessage(EntMan.GetNetEntity(_activeProgram.Value), CartridgeUiMessageAction.Deactivate);
        SendPredictedMessage(message);
    }

    protected void InstallCartridge(EntityUid cartridgeUid)
    {
        var message = new CartridgeLoaderUiMessage(EntMan.GetNetEntity(cartridgeUid), CartridgeUiMessageAction.Install);
        SendPredictedMessage(message);
    }

    protected void UninstallCartridge(EntityUid cartridgeUid)
    {
        var message = new CartridgeLoaderUiMessage(EntMan.GetNetEntity(cartridgeUid), CartridgeUiMessageAction.Uninstall);
        SendPredictedMessage(message);
    }

    private List<(EntityUid, CartridgeComponent)> GetCartridgeComponents(List<EntityUid> programs)
    {
        var components = new List<(EntityUid, CartridgeComponent)>();

        foreach (var program in programs)
        {
            var component = RetrieveCartridgeComponent(program);
            if (component is not null)
                components.Add((program, component));
        }

        return components;
    }

    /// <summary>
    /// The implementing ui needs to add the passed ui fragment as a child to itself
    /// </summary>
    protected abstract void AttachCartridgeUI(Control cartridgeUIFragment, string? title);

    /// <summary>
    /// The implementing ui needs to remove the passed ui from itself
    /// </summary>
    protected abstract void DetachCartridgeUI(Control cartridgeUIFragment);

    protected abstract void UpdateAvailablePrograms(List<(EntityUid, CartridgeComponent)> programs);

    protected CartridgeComponent? RetrieveCartridgeComponent(EntityUid? cartridgeUid)
    {
        return EntMan.GetComponentOrNull<CartridgeComponent>(cartridgeUid);
    }

    private void SendCartridgeUiReadyEvent(EntityUid cartridgeUid)
    {
        var message = new CartridgeLoaderUiMessage(EntMan.GetNetEntity(cartridgeUid), CartridgeUiMessageAction.UIReady);
        if (_timing.InPrediction && _timing.IsFirstTimePredicted)
            SendPredictedMessage(message);
        else
            SendMessage(message);
    }

    private UIFragment? RetrieveCartridgeUI(EntityUid? cartridgeUid)
    {
        var component = EntMan.GetComponentOrNull<UIFragmentComponent>(cartridgeUid);
        component?.Ui?.Setup(this, cartridgeUid);
        return component?.Ui;
    }
}
