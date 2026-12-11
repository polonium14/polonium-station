using Content.Shared._Polonium.Medical.PatientIntake;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._Polonium.Medical.PatientIntake;

[UsedImplicitly]
public sealed class PatientIntakeBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [ViewVariables]
    private PatientIntakeWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<PatientIntakeWindow>();
        _window.OnAccept += id => SendMessage(new PatientIntakeAcceptMessage(id));
        _window.OnReject += id => SendMessage(new PatientIntakeRejectMessage(id));
        _window.OnReturn += confirmed => SendMessage(new PatientIntakeReturnMessage(confirmed));
        _window.OnMarkMissing += () => SendMessage(new PatientIntakeMarkMissingMessage());
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is PatientIntakeBuiState intake)
            _window?.UpdateState(intake);
    }

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);

        if (message is PatientIntakeReturnWarningMessage warning)
            _window?.ShowConfirm(warning.Lines);
    }
}
