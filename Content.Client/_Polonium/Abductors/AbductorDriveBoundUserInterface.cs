using Content.Shared._Polonium.Abductors;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._Polonium.Abductors;

[UsedImplicitly]
public sealed class AbductorDriveBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [ViewVariables]
    private AbductorDriveWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<AbductorDriveWindow>();
        _window.OnToggleCloak += () => SendMessage(new AbductorDriveToggleCloakMessage());
        _window.OnJump += () => SendMessage(new AbductorDriveJumpMessage());
        _window.OnBurnCredit += () => SendMessage(new AbductorDriveBurnCreditMessage());
        _window.OnResonance += () => SendMessage(new AbductorDriveResonanceMessage());
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is AbductorDriveBuiState drive)
            _window?.SetState(drive);
    }
}
