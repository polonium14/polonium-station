using Content.Client.UserInterface.Controls;
using Content.Shared._Polonium.Infiltrator;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Shared.Utility;

namespace Content.Client._Polonium.Infiltrator;

/// <summary>
/// The radial menu of the infiltrator implant.
/// </summary>
[UsedImplicitly]
public sealed partial class InfiltratorImplantBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private static readonly SpriteSpecifier UplinkIcon = Icon("/Textures/Objects/Devices/communication.rsi", "old-radio");
    private static readonly SpriteSpecifier LocatorIcon = Icon("/Textures/Objects/Devices/pinpointer.rsi", "pinpointer-syndicate");
    private static readonly SpriteSpecifier ShuttleIcon = Icon("/Textures/Structures/Machines/computers.rsi", "shuttle");
    private static readonly SpriteSpecifier FinishIcon = Icon("/Textures/Objects/Misc/folders.rsi", "folder-colormap");

    private SimpleRadialMenu? _menu;

    protected override void Open()
    {
        base.Open();

        _menu = this.CreateWindow<SimpleRadialMenu>();
        if (State is InfiltratorImplantState state)
            _menu.SetButtons(GetButtons(state));

        _menu.OpenOverMouseScreenPosition();
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is InfiltratorImplantState implantState)
            _menu?.SetButtons(GetButtons(implantState));
    }

    private IEnumerable<RadialMenuOptionBase> GetButtons(InfiltratorImplantState state)
    {
        yield return Action(InfiltratorImplantAction.OpenUplink, "infiltrator-implant-uplink", UplinkIcon);

        yield return new RadialMenuNestedLayerOption(GetLocatorButtons(state))
        {
            ToolTip = Loc.GetString("infiltrator-implant-locator"),
            IconSpecifier = RadialMenuIconSpecifier.With(LocatorIcon),
        };

        if (state.CanCallShuttle)
            yield return Action(InfiltratorImplantAction.CallShuttle, "infiltrator-implant-call-shuttle", ShuttleIcon);

        if (state.CanReturnShuttle)
            yield return Action(InfiltratorImplantAction.ReturnShuttle, "infiltrator-implant-return-shuttle", ShuttleIcon);

        if (state.CanFinish)
            yield return Action(InfiltratorImplantAction.FinishMission, "infiltrator-implant-finish", FinishIcon);
    }

    private List<RadialMenuOptionBase> GetLocatorButtons(InfiltratorImplantState state)
    {
        var buttons = new List<RadialMenuOptionBase>
        {
            Target(state, InfiltratorLocatorComponent.ShuttleTarget, Loc.GetString("infiltrator-shuttle-name"), ShuttleIcon),
        };

        foreach (var target in state.Targets)
        {
            buttons.Add(Target(state, target.Key, target.Name, target.Icon ?? LocatorIcon));
        }

        return buttons;
    }

    private RadialMenuActionOption<InfiltratorImplantAction> Action(InfiltratorImplantAction action, LocId text, SpriteSpecifier icon)
    {
        return new RadialMenuActionOption<InfiltratorImplantAction>(a => SendMessage(new InfiltratorImplantActionMessage(a)), action)
        {
            ToolTip = Loc.GetString(text),
            IconSpecifier = RadialMenuIconSpecifier.With(icon),
        };
    }

    private RadialMenuActionOption<int> Target(InfiltratorImplantState state, int key, string name, SpriteSpecifier icon)
    {
        return new RadialMenuActionOption<int>(t => SendMessage(new InfiltratorLocatorMessage(t)), key)
        {
            ToolTip = name,
            IconSpecifier = RadialMenuIconSpecifier.With(icon),
            IsSelected = state.Target == key,
        };
    }

    private static SpriteSpecifier Icon(string rsi, string state)
    {
        return new SpriteSpecifier.Rsi(new ResPath(rsi), state);
    }
}
