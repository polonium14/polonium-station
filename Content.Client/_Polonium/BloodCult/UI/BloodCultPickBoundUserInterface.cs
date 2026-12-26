// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Client.UserInterface.Controls;
using Content.Shared._Polonium.BloodCult;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Shared.Prototypes;

namespace Content.Client._Polonium.BloodCult.UI;

/// <summary>
/// Radial menu with runes, spells, items or forms to pick from.
/// </summary>
[UsedImplicitly]
public sealed partial class BloodCultPickBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [Dependency] private IPrototypeManager _prototype = default!;

    private SimpleRadialMenu? _menu;

    protected override void Open()
    {
        base.Open();

        _menu = this.CreateWindow<SimpleRadialMenu>();
        _menu.OpenOverMouseScreenPosition();
        if (State != null)
            UpdateState(State);
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (_menu == null || state is not BloodCultPickState pick)
            return;

        var options = new List<RadialMenuOptionBase>();
        foreach (var entry in pick.Entries)
        {
            if (!_prototype.TryIndex(entry.Icon, out var prototype))
                continue;

            options.Add(new RadialMenuActionOption<string>(id => SendMessage(new BloodCultPickMessage(id)), entry.Id)
            {
                IconSpecifier = RadialMenuIconSpecifier.With(entry.Icon),
                ToolTip = entry.Note == null
                    ? Loc.GetString("blood-cult-pick-tooltip", ("name", prototype.Name), ("description", prototype.Description))
                    : Loc.GetString("blood-cult-pick-tooltip-note", ("name", prototype.Name), ("description", prototype.Description), ("note", entry.Note)),
            });
        }

        _menu.SetButtons(options);
    }
}
