using Content.Shared.Antag;
using Robust.Shared.Player;

// ReSharper disable once CheckNamespace
namespace Content.Server.Antag;

public sealed partial class ServerAntagSelectionSystem
{
    protected override bool IsSpeciesValid(ICommonSession session, AntagSpecifierPrototype def)
    {
        if (def.Blacklist == null || !_pref.TryGetCachedPreferences(session.UserId, out var prefs))
            return true;

        return !ProtoMan.Resolve(prefs.SelectedCharacter.Species, out var species)
               || !ProtoMan.Resolve(species.Prototype, out var body)
               || !Whitelist.IsWhitelistPass(def.Blacklist, body);
    }
}
