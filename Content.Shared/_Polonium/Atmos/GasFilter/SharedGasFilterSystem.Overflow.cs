using Content.Shared._Polonium.Atmos.GasFilter;
using Content.Shared.Atmos.Piping.Trinary.Components;
using Content.Shared.Database;

namespace Content.Shared.Atmos.Piping.Trinary.EntitySystems;

public abstract partial class SharedGasFilterSystem
{
    [SubscribeLocalEvent]
    private void OnChangeOverflowModeMessage(Entity<GasFilterComponent> ent, ref GasFilterChangeOverflowModeMessage args)
    {
        if (!Enum.IsDefined(args.Mode))
        {
            Log.Warning($"{ToPrettyString(ent.Owner)} received an invalid overflow mode: {args.Mode}");
            return;
        }

        if (ent.Comp.OverflowMode == args.Mode)
            return;

        ent.Comp.OverflowMode = args.Mode;
        _adminLogger.Add(LogType.AtmosFilterChanged, LogImpact.Medium,
            $"{ToPrettyString(args.Actor):player} set the overflow mode on {ToPrettyString(ent.Owner):device} to {args.Mode}");

        DirtyField(ent.Owner, ent.Comp, nameof(GasFilterComponent.OverflowMode));
        UpdateUi(ent);
    }
}
