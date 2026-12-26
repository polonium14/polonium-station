// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.Spy;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._Polonium.Spy;

[UsedImplicitly]
public sealed class SpyUplinkBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [ViewVariables]
    private SpyUplinkMenu? _menu;

    protected override void Open()
    {
        base.Open();

        _menu = this.CreateWindow<SpyUplinkMenu>();
        _menu.OnCollect += reward => SendMessage(new SpyUplinkCollectMessage(reward));

        // Asked for from here, because contents sent together with the opening could arrive before the window exists.
        SendMessage(new SpyUplinkQueryMessage());
    }

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);

        if (message is SpyUplinkContentsMessage contents)
            _menu?.Update(contents);
    }
}
