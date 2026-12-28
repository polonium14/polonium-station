using System.Collections.Generic;
using Content.IntegrationTests.Fixtures;
using Content.Server.NodeContainer.EntitySystems;
using Content.Server.NodeContainer.Nodes;
using Content.Shared._Polonium.Atmos.GasFilter;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Atmos.Piping.Trinary.Components;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Polonium.Atmos;

[TestFixture]
[TestOf(typeof(GasFilterOverflowMode))]
public sealed class GasFilterOverflowTest : GameTest
{
    private const float Tolerance = 0.01f;

    private Entity<GasFilterComponent> _filter;
    private PipeNode _sideNode = default!;
    private GasMixture _inlet = default!;
    private GasMixture _side = default!;
    private GasMixture _outlet = default!;

    /// <summary>
    /// The filtered gas must not leak into the outlet when the side output has no room for it.
    /// </summary>
    [Test]
    [TestCase(GasFilterOverflowMode.PassOthers, 50f)]
    [TestCase(GasFilterOverflowMode.StopAll, 0f)]
    public async Task FullSideOutput(GasFilterOverflowMode mode, float passedOxygen)
    {
        await SetupFilter(mode, Gas.Ammonia);

        await Pair.Server.WaitAssertion(() =>
        {
            _inlet.SetMoles(Gas.Ammonia, 50f);
            _inlet.SetMoles(Gas.Oxygen, 50f);
            Fill(_side, Gas.Ammonia);

            UpdateFilter();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(_outlet.GetMoles(Gas.Ammonia), Is.Zero);
                Assert.That(_inlet.GetMoles(Gas.Ammonia), Is.EqualTo(50f).Within(Tolerance));
                Assert.That(_outlet.GetMoles(Gas.Oxygen), Is.EqualTo(passedOxygen).Within(Tolerance));
            }
        });
    }

    [Test]
    [TestCase(GasFilterOverflowMode.PassOthers, 50f)]
    [TestCase(GasFilterOverflowMode.StopAll, 0f)]
    public async Task FullOutlet(GasFilterOverflowMode mode, float filteredAmmonia)
    {
        await SetupFilter(mode, Gas.Ammonia);

        await Pair.Server.WaitAssertion(() =>
        {
            _inlet.SetMoles(Gas.Ammonia, 50f);
            _inlet.SetMoles(Gas.Oxygen, 50f);
            Fill(_outlet, Gas.Oxygen);

            UpdateFilter();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(_inlet.GetMoles(Gas.Oxygen), Is.EqualTo(50f).Within(Tolerance));
                Assert.That(_side.GetMoles(Gas.Ammonia), Is.EqualTo(filteredAmmonia).Within(Tolerance));
            }
        });
    }

    /// <summary>
    /// A full outlet does not matter when there is nothing to send there.
    /// </summary>
    [Test]
    public async Task StopAllIgnoresOutputThatIsNotNeeded()
    {
        await SetupFilter(GasFilterOverflowMode.StopAll, Gas.Ammonia);

        await Pair.Server.WaitAssertion(() =>
        {
            _inlet.SetMoles(Gas.Ammonia, 50f);
            Fill(_outlet, Gas.Oxygen);

            UpdateFilter();

            Assert.That(_side.GetMoles(Gas.Ammonia), Is.EqualTo(50f).Within(Tolerance));
        });
    }

    /// <summary>
    /// Both outputs slow down together, so the inlet keeps its gas ratios.
    /// </summary>
    [Test]
    public async Task StopAllKeepsInletRatios()
    {
        await SetupFilter(GasFilterOverflowMode.StopAll, Gas.Ammonia);

        await Pair.Server.WaitAssertion(() =>
        {
            _inlet.SetMoles(Gas.Ammonia, 60f);
            _inlet.SetMoles(Gas.Oxygen, 30f);
            Fill(_side, Gas.Ammonia, 0.9f);

            UpdateFilter();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(_outlet.GetMoles(Gas.Oxygen), Is.GreaterThan(0f));
                Assert.That(_inlet.GetMoles(Gas.Oxygen), Is.GreaterThan(0f));
                Assert.That(_inlet.GetMoles(Gas.Ammonia),
                    Is.EqualTo(2f * _inlet.GetMoles(Gas.Oxygen)).Within(Tolerance));
            }
        });
    }

    [Test]
    [TestCase(GasFilterOverflowMode.PassOthers)]
    [TestCase(GasFilterOverflowMode.StopAll)]
    public async Task JoinedOutputsRespectMaxPressure(GasFilterOverflowMode mode)
    {
        await SetupFilter(mode, Gas.Ammonia);

        await Pair.Server.WaitAssertion(() =>
        {
            _sideNode.Air = _outlet;
            _inlet.SetMoles(Gas.Ammonia, 100f);
            _inlet.SetMoles(Gas.Oxygen, 100f);
            Fill(_outlet, Gas.Nitrogen, 0.9f);

            var ev = new AtmosDeviceUpdateEvent(1f, null, null);
            Pair.Server.EntMan.EventBus.RaiseLocalEvent(_filter.Owner, ref ev);

            Assert.That(_outlet.Pressure, Is.EqualTo(Atmospherics.MaxOutputPressure).Within(1f));
        });
    }

    [Test]
    public async Task SeveralGasesShareTheRemainingRoom()
    {
        await SetupFilter(GasFilterOverflowMode.PassOthers, Gas.Ammonia, Gas.CarbonDioxide);

        await Pair.Server.WaitAssertion(() =>
        {
            _inlet.SetMoles(Gas.Ammonia, 60f);
            _inlet.SetMoles(Gas.CarbonDioxide, 30f);
            Fill(_side, Gas.Nitrogen, 0.9f);

            UpdateFilter();

            using (Assert.EnterMultipleScope())
            {
                Assert.That(_outlet.TotalMoles, Is.Zero);
                Assert.That(_inlet.TotalMoles, Is.GreaterThan(0f));
                Assert.That(_side.GetMoles(Gas.CarbonDioxide), Is.GreaterThan(0f));
                Assert.That(_side.GetMoles(Gas.Ammonia),
                    Is.EqualTo(2f * _side.GetMoles(Gas.CarbonDioxide)).Within(Tolerance));
            }
        });
    }

    private async Task SetupFilter(GasFilterOverflowMode mode, params Gas[] gases)
    {
        var map = await Pair.CreateTestMap();
        var entMan = Pair.Server.EntMan;

        await Pair.Server.WaitPost(() =>
        {
            var uid = entMan.SpawnAtPosition("GasFilter", map.GridCoords);
            _filter = (uid, entMan.GetComponent<GasFilterComponent>(uid));
            _filter.Comp.Enabled = true;
            _filter.Comp.OverflowMode = mode;
            _filter.Comp.FilterGases = new HashSet<Gas>(gases);
        });

        await Pair.RunTicksSync(5);

        await Pair.Server.WaitAssertion(() =>
        {
            Assert.That(entMan.System<NodeContainerSystem>().TryGetNodes(
                _filter.Owner,
                _filter.Comp.Inlet,
                _filter.Comp.Filter,
                _filter.Comp.Outlet,
                out PipeNode inlet,
                out PipeNode side,
                out PipeNode outlet));

            _sideNode = side;
            _inlet = inlet.Air;
            _side = side.Air;
            _outlet = outlet.Air;
            Assert.That(_inlet.Immutable || _side.Immutable || _outlet.Immutable, Is.False);
        });
    }

    private static void Fill(GasMixture mixture, Gas gas, float fraction = 1f)
    {
        mixture.SetMoles(gas,
            fraction * Atmospherics.MaxOutputPressure * mixture.Volume / (Atmospherics.R * mixture.Temperature));
    }

    private void UpdateFilter()
    {
        var before = _inlet.TotalMoles + _side.TotalMoles + _outlet.TotalMoles;

        var ev = new AtmosDeviceUpdateEvent(1f, null, null);
        Pair.Server.EntMan.EventBus.RaiseLocalEvent(_filter.Owner, ref ev);

        Assert.That(_inlet.TotalMoles + _side.TotalMoles + _outlet.TotalMoles, Is.EqualTo(before).Within(Tolerance));
    }
}
