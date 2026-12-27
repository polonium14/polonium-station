using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;

namespace Content.Client._Polonium.GunDeathmatch.UI;

/// <summary>
/// A weapon the way it looks in use.
/// </summary>
public sealed class GunDeathmatchWeaponView : EntityPrototypeView
{
    public void ShowWeapon(EntProtoId weapon)
    {
        SetPrototype(weapon);

        if (Entity is { } entity)
            EntMan.System<GunDeathmatchSystem>().ShowBlade((entity, entity));
    }
}
