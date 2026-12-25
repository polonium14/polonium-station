using System.Linq;
using Content.Shared.Access.Systems;
using Content.Shared.Cargo.Components;
using Content.Shared.Emag.Systems;

namespace Content.Shared._Polonium.Cargo;

/// <summary>
/// Decides who may withdraw or transfer a department's funds on a cargo order console.
/// </summary>
public sealed partial class CargoAccountActionSystem : EntitySystem
{
    [Dependency] private AccessReaderSystem _accessReader = default!;
    [Dependency] private EmagSystem _emag = default!;

    /// <summary>
    /// Whether <paramref name="user"/> may withdraw or transfer funds on <paramref name="console"/>: they hold one of
    /// its <see cref="CargoOrderConsoleComponent.AccountActionAccess"/>, the console requires none, or it is emagged.
    /// The console's own access is checked separately, like for orders.
    /// </summary>
    public bool CanUseAccountActions(EntityUid user, Entity<CargoOrderConsoleComponent?> console)
    {
        if (!Resolve(console, ref console.Comp, false))
            return false;

        if (console.Comp.AccountActionAccess.Count == 0 || _emag.CheckFlag(console, EmagType.Interaction))
            return true;

        return _accessReader.FindAccessTags(user).Any(console.Comp.AccountActionAccess.Contains);
    }
}
