// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.Genetics.Console;
using Robust.Client.UserInterface;

namespace Content.Client._Polonium.Genetics.UI;

public sealed partial class GeneticsScannerBUI(EntityUid owner, Enum key) : BoundUserInterface(owner, key)
{
    private GeneticsScannerWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<GeneticsScannerWindow>();
        _window.SetEntity(Owner);
        _window.OnScan += () => SendMessage(new GeneticsConsoleScanMessage());
        _window.OnPrint += i => SendMessage(new GeneticsPrintScanMessage(i));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        if (state is GeneticsConsoleState cast)
            _window?.UpdateState(cast);
    }
}
