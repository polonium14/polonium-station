using Content.Shared._Shitmed.Body;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Body.Events;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Containers;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Medical;
using Content.Shared.Movement.Systems;
using Content.Shared.Silicons.Borgs.Components;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Aquarian;

/// <summary>
/// The parts of the aquarian body that the client predicts: what fits into the chassis, its speed and its dome
/// as the solution that syringes and medipens reach.
/// </summary>
public sealed partial class SharedAquarianSystem : EntitySystem
{
    [Dependency] private BodySystem _body = default!;
    [Dependency] private IPrototypeManager _prototype = default!;

    private static readonly ProtoId<SpeciesPrototype> Species = "Aquarian";
    private static readonly ProtoId<DamageGroupPrototype> Brute = "Brute";
    private static readonly ProtoId<DamageGroupPrototype> Burn = "Burn";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AquariumDomeComponent, ContainerGettingInsertedAttemptEvent>(OnDomeInsertAttempt);
        SubscribeLocalEvent<AquariumDomeComponent, MetabolismExclusionEvent>(OnMetabolismExclusion);
        SubscribeLocalEvent<AquariumDomeComponent, BodyRelayedEvent<TryVomitEvent>>(OnVomit, before: [typeof(VomitSystem)]);
        SubscribeLocalEvent<AquarianChassisComponent, ContainerIsInsertingAttemptEvent>(OnChassisInsertAttempt);
        SubscribeLocalEvent<AquarianChassisComponent, GetConnectedContainerEvent>(OnGetConnectedContainer);
        SubscribeLocalEvent<AquarianChassisComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
        SubscribeLocalEvent<AquarianChassisComponent, BeforeDamageChangedEvent>(OnBeforeDamageChanged);
    }

    /// <summary>
    /// The dome on the collar of this body, with a living or a dead fish inside.
    /// </summary>
    public Entity<AquariumDomeComponent>? GetDome(EntityUid body)
    {
        foreach (var organ in _body.EnumerateOrgans<AquariumDomeComponent>(body))
        {
            return (organ.Owner, organ.Comp2);
        }

        return null;
    }

    // A dome fits only on an aquarian chassis, and a bare fish neither there nor into a man-machine interface.
    private void OnDomeInsertAttempt(Entity<AquariumDomeComponent> ent, ref ContainerGettingInsertedAttemptEvent args)
    {
        var owner = args.Container.Owner;
        if (args.Container.ID == BodyComponent.ContainerID)
        {
            // The chassis of a disguised changeling is still a chassis.
            if (!ent.Comp.HasDome
                || !HasComp<AquarianChassisComponent>(owner)
                && TryComp<HumanoidProfileComponent>(owner, out var profile)
                && profile.Species != Species)
                args.Cancel();
        }
        else if (!ent.Comp.HasDome && HasComp<MMIComponent>(owner))
        {
            args.Cancel();
        }
    }

    private void OnChassisInsertAttempt(Entity<AquarianChassisComponent> ent, ref ContainerIsInsertingAttemptEvent args)
    {
        if (args.Container.ID == BodyComponent.ContainerID
            && HasComp<BrainComponent>(args.EntityUid)
            && !HasComp<AquariumDomeComponent>(args.EntityUid))
            args.Cancel();
    }

    // The fish breathes the water, it does not digest it.
    private void OnMetabolismExclusion(Entity<AquariumDomeComponent> ent, ref MetabolismExclusionEvent args)
    {
        args.Reagents.Add(new ReagentId(ent.Comp.WaterReagent, null));
    }

    // The dome doubles as the stomach, and being sick must not throw all the water out.
    private void OnVomit(Entity<AquariumDomeComponent> ent, ref BodyRelayedEvent<TryVomitEvent> args)
    {
        args.Args = args.Args with { Handled = true };
    }

    private void OnGetConnectedContainer(Entity<AquarianChassisComponent> ent, ref GetConnectedContainerEvent args)
    {
        args.ContainerEntity ??= GetDome(ent)?.Owner;
    }

    private void OnRefreshSpeed(Entity<AquarianChassisComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        args.ModifySpeed(ent.Comp.WaterSpeed, ent.Comp.WaterSpeed);
    }

    // Medicine in the water helps the fish, not the metal. Dents and burnt wires need tools, and those work on the limbs:
    // the bridge between the limbs and the body then marks the body while it passes the repair on.
    private void OnBeforeDamageChanged(Entity<AquarianChassisComponent> ent, ref BeforeDamageChangedEvent args)
    {
        if (HasComp<SkipDamageBridgeComponent>(ent) || !IsRepair(args.Damage))
            return;

        args.Cancelled = true;
    }

    /// <summary>
    /// Whether this only heals, and heals something that belongs to the chassis.
    /// </summary>
    private bool IsRepair(DamageSpecifier damage)
    {
        var metal = false;
        foreach (var (type, amount) in damage.DamageDict)
        {
            if (amount > FixedPoint2.Zero)
                return false;

            metal |= amount < FixedPoint2.Zero
                     && (_prototype.Index(Brute).DamageTypes.Contains(type) || _prototype.Index(Burn).DamageTypes.Contains(type));
        }

        return metal;
    }
}
