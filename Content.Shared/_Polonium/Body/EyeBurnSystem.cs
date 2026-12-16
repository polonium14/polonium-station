using Content.Shared._Shitmed.Medical.Surgery.Traumas.Components;
using Content.Shared.Body;
using Content.Shared.CCVar;
using Content.Shared.EntityEffects;
using Robust.Shared.Configuration;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Shared._Polonium.Body;

/// <summary>
/// Raised on someone whose eyes a bright arc burns, such as a welder used without a mask.
/// Handled when the body's eye organ takes the damage, so the old eye damage counter is left alone.
/// </summary>
/// <param name="Strength">How much of the burn got through, from 0 to 1: partial protection lowers it.</param>
[ByRefEvent]
public record struct EyesBurnedEvent(float Strength, bool Handled = false);

/// <summary>
/// A welder's arc burns the eye organ: a random share of its maximum integrity per use. Blurry sight then
/// follows the organ's integrity, and only organ-healing medicine like oculine or a transplant fixes it.
/// </summary>
public sealed partial class EyeBurnSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedEntityEffectsSystem _effects = default!;

    private static readonly ProtoId<OrganCategoryPrototype> Eyes = "Eyes";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BodyComponent, EyesBurnedEvent>(OnEyesBurned);
    }

    private void OnEyesBurned(Entity<BodyComponent> ent, ref EyesBurnedEvent args)
    {
        if (args.Handled || GetEyes(ent) is not { } eyes)
            return;

        // Handled on the client too, so it doesn't predict the old eye damage.
        args.Handled = true;

        // The organ damage is random and done on the server.
        if (_net.IsClient)
            return;

        var share = _random.NextFloat(_cfg.GetCVar(CCVars.OrgansWeldingEyeDamageMin), _cfg.GetCVar(CCVars.OrgansWeldingEyeDamageMax));
        _effects.TryApplyEffect(ent, new DamageOrgans
        {
            Categories = [Eyes],
            Amount = eyes.IntegrityCap * share * args.Strength,
        });
    }

    private OrganIntegrityComponent? GetEyes(Entity<BodyComponent> body)
    {
        if (body.Comp.Organs is not { } organs)
            return null;

        foreach (var organ in organs.ContainedEntities)
        {
            if (CompOrNull<OrganComponent>(organ)?.Category == Eyes
                && !HasComp<DeadOrganComponent>(organ)
                && TryComp<OrganIntegrityComponent>(organ, out var integrity))
                return integrity;
        }

        return null;
    }
}
