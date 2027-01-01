// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Research.Components;
using Content.Shared._Polonium.Genetics.Console;
using Robust.Client.UserInterface;

namespace Content.Client._Polonium.Genetics.UI;

public sealed partial class GeneticsConsoleBUI : BoundUserInterface
{
    private GeneticsConsoleWindow? _window;

    public GeneticsConsoleBUI(EntityUid owner, Enum key) : base(owner, key)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<GeneticsConsoleWindow>();
        _window.SetEntity(Owner);
        _window.OnSelectServer += () => SendMessage(new ConsoleServerSelectionMessage());
        _window.OnScan += () => SendMessage(new GeneticsConsoleScanMessage());
        _window.OnScramble += () => SendMessage(new GeneticsConsoleScrambleMessage());
        _window.OnSetBase += (s, i, c) => SendMessage(new GeneticsConsoleSetBaseMessage(s, i, c));
        _window.OnWriteMutation += i => SendMessage(new GeneticsConsoleWriteMutationMessage(i));
        _window.OnSequence += i => SendMessage(new GeneticsConsoleSequenceMessage(i));
        _window.OnResetSequence += i => SendMessage(new GeneticsConsoleResetSequenceMessage(i));
        _window.OnPrint += p => SendMessage(new GeneticsConsolePrintMessage(p));
        _window.OnCombine += i => SendMessage(new GeneticsConsoleCombineMessage(i));
        _window.OnSaveEnzymes += () => SendMessage(new GeneticsConsoleSaveEnzymesMessage());
        _window.OnApplyEnzymes += () => SendMessage(new GeneticsConsoleApplyEnzymesMessage());
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        if (state is not GeneticsConsoleState cast)
            return;

        _window?.UpdateState(cast);
    }
}
