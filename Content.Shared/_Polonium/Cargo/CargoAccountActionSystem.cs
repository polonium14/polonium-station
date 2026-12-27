using System.Linq;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.Cargo.Components;

namespace Content.Shared._Polonium.Cargo;

/// <summary>
/// Decides who may withdraw or transfer a department's funds on a cargo order console.
/// </summary>
public sealed partial class CargoAccountActionSystem : EntitySystem
{
    [Dependency] private AccessReaderSystem _accessReader = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CargoOrderConsoleComponent, AccessReaderConfigurationChangedEvent>(OnAccessConfigured);
    }

    /// <summary>
    /// Setting up the access reader again after an access breaker repairs the head's access too.
    /// </summary>
    private void OnAccessConfigured(Entity<CargoOrderConsoleComponent> ent, ref AccessReaderConfigurationChangedEvent args)
    {
        if (!ent.Comp.AccountActionAccessBroken)
            return;

        ent.Comp.AccountActionAccessBroken = false;
        Dirty(ent);
    }

    /// <summary>
    /// Whether <paramref name="user"/> may withdraw or transfer funds on <paramref name="console"/>: they hold one of
    /// its <see cref="CargoOrderConsoleComponent.AccountActionAccess"/>, or the console requires none, also while
    /// an access breaker suspends it. An ordinary emag only hides who did it.
    /// The console's own access is checked separately, like for orders.
    /// </summary>
    public bool CanUseAccountActions(EntityUid user, Entity<CargoOrderConsoleComponent?> console)
    {
        if (!Resolve(console, ref console.Comp, false))
            return false;

        if (console.Comp.AccountActionAccess.Count == 0 || console.Comp.AccountActionAccessBroken)
            return true;

        return _accessReader.FindAccessTags(user).Any(console.Comp.AccountActionAccess.Contains);
    }
}
