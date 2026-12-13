using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Shared._Polonium.SlotMachine;
using Content.Shared.EntityTable;
using Content.Shared.Stacks;
using NUnit.Framework;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.SlotMachine;

[TestFixture]
[TestOf(typeof(SlotMachineSystem))]
public sealed class SlotMachinePayoutTest : GameTest
{
    private static readonly EntProtoId Big = "SlotMachine";
    private static readonly EntProtoId Small = "SlotMachineSmall";

    /// <summary>
    /// The little one-armed bandit scales every prize with its spin cost, so both pay back the same share.
    /// </summary>
    private const double SameShareTolerance = 0.01;

    /// <summary>
    /// Every slot machine pays back less than a spin costs on average, so gambling takes money out of the round,
    /// and the little one-armed bandit pays back the same share as the big one.
    /// </summary>
    [Test]
    public async Task MachinesKeepPartOfEverySpin()
    {
        var server = Pair.Server;
        var protoMan = server.ProtoMan;
        var compFact = server.ResolveDependency<IComponentFactory>();

        await server.WaitAssertion(() =>
        {
            var entityTable = server.EntMan.System<EntityTableSystem>();

            double PayoutShare(EntityPrototype machine)
            {
                Assert.That(machine.TryComp<SlotMachineComponent>(out var slots, compFact), $"{machine.ID} is no slot machine.");

                var prizes = slots!.Prizes.Select(id => protoMan.Index(id)).ToList();
                var totalWeight = prizes.Sum(p => p.Weight);
                var payout = 0.0;
                foreach (var prize in prizes)
                {
                    var value = entityTable.AverageSpawns(prize.PrizeTable)
                        .Sum(spawn => spawn.Item2 * CashValue(protoMan.Index(spawn.spawn), compFact));
                    payout += prize.Weight / totalWeight * value;
                }

                return payout / slots.SpinCost;
            }

            var machines = protoMan.EnumeratePrototypes<EntityPrototype>()
                .Where(p => !p.Abstract && p.HasComp<SlotMachineComponent>(compFact))
                .ToList();

            Assert.Multiple(() =>
            {
                foreach (var machine in machines)
                {
                    Assert.That(PayoutShare(machine), Is.LessThan(1), $"{machine.ID} pays back more than a spin costs.");
                }

                Assert.That(PayoutShare(protoMan.Index(Small)), Is.EqualTo(PayoutShare(protoMan.Index(Big))).Within(SameShareTolerance));
            });
        });
    }

    private static int CashValue(EntityPrototype prize, IComponentFactory compFact)
    {
        return prize.TryComp<StackComponent>(out var stack, compFact) ? stack.Count : 0;
    }
}
