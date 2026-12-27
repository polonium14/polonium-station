// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.EntityEffects;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.BloodCult;

/// <summary>
/// Takes a blood cultist back from Nar'Sie as long as the reagent works.
/// </summary>
public sealed partial class BloodCultDeconvert : EntityEffectBase<BloodCultDeconvert>
{
    public override string EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
    {
        return Loc.GetString("entity-effect-guidebook-blood-cult-deconvert", ("chance", Probability));
    }
}
