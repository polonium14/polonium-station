using Content.Server.Atmos.EntitySystems;
using Content.Server.NodeContainer.EntitySystems;
using Content.Server.NodeContainer.Nodes;
using Content.Shared._Polonium.Atmos.GasFilter;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Atmos.Piping.Components;
using Content.Shared.Atmos.Piping.Trinary.Components;
using Content.Shared.Atmos.Piping.Trinary.EntitySystems;
using Content.Shared.Audio;
using JetBrains.Annotations;

namespace Content.Server.Atmos.Piping.Trinary.EntitySystems;

[UsedImplicitly]
public sealed partial class GasFilterSystem : SharedGasFilterSystem
{
    [Dependency] private AtmosphereSystem _atmosphereSystem = default!;
    [Dependency] private SharedAmbientSoundSystem _ambientSoundSystem = default!;
    [Dependency] private NodeContainerSystem _nodeContainer = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    [SubscribeLocalEvent]
    private void OnInit(Entity<GasFilterComponent> ent, ref ComponentInit args)
    {
        UpdateAppearance(ent);
    }

    [SubscribeLocalEvent]
    private void OnFilterUpdated(Entity<GasFilterComponent> ent, ref AtmosDeviceUpdateEvent args)
    {
        if (!ent.Comp.Enabled
            || !_nodeContainer.TryGetNodes(ent.Owner, ent.Comp.Inlet, ent.Comp.Filter, ent.Comp.Outlet, out PipeNode? inletNode, out PipeNode? filterNode, out PipeNode? outletNode)
            || (outletNode.Air.Pressure >= Atmospherics.MaxOutputPressure && filterNode.Air.Pressure >= Atmospherics.MaxOutputPressure)) // No need to transfer if targets are full.
        {
            _ambientSoundSystem.SetAmbience(ent.Owner, false);
            return;
        }

        // We multiply the transfer rate in L/s by the seconds passed since the last process to get the liters.
        var transferVol = ent.Comp.TransferRate * _atmosphereSystem.PumpSpeedup() * args.dt;

        if (transferVol <= 0)
        {
            _ambientSoundSystem.SetAmbience(ent.Owner, false);
            return;
        }

        var removed = inletNode.Air.RemoveVolume(transferVol);

        HashSet<Gas>? gasesToFilter = null;
        if (ent.Comp.FilterGases.Count > 0)
            gasesToFilter = ent.Comp.FilterGases;
        else if (ent.Comp.FilteredGas is { } filtered)
            gasesToFilter = new HashSet<Gas> { filtered };

        // Polonium start: gas that does not fit goes back to the inlet, the filtered gas never reaches the outlet
        var combinedRatio = GetOutputRatio(removed, outletNode.Air);
        var filteredGas = new GasMixture { Temperature = removed.Temperature };
        if (gasesToFilter != null)
        {
            foreach (var gas in gasesToFilter)
            {
                filteredGas.SetMoles(gas, removed.GetMoles(gas));
                removed.SetMoles(gas, 0f);
            }
        }

        var filterRatio = GetOutputRatio(filteredGas, filterNode.Air);
        var outletRatio = GetOutputRatio(removed, outletNode.Air);

        // Joined outputs fill the same room.
        if (ReferenceEquals(filterNode.Air, outletNode.Air))
            filterRatio = outletRatio = combinedRatio;
        else if (ent.Comp.OverflowMode == GasFilterOverflowMode.StopAll)
            filterRatio = outletRatio = Math.Min(filterRatio, outletRatio);

        var filteredOut = filteredGas.RemoveRatio(filterRatio);
        _atmosphereSystem.Merge(filterNode.Air, filteredOut);
        _atmosphereSystem.Merge(outletNode.Air, removed.RemoveRatio(outletRatio));
        _atmosphereSystem.Merge(inletNode.Air, filteredGas);
        _atmosphereSystem.Merge(inletNode.Air, removed);

        if (gasesToFilter != null)
            _ambientSoundSystem.SetAmbience(ent.Owner, filteredOut.TotalMoles > 0f);
    }

    /// <summary>
    /// Fraction of the gas that fits into the output without exceeding max pressure.
    /// </summary>
    private static float GetOutputRatio(GasMixture gas, GasMixture output)
    {
        // An empty part must not hold back the other one.
        if (gas.TotalMoles <= 0f)
            return 1f;

        if (output.Pressure >= Atmospherics.MaxOutputPressure)
            return 0f;

        return Math.Min(1f, AtmosphereSystem.FractionToMaxPressure(gas, output, Atmospherics.MaxOutputPressure));
    }
    // Polonium end

    [SubscribeLocalEvent]
    private void OnFilterLeaveAtmosphere(Entity<GasFilterComponent> ent, ref AtmosDeviceDisabledEvent args)
    {
        ent.Comp.Enabled = false;

        DirtyField(ent.Owner, ent.Comp, nameof(GasFilterComponent.Enabled));
        UpdateAppearance(ent);
        _ambientSoundSystem.SetAmbience(ent.Owner, false);
        _ui.CloseUi(ent.Owner, GasFilterUiKey.Key);
    }

    /// <summary>
    /// Returns the gas mixture for the gas analyzer
    /// </summary>
    [SubscribeLocalEvent]
    private void OnFilterAnalyzed(Entity<GasFilterComponent> ent, ref GasAnalyzerScanEvent args)
    {
        args.GasMixtures ??= new List<(string, GasMixture?)>();

        // multiply by volume fraction to make sure to send only the gas inside the analyzed pipe element, not the whole pipe system
        if (_nodeContainer.TryGetNode(ent.Owner, ent.Comp.Inlet, out PipeNode? inlet) && inlet.Air.Volume != 0f)
        {
            var inletAirLocal = inlet.Air.Clone();
            inletAirLocal.Multiply(inlet.Volume / inlet.Air.Volume);
            inletAirLocal.Volume = inlet.Volume;
            args.GasMixtures.Add((Loc.GetString("gas-analyzer-window-text-inlet"), inletAirLocal));
        }
        if (_nodeContainer.TryGetNode(ent.Owner, ent.Comp.Filter, out PipeNode? filterNode) && filterNode.Air.Volume != 0f)
        {
            var filterNodeAirLocal = filterNode.Air.Clone();
            filterNodeAirLocal.Multiply(filterNode.Volume / filterNode.Air.Volume);
            filterNodeAirLocal.Volume = filterNode.Volume;
            args.GasMixtures.Add((Loc.GetString("gas-analyzer-window-text-filter"), filterNodeAirLocal));
        }
        if (_nodeContainer.TryGetNode(ent.Owner, ent.Comp.Outlet, out PipeNode? outlet) && outlet.Air.Volume != 0f)
        {
            var outletAirLocal = outlet.Air.Clone();
            outletAirLocal.Multiply(outlet.Volume / outlet.Air.Volume);
            outletAirLocal.Volume = outlet.Volume;
            args.GasMixtures.Add((Loc.GetString("gas-analyzer-window-text-outlet"), outletAirLocal));
        }

        args.DeviceFlipped = inlet != null && filterNode != null && inlet.CurrentPipeDirection.ToDirection() == filterNode.CurrentPipeDirection.ToDirection().GetClockwise90Degrees();
    }
}
