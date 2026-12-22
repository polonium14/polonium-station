using Content.Shared.EntityEffects;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Forensics;

/// <summary>
/// Changes the fingerprints of whoever drank the reagent: to those of the person whose blood was drunk with it, or to
/// random ones. The server system does the work.
/// </summary>
/// <inheritdoc cref="EntityEffect"/>
public sealed partial class RewriteFingerprints : EntityEffectBase<RewriteFingerprints>
{
    public override string EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
    {
        return Loc.GetString("entity-effect-guidebook-rewrite-fingerprints", ("chance", Probability));
    }
}
