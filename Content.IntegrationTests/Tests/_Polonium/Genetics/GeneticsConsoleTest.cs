#nullable enable
#pragma warning disable RA0002
using Content.IntegrationTests.Fixtures;
using Content.Server.Medical;
using Content.Server.Power.Components;
using Content.Shared.DeviceLinking.Systems;
using Content.Shared._Polonium.Genetics.Console;
using Content.Shared._Polonium.Genetics.Mutations;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Polonium.Genetics;

[TestOf(typeof(SharedGeneticsConsoleSystem))]
public sealed class GeneticsConsoleTest : GameTest
{
    /// <summary>
    /// Somebody inside of the linked medical scanner gets scanned and one of the dormant mutations is sequenced.
    /// </summary>
    [Test]
    public async Task ScansAndSequences()
    {
        var map = await Pair.CreateTestMap();
        var mutations = SEntMan.System<MutationSystem>();
        EntityUid user = default, subject = default, console = default;

        await Server.WaitPost(() =>
        {
            user = SSpawnAtPosition("MobHuman", map.GridCoords);
            subject = SSpawnAtPosition("MobHuman", map.GridCoords);
            console = SSpawnAtPosition("ComputerGeneticsConsole", map.GridCoords);
            var scanner = SSpawnAtPosition("MedicalScanner", map.GridCoords);
            SComp<ApcPowerReceiverComponent>(console).NeedsPower = false;
            SEntMan.System<DeviceLinkSystem>().LinkDefaults(user, console, scanner);
            SEntMan.System<MedicalScannerSystem>().InsertBody(scanner, subject, null);
        });
        await RunTicksSync(5);

        await Server.WaitPost(() => Send(new GeneticsConsoleScanMessage()));
        await Pair.RunSeconds(8);

        string id = string.Empty;
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.System<ScannedGenomeSystem>().IsScanned(subject), "the mob in the scanner was not scanned");
            var sequence = SComp<ScannedGenomeComponent>(subject).Sequences[0];
            id = sequence.Mutation;
            sequence.Bases = mutations.GetRoundData(id)!.Bases;
            Send(new GeneticsConsoleSequenceMessage(0));
        });
        await Pair.RunSeconds(8);

        await Server.WaitAssertion(() =>
        {
            Assert.That(mutations.GetRoundData(id)!.Discovered, $"{id} was not discovered");
            Assert.That(mutations.HasMutation(subject, id), $"{id} was not activated");
        });

        void Send(BoundUserInterfaceMessage message)
        {
            message.Actor = user;
            message.UiKey = GeneticsConsoleUiKey.Key;
            message.Entity = SEntMan.GetNetEntity(console);
            SEntMan.EventBus.RaiseLocalEvent(console, (object) message, true);
        }
    }
}
