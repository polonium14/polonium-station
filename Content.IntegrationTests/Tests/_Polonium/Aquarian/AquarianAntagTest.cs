#nullable enable
using Content.IntegrationTests.Fixtures;
using Content.Server.GameTicking;
using Content.Server.Preferences.Managers;
using Content.Shared.Antag;
using Content.Shared.Antag.Components;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Preferences;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Aquarian;

/// <summary>
/// Antagonists are picked in the lobby, when nobody has a body whose immunities could be checked.
/// </summary>
[TestFixture]
public sealed class AquarianAntagTest : GameTest
{
    private static readonly EntProtoId ZombieRule = "Zombie";
    private static readonly ProtoId<AntagSpecifierPrototype> PatientZero = "InitialInfected";
    private static readonly ProtoId<AntagSpecifierPrototype> Thief = "Thief";

    public override PoolSettings PoolSettings => new()
    {
        Dirty = true,
        DummyTicker = false,
        Connected = true,
        InLobby = true,
    };

    [TestCase("Human", true)]
    [TestCase("Aquarian", false)]
    public async Task OnlyThoseWhoCanTurnArePatientZero(string speciesId, bool expected)
    {
        ProtoId<SpeciesPrototype> species = speciesId;
        var player = Pair.Player!;
        var preferences = Server.ResolveDependency<IServerPreferencesManager>();
        await Server.WaitPost(() => preferences.SetProfile(player.UserId, 0, HumanoidCharacterProfile.RandomWithSpecies(species)).Wait());

        await Server.WaitAssertion(() =>
        {
            Assert.That(player.AttachedEntity, Is.Null);
            var rule = SEntMan.System<ServerGameTicker>().AddGameRule(ZombieRule)!.Value.Owner;
            var antag = SEntMan.System<AntagSelectionSystem>();
            Entity<AntagSelectionComponent> selection = (rule, SEntMan.GetComponent<AntagSelectionComponent>(rule));
            Assert.That(antag.IsSessionValid(player, selection, PatientZero), Is.EqualTo(expected));
            Assert.That(antag.IsSessionValid(player, selection, Thief), Is.True, "Other roles are open to everyone");
        });
    }
}
