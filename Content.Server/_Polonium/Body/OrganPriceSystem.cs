using Content.Server.Cargo.Components;
using Content.Shared.Body;
using Content.Shared.Cargo;
using Content.Shared.Humanoid;
using Content.Shared.Mind.Components;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Components;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Body;

/// <summary>
/// Prices organs that came out of a player's body. See <see cref="OrganPriceComponent"/>.
/// </summary>
public sealed partial class OrganPriceSystem : EntitySystem
{
    [Dependency] private IRobustRandom _random = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BodyComponent, MindAddedMessage>(OnMindAdded);
        SubscribeLocalEvent<OrganPriceComponent, PriceCalculationEvent>(OnPriceCalculation);
    }

    private void OnMindAdded(Entity<BodyComponent> ent, ref MindAddedMessage args)
    {
        // Crew species only: a ghost role in a monkey or a pet doesn't make its organs sell.
        if (ent.Comp.Organs is not { } organs || !HasComp<HumanoidProfileComponent>(ent) || HasComp<UnpricedOrgansComponent>(ent))
            return;

        var born = MetaData(ent).CreationTick;
        foreach (var organ in organs.ContainedEntities)
        {
            // Born in the same tick as the body: an organ put in later, e.g. a printed one, never earns a price.
            // ponytail: an organ printed in the very tick a player body spawns would pass; mark organs at the initial fill if that ever matters.
            if (!TryComp<OrganPriceComponent>(organ, out var price)
                || price.Harvested
                || MetaData(organ).CreationTick != born)
                continue;

            price.Harvested = true;
            if (price.MaxPrice is { } max)
                price.Price = Math.Round(_random.NextDouble(price.Price, max));
        }
    }

    private void OnPriceCalculation(Entity<OrganPriceComponent> ent, ref PriceCalculationEvent args)
    {
        // Organs still in a body are part of the mob's own price. Ones with a static price, like prostheses, keep just that.
        if (args.Handled
            || !ent.Comp.Harvested
            || HasComp<StaticPriceComponent>(ent)
            || CompOrNull<OrganComponent>(ent)?.Body != null)
            return;

        var price = ent.Comp.Price;
        if (TryComp<OrganIntegrityComponent>(ent, out var integrity) && integrity.IntegrityCap > 0)
            price *= Math.Clamp((integrity.OrganIntegrity / integrity.IntegrityCap).Double(), 0, 1);

        args.Price += Math.Round(price);
    }
}
