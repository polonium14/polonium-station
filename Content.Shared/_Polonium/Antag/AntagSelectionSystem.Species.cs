using Robust.Shared.Player;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Antag;

public abstract partial class AntagSelectionSystem
{
    /// <summary>
    /// Whether the species of the character a player is about to spawn as can become this antagonist.
    /// Antagonists are picked before there is a body to check.
    /// </summary>
    protected virtual bool IsSpeciesValid(ICommonSession session, AntagSpecifierPrototype def)
    {
        return true;
    }
}
