using Content.Server.Body.Components;

namespace Content.Server.Body.Systems;

public sealed partial class ThermalRegulatorSystem
{
    /// <summary>
    /// Multiplies how well a mob regulates its temperature. Multiply by the inverse to revert it.
    /// </summary>
    public void ScaleRegulation(Entity<ThermalRegulatorComponent?> ent, float shivering, float sweating, float metabolism, float regulation)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return;

        ent.Comp.ShiveringHeatRegulation *= shivering;
        ent.Comp.SweatHeatRegulation *= sweating;
        ent.Comp.MetabolismHeat *= metabolism;
        ent.Comp.ImplicitHeatRegulation *= regulation;
    }
}
