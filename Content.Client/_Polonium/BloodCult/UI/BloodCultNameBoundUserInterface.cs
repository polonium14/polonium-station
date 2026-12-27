// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.BloodCult;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._Polonium.BloodCult.UI;

/// <summary>
/// Asks for the name of a new teleport rune.
/// </summary>
[UsedImplicitly]
public sealed partial class BloodCultNameBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    protected override void Open()
    {
        base.Open();

        var window = this.CreateWindow<BloodCultNameWindow>();
        window.OnNamed += name => SendMessage(new BloodCultNameMessage(name));
    }
}
