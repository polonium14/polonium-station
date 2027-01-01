#nullable enable
#pragma warning disable RA0002
using Content.Shared._Polonium.Replicator;
using Content.Shared._Polonium.Replicator.Components;
using Content.Shared.Silicons.Laws.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Replicator;

[TestOf(typeof(ReplicatorModulesComponent))]
public sealed class ReplicatorModuleTest : ReplicatorTestBase
{
    private static readonly Vector2i Site = new(10, 10);
    private static readonly Vector2i Side = Site + new Vector2i(1, 0);
    private static readonly ProtoId<ReplicatorModulePrototype> Emitter = "Emitter";

    [Test]
    public async Task ChamberRebuildsAndGrows()
    {
        await Setup();
        EntityUid chamber = default;
        EntityUid replicator = default;
        ReplicatorModulesComponent modules = default!;

        void Ask(BoundUserInterfaceMessage message)
        {
            message.Actor = replicator;
            SEntMan.EventBus.RaiseLocalEvent(chamber, (object) message, true);
        }

        async Task Wait()
        {
            await RunSeconds((float) SComp<ReplicatorEvolutionChamberComponent>(chamber).InstallTime.TotalSeconds + 1);
        }

        await Server.WaitPost(() =>
        {
            replicator = Replicator(Site);
            chamber = Spawn("ReplicatorEvolutionChamber", Side);
            modules = SComp<ReplicatorModulesComponent>(replicator);
            Ask(new ReplicatorEvolutionGrowMessage(Emitter));
        });
        await Wait();
        await Server.WaitAssertion(() =>
        {
            Assert.That(modules.Stages, Is.Empty, "It has no class to grow a branch of");
            Ask(new ReplicatorEvolutionSpecializeMessage("Fighter"));
        });
        await Wait();
        await Server.WaitAssertion(() =>
        {
            Assert.That(modules.Class?.Id, Is.EqualTo("Fighter"));
            Ask(new ReplicatorEvolutionSpecializeMessage("Scout"));
        });
        await Wait();
        await Server.WaitAssertion(() =>
        {
            Assert.That(modules.Class?.Id, Is.EqualTo("Fighter"), "The choice is final");
            Ask(new ReplicatorEvolutionGrowMessage(Emitter));
        });
        await Wait();
        await Server.WaitAssertion(() =>
        {
            Assert.That(modules.Stages, Is.Empty, "The nest has nothing to pay with");
            Stock = 10000;
            Ask(new ReplicatorEvolutionGrowMessage("Cloak"));
        });
        await Wait();

        var stages = SProtoMan.Index(Emitter).Stages;
        await Server.WaitAssertion(() =>
        {
            Assert.That(modules.Stages, Is.Empty, "Fighters have no cloak");
            Ask(new ReplicatorEvolutionGrowMessage(Emitter));
        });
        await Wait();
        await Server.WaitAssertion(() =>
        {
            Assert.That(modules.Stages[Emitter], Is.EqualTo(1));
            Assert.That(Stock, Is.EqualTo(10000 - stages[0].Cost));
            Ask(new ReplicatorEvolutionGrowMessage(Emitter));
        });
        await Wait();
        await Server.WaitAssertion(() =>
        {
            Assert.That(modules.Stages[Emitter], Is.EqualTo(1), "The nest is too small");
            NestComp.CurrentLevel = 3;
            modules.MaxStages = 1;
            Ask(new ReplicatorEvolutionGrowMessage(Emitter));
        });
        await Wait();
        await Server.WaitAssertion(() =>
        {
            Assert.That(modules.Stages[Emitter], Is.EqualTo(1), "The shell is full");
            modules.MaxStages = 5;
            Ask(new ReplicatorEvolutionGrowMessage(Emitter));
        });
        await Wait();
        await Server.WaitAssertion(() =>
        {
            Assert.That(modules.Stages[Emitter], Is.EqualTo(2));
            Assert.That(Stock, Is.EqualTo(10000 - stages[0].Cost - stages[1].Cost));
            var state = (ReplicatorEvolutionState) SComp<UserInterfaceComponent>(chamber).States[ReplicatorEvolutionUiKey.Key];
            Assert.That((state.Budget, state.NestLevel), Is.EqualTo((Stock, NestComp.CurrentLevel)));
        });
    }

    [Test]
    public async Task ChamberWindowUpdatesNextToOtherWindows()
    {
        await Setup();
        EntityUid replicator = default;
        EntityUid chamber = default;
        await Server.WaitPost(() =>
        {
            replicator = Replicator(Site);
            chamber = Spawn("ReplicatorEvolutionChamber", Side);
            GiveMind(replicator, "replicator", ServerSession);
        });
        await RunTicksSync(10);
        await Server.WaitAssertion(() =>
        {
            var ui = SEntMan.System<SharedUserInterfaceSystem>();
            Assert.That(ui.TryOpenUi(replicator, SiliconLawsUiKey.Key, replicator), Is.True);
            Assert.That(ui.TryOpenUi(chamber, ReplicatorEvolutionUiKey.Key, replicator), Is.True);
        });
        await RunTicksSync(10);
        await Client.WaitAssertion(() =>
        {
            var ui = CEntMan.System<SharedUserInterfaceSystem>();
            Assert.That(ui.IsUiOpen(ToClientUid(replicator), SiliconLawsUiKey.Key), Is.True);
            Assert.That(ui.IsUiOpen(ToClientUid(chamber), ReplicatorEvolutionUiKey.Key), Is.True);
        });
        await Server.WaitPost(() =>
        {
            SEntMan.EventBus.RaiseLocalEvent(chamber, new ReplicatorEvolutionSpecializeMessage("Fighter") { Actor = replicator });
        });
        await RunSeconds((float) SComp<ReplicatorEvolutionChamberComponent>(chamber).InstallTime.TotalSeconds + 1);
        await Client.WaitAssertion(() =>
        {
            Assert.That(CComp<ReplicatorModulesComponent>(ToClientUid(replicator)).Class?.Id, Is.EqualTo("Fighter"));
            Assert.That(CEntMan.System<SharedUserInterfaceSystem>().IsUiOpen(ToClientUid(chamber), ReplicatorEvolutionUiKey.Key), Is.True);
        });
    }
}
