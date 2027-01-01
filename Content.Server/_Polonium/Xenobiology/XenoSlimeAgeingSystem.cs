using Content.Server.Ghost.Roles.Components;
using Content.Shared._Polonium.Xenobiology;
using Content.Shared.Administration.Logs;
using Content.Shared.Body;
using Content.Shared.Database;
using Content.Shared.Humanoid;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.Preferences;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Xenobiology;

/// <summary>
/// The later stages of a slime's life: old, elder and slime person.
/// </summary>
public sealed partial class XenoSlimeAgeingSystem : EntitySystem
{
    [Dependency] private HumanoidProfileSystem _humanoid = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private MobThresholdSystem _threshold = default!;
    [Dependency] private SatiationSystem _satiation = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedVisualBodySystem _visualBody = default!;
    [Dependency] private XenoSlimeSystem _slime = default!;

    /// <summary>
    /// Gives a slime that is ready to split the chance to do something else.
    /// </summary>
    /// <param name="hasRoom">Whether the slime could split.</param>
    /// <returns>Whether the slime is not going to split now.</returns>
    public bool TryAge(Entity<XenoSlimeComponent> ent, bool hasRoom)
    {
        if (!TryComp<XenoSlimeAgeingComponent>(ent, out var ageing))
            return false;

        if (ent.Comp.Stage == XenoSlimeStage.Elder)
            return TryBecomePerson((ent, ent.Comp, ageing));

        if (!hasRoom || !_random.Prob(ageing.Chance))
            return false;

        return TryGrowOlder((ent, ent.Comp, ageing));
    }

    /// <summary>
    /// Moves an adult or an old slime on to the next stage.
    /// </summary>
    public bool TryGrowOlder(Entity<XenoSlimeComponent, XenoSlimeAgeingComponent> ent)
    {
        var next = ent.Comp1.Stage switch
        {
            XenoSlimeStage.Adult => XenoSlimeStage.Old,
            XenoSlimeStage.Old => XenoSlimeStage.Elder,
            _ => XenoSlimeStage.Baby,
        };
        if (!ent.Comp2.Stages.TryGetValue(next, out var bonus))
            return false;

        if (TryComp<SatiationComponent>(ent, out var satiation))
            _satiation.ModifyValue((ent, satiation), SatiationSystem.Hunger, -ent.Comp2.HungerCost);

        ent.Comp1.Extracts += bonus.Extracts;
        ent.Comp1.BonusOffspring += bonus.Offspring;
        _threshold.SetMobStateThreshold(ent, bonus.Health, MobState.Dead);
        _slime.SetStage((ent, ent.Comp1), next);
        _popup.PopupEntity(Loc.GetString("xeno-slime-grows-older", ("slime", ent.Owner)), ent);
        return true;
    }

    private bool TryBecomePerson(Entity<XenoSlimeComponent, XenoSlimeAgeingComponent> ent)
    {
        if (HasComp<ActorComponent>(ent))
        {
            BecomePerson(ent);
            return true;
        }

        // Someone may still come back to this body, or it is already up for grabs for another reason.
        if (ent.Comp2.PersonDeclined
            || ent.Comp2.PersonRole.Count == 0
            || HasComp<GhostRoleComponent>(ent)
            || _mind.TryGetMind(ent, out _, out _))
        {
            return false;
        }

        ent.Comp2.PersonOfferEnds = _timing.CurTime + ent.Comp2.PersonOfferDuration;
        EntityManager.AddComponents(ent, ent.Comp2.PersonRole);
        _popup.PopupEntity(Loc.GetString("xeno-slime-elder-changes", ("slime", ent.Owner)), ent, PopupType.Medium);
        return true;
    }

    /// <summary>
    /// Watches over the ghost role of an elder.
    /// </summary>
    /// <param name="available">Whether the slime is alive and out in the open.</param>
    /// <returns>Whether the slime is waiting for a ghost and should not do anything else.</returns>
    public bool UpdateOffer(Entity<XenoSlimeComponent> ent, bool available)
    {
        if (!TryComp<XenoSlimeAgeingComponent>(ent, out var ageing) || ageing.PersonOfferEnds is not { } ends)
            return false;

        if (HasComp<ActorComponent>(ent))
        {
            ageing.PersonOfferEnds = null;
            if (!available)
                return false;

            BecomePerson((ent, ent.Comp, ageing));
            return true;
        }

        // Whoever has joined the raffle gets to see how it ends.
        if (available && (_timing.CurTime < ends || HasComp<GhostRoleRaffleComponent>(ent)))
            return true;

        ageing.PersonOfferEnds = null;
        ageing.PersonDeclined = available;
        EntityManager.RemoveComponents(ent, ageing.PersonRole);
        return false;
    }

    private void BecomePerson(Entity<XenoSlimeComponent, XenoSlimeAgeingComponent> ent)
    {
        // The slime can be sitting on its victim, so nothing but its place on the map matters.
        var person = Spawn(ent.Comp2.PersonPrototype, _transform.GetMapCoordinates(ent));
        if (TryComp<HumanoidProfileComponent>(person, out var humanoid))
        {
            var profile = HumanoidCharacterProfile.RandomWithSpecies(humanoid.Species);
            var color = _prototype.Index(ent.Comp1.Breed).Color;
            profile = profile.WithCharacterAppearance(profile.Appearance.WithSkinColor(color));
            _visualBody.ApplyProfileTo(person, profile);
            _humanoid.ApplyProfileTo(person, profile);
            _metaData.SetEntityName(person, profile.Name);
        }

        if (_mind.TryGetMind(ent, out var mindId, out var mind))
        {
            mind.CharacterName = Name(person);
            _mind.TransferTo(mindId, person, mind: mind);
        }

        _popup.PopupEntity(Loc.GetString("xeno-slime-becomes-person", ("slime", ent.Owner)), person, PopupType.Medium);
        _popup.PopupEntity(Loc.GetString("xeno-slime-person-greeting"), person, person, PopupType.Large);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(ent.Owner):entity} became the slime person {ToPrettyString(person):player}");
        QueueDel(ent);
    }
}
