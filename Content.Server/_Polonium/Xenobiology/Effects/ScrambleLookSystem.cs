using Content.Shared._Polonium.Xenobiology.Effects;
using Content.Shared.Body;
using Content.Shared.EntityEffects;
using Content.Shared.Humanoid;
using Content.Shared.Preferences;

namespace Content.Server._Polonium.Xenobiology.Effects;

public sealed partial class ScrambleLookSystem : EntityEffectSystem<HumanoidProfileComponent, ScrambleLook>
{
    [Dependency] private HumanoidProfileSystem _humanoid = default!;
    [Dependency] private SharedVisualBodySystem _visualBody = default!;

    protected override void Effect(Entity<HumanoidProfileComponent> entity, ref EntityEffectEvent<ScrambleLook> args)
    {
        var profile = HumanoidCharacterProfile.RandomWithSpecies(entity.Comp.Species);
        _visualBody.ApplyProfileTo(entity.Owner, profile);
        _humanoid.ApplyProfileTo(entity.AsNullable(), profile);
    }
}
