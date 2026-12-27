// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.BloodCult;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._Polonium.BloodCult.UI;

/// <summary>
/// List of teleport runes or cultists to pick from.
/// </summary>
[UsedImplicitly]
public sealed partial class BloodCultDestinationBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private BloodCultDestinationWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<BloodCultDestinationWindow>();
        _window.OnPicked += entity => SendMessage(new BloodCultDestinationMessage(entity));
        if (State != null)
            UpdateState(State);
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is BloodCultDestinationState destination)
            _window?.SetEntries(destination.Entries);
    }
}
