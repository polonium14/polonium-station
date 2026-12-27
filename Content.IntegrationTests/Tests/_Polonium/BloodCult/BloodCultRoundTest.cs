// SPDX-License-Identifier: AGPL-3.0-or-later
#nullable enable
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server._Polonium.BloodCult.Components;
using Content.Server.GameTicking;
using Content.Shared._Polonium.BloodCult.Components;
using Content.Shared.GameTicking;
using Content.Shared.Inventory;
using Content.Shared.Mind;
using Content.Shared.Mindshield;
using Content.Shared.Roles;
using Content.Shared.Storage;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.BloodCult;

/// <summary>
/// The blood cult preset in a real round.
/// </summary>
[TestFixture]
public sealed class BloodCultRoundTest : GameTest
{
    private const int Players = 20;
    private const int Cultists = 2;

    private static readonly ProtoId<AntagPrototype> Antag = "BloodCultist";
    private static readonly EntProtoId Dagger = "BloodCultRitualDagger";

    public override PoolSettings PoolSettings => new() { Connected = true, Dirty = true, DummyTicker = false, InLobby = true };

    [Test]
    public async Task ThePresetPicksCultistsAndGivesThemTheirGear()
    {
        var dummies = await Server.AddDummySessions(Players - 1);
        await Pair.RunTicksSync(10);
        var chosen = dummies.Take(Cultists).ToArray();
        foreach (var session in chosen)
        {
            await Pair.SetAntagPreference(Antag, true, session.UserId);
        }

        var ticker = Server.System<ServerGameTicker>();
        await Server.WaitPost(() => ticker.ToggleReadyAll(true));
        await Pair.WaitCommand("forcepreset BloodCult");
        await Pair.RunTicksSync(30);

        await Server.WaitAssertion(() =>
        {
            Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.InRound));
            Assert.That(SEntMan.EntityQuery<BloodCultRuleComponent>().Count(), Is.EqualTo(1));
            Assert.That(SEntMan.EntityQuery<BloodCultistComponent>().Count(), Is.EqualTo(Cultists));

            var inventory = Server.System<InventorySystem>();
            var minds = Server.System<SharedMindSystem>();
            foreach (var session in chosen)
            {
                var body = session.AttachedEntity!.Value;
                Assert.That(SEntMan.HasComponent<BloodCultistComponent>(body), Is.True);
                Server.System<MindShieldSystem>().GetMindshieldStatus(body, out var shielded, out _);
                Assert.That(shielded, Is.False, "A cultist started with a mindshield");
                Assert.That(minds.TryGetMind(body, out var mind, out _), Is.True);
                Assert.That(Server.System<SharedRoleSystem>().MindGetAllRoleInfo(mind).Count(role => role.Prototype == Antag.Id), Is.EqualTo(1));

                Assert.That(inventory.TryGetSlotEntity(body, "back", out var bag), Is.True);
                var items = SEntMan.GetComponent<StorageComponent>(bag!.Value).Container.ContainedEntities;
                Assert.That(items.Any(item => SEntMan.GetComponent<MetaDataComponent>(item).EntityPrototype?.ID == Dagger.Id), Is.True, "There's no dagger in the bag");
            }
        });

        await Server.WaitPost(() => ticker.EndRound());
        await Pair.RunTicksSync(10);
        Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.PostRound));
    }
}
