using Content.Shared.NPC.Components;
using Content.Shared.NPC.Systems;
using Content.Shared.StatusEffectNew;

namespace Content.Server._Polonium.Xenobiology.Effects;

public sealed partial class FactionStatusEffectSystem : EntitySystem
{
    [Dependency] private NpcFactionSystem _faction = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<FactionStatusEffectComponent, StatusEffectAppliedEvent>(OnApplied);
        SubscribeLocalEvent<FactionStatusEffectComponent, StatusEffectRemovedEvent>(OnRemoved);
    }

    private void OnApplied(Entity<FactionStatusEffectComponent> ent, ref StatusEffectAppliedEvent args)
    {
        if (!TryComp<NpcFactionMemberComponent>(args.Target, out var member))
            return;

        ent.Comp.Original = [.. member.Factions];
        _faction.ClearFactions((args.Target, member), false);
        _faction.AddFactions((args.Target, member), ent.Comp.Factions);
    }

    private void OnRemoved(Entity<FactionStatusEffectComponent> ent, ref StatusEffectRemovedEvent args)
    {
        if (TerminatingOrDeleted(args.Target) || !TryComp<NpcFactionMemberComponent>(args.Target, out var member))
            return;

        // Something else, like zombification, has changed the factions for good.
        if (!ent.Comp.Factions.IsSubsetOf(member.Factions))
            return;

        foreach (var faction in ent.Comp.Factions)
        {
            _faction.RemoveFaction((args.Target, member), faction, false);
        }

        _faction.AddFactions((args.Target, member), ent.Comp.Original);
    }
}
