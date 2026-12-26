// SPDX-License-Identifier: AGPL-3.0-or-later
#nullable enable
#pragma warning disable RA0002
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Tests.Helpers;
using Content.Server._Polonium.BloodCult;
using Content.Server._Polonium.BloodCult.Components;
using Content.Server.GameTicking;
using Content.Server.Station.Systems;
using Content.Shared._Polonium.BloodCult;
using Content.Shared._Polonium.BloodCult.Components;
using Content.Shared._Polonium.BloodCult.Prototypes;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Bible.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Cuffs;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.DoAfter;
using Content.Shared.GameTicking;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.NPC.Systems;
using Content.Shared.Objectives.Systems;
using Content.Shared.Roles;
using Content.Shared.Station;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stunnable;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.BloodCult;

/// <summary>
/// The blood cult from the first cultist to the arrival of Nar'Sie.
/// </summary>
[TestOf(typeof(BloodCultRuleSystem))]
public sealed class BloodCultTest : PeopleTestBase
{
    private static readonly EntProtoId RuleId = "BloodCult";
    private static readonly EntProtoId Offering = "CultRuneOffering";
    private static readonly EntProtoId Rending = "CultRuneDimensionalRending";
    private static readonly EntProtoId Dagger = "BloodCultRitualDagger";
    private static readonly EntProtoId StunSpell = "ActionBloodCultStun";
    private static readonly EntProtoId ShacklesSpell = "ActionBloodCultShadowShackles";
    private static readonly EntProtoId ConcealSpell = "ActionBloodCultConceal";
    private static readonly ProtoId<DamageTypePrototype> Blunt = "Blunt";

    private EntityUid _rule;
    private EntityUid _first;
    private EntityUid _second;
    private EntityUid _third;
    private EntityUid _victim;
    private EntityUid _other;

    private BloodCultRuleSystem Rules => SEntMan.System<BloodCultRuleSystem>();
    private SharedBloodCultSystem Members => SEntMan.System<SharedBloodCultSystem>();
    private BloodCultRuneSystem Runes => SEntMan.System<BloodCultRuneSystem>();
    private BloodCultRuleComponent Cult => SComp<BloodCultRuleComponent>(_rule);
    private Entity<BloodCultRuleComponent> Rule => (_rule, Cult);

    /// <summary>
    /// Three people next to each other, with two more in the same row, and a cult with the first few of them in it.
    /// </summary>
    private async Task Setup(int cultists = 2, int limit = 5)
    {
        var sessions = await SetupRow(9, 5);
        await Server.WaitPost(() =>
        {
            Assert.That(SEntMan.System<ServerGameTicker>().StartGameRule(RuleId, out var rule), Is.True);
            _rule = rule!.Value;
            Cult.MinLimit = limit;
            Cult.MaxLimit = limit;
            Cult.Limit = 0;

            _first = Human(1, "First Cultist", sessions[0]);
            _second = Human(3, "Second Cultist", sessions[1]);
            _third = Human(2, "Third Cultist", sessions[2]);
            _victim = Human(2, "Victim Crewman", sessions[3]);
            _other = Human(6, "Other Crewman", sessions[4]);
            foreach (var cultist in new[] { _first, _second, _third }.Take(cultists))
            {
                Rules.AddCultist(cultist, Rule);
            }

            if (cultists < 3)
                MoveTo(_third, 7);
        });
        await RunTicksSync(5);
    }

    private void MakeStation()
    {
        SEntMan.System<ServerStationSystem>().InitializeNewStation(new StationConfig
        {
            StationPrototype = "StandardNanotrasenStation",
            StationComponentOverrides = new ComponentRegistry(),
        }, new[] { Grid });
    }

    private EntityUid MindOf(EntityUid person)
    {
        Assert.That(Minds.TryGetMind(person, out var mind, out _), Is.True);
        return mind;
    }

    private EntityUid Rune(EntProtoId id, float x = 2)
    {
        return Runes.SpawnRune(_first, Tile(x), SProtoMan.Index<BloodRunePrototype>(id), Rule);
    }

    private string? Invoke(EntityUid rune)
    {
        return Runes.TryInvoke((rune, SComp<CultRuneComponent>(rune)), _first);
    }

    /// <summary>
    /// Offers whoever lies on the second tile on a new rune.
    /// </summary>
    private string? Offer()
    {
        var rune = Rune(Offering);
        var problem = Invoke(rune);
        SEntMan.DeleteEntity(rune);
        return problem;
    }

    private void Kill(EntityUid person)
    {
        SEntMan.System<MobStateSystem>().ChangeMobState(person, MobState.Dead);
    }

    private bool IsCultist(EntityUid person)
    {
        return SEntMan.HasComponent<BloodCultistComponent>(person);
    }

    private bool HasStatus(EntityUid person, string effect)
    {
        return SEntMan.System<StatusEffectsSystem>().HasStatusEffect(person, effect);
    }

    private void Interact(EntityUid user, EntityUid used, EntityUid target)
    {
        var ev = new InteractUsingEvent(user, used, target, SComp<TransformComponent>(target).Coordinates);
        SEntMan.EventBus.RaiseLocalEvent(target, ev);
    }

    private void Send(EntityUid owner, BoundUserInterfaceMessage message, Enum key, EntityUid actor)
    {
        message.UiKey = key;
        message.Actor = actor;
        SEntMan.EventBus.RaiseLocalEvent(owner, (object) message);
    }

    private void SetRituals(EntityUid cultist, string? personal, string? shared = null)
    {
        var rituals = Cult.Personal[MindOf(cultist)];
        rituals.Clear();
        if (personal != null)
            rituals.Add(new CultRitualState(personal));

        Cult.Shared.Clear();
        if (shared != null)
            Cult.Shared.Add(new CultRitualState(shared));
    }

    #region Members

    [Test]
    public async Task ACultistGetsEverything()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var mind = MindOf(_first);
            var roles = SEntMan.System<SharedRoleSystem>();
            Assert.That(roles.MindHasRole<BloodCultistRoleComponent>(mind), Is.True);
            Assert.That(roles.MindIsAntagonist(mind), Is.True);
            Assert.That(SComp<MindComponent>(mind).Objectives, Has.Count.EqualTo(Cult.Objectives.Count));
            Assert.That(Cult.Personal[mind], Has.Count.EqualTo(Cult.PersonalRituals));
            Assert.That(Cult.Shared, Has.Count.EqualTo(Cult.SharedRituals));
            Assert.That(SEntMan.System<NpcFactionSystem>().IsMember(_first, Cult.Faction), Is.True);
            Assert.That(SEntMan.HasComponent<BloodCultMarksComponent>(_first), Is.False, "The eyes glow from the start");

            SEntMan.EnsureComponent<TestListenerComponent>(_second);
            SEntMan.EnsureComponent<TestListenerComponent>(_other);
            Say(_first, ":k chwała");
        });
        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            var listener = SEntMan.System<RadioListenerSystem>();
            Assert.That(listener.Count(_second), Is.EqualTo(1), "The cult can't hear its own channel");
            Assert.That(listener.Count(_other), Is.Zero, "The crew can hear the cult");
        });
    }

    [Test]
    public async Task ARemovedCultistKeepsNothing()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Cult.Eyes = true;
            Rules.AddCultist(_first, Rule);
            Assert.That(SEntMan.HasComponent<BloodCultMarksComponent>(_first), Is.True);
            var aura = SSpawnAtPosition("BloodRitesAura", Tile(1));
            Assert.That(SEntMan.System<SharedHandsSystem>().TryPickupAnyHand(_first, aura), Is.True);

            Rules.RemoveCultist(_first);
        });
        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            var mind = MindOf(_first);
            Assert.That(IsCultist(_first), Is.False);
            Assert.That(Members.IsMember(_first), Is.False);
            Assert.That(SEntMan.HasComponent<BloodCultMarksComponent>(_first), Is.False);
            Assert.That(SEntMan.HasComponent<BloodCultSpellsComponent>(_first), Is.False);
            Assert.That(SEntMan.System<SharedHandsSystem>().EnumerateHeld(_first), Is.Empty, "The aura is stuck in the hand");
            Assert.That(SEntMan.System<SharedRoleSystem>().MindHasRole<BloodCultistRoleComponent>(mind), Is.False);
            Assert.That(SComp<MindComponent>(mind).Objectives, Is.Empty);
            Assert.That(Cult.Personal, Does.Not.ContainKey(mind));
            Assert.That(SEntMan.System<NpcFactionSystem>().IsMember(_first, Cult.Faction), Is.False);
            Assert.That(SComp<ActionsComponent>(_first).Actions.Any(action => SEntMan.HasComponent<BloodCultSpellComponent>(action)), Is.False);
            Assert.That(IsCultist(_second), Is.True, "Everyone was freed");
        });
    }

    [Test]
    public async Task AMindshieldFreesACultist()
    {
        await Setup();
        await Server.WaitPost(() => Shield(_first));
        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(IsCultist(_first), Is.False);
            Assert.That(IsCultist(_second), Is.True);
        });
    }

    [Test]
    public async Task HolyWaterFreesACultist([Values] bool enough)
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var bloodstream = SEntMan.System<BloodstreamSystem>();
            Assert.That(bloodstream.TryAddToBloodstream(_first, new Solution("Holywater", enough ? 30 : 2)), Is.True);
        });
        await RunSeconds(4);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.TryGetComponent<BloodCultDeconversionComponent>(_first, out var comp), Is.True, "Holy water does nothing");
            Assert.That(comp!.Remaining, Is.LessThan(TimeSpan.FromSeconds(60)));
            if (enough)
                comp.Remaining = TimeSpan.FromSeconds(2);
        });
        await RunSeconds(enough ? 4 : 25);
        await Server.WaitAssertion(() =>
        {
            Assert.That(IsCultist(_first), Is.EqualTo(!enough));
            Assert.That(SEntMan.HasComponent<BloodCultDeconversionComponent>(_first), Is.False);
        });
    }

    #endregion

    #region Offering

    [Test]
    public async Task TwoCultistsConvertACrewman()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var damageable = SEntMan.System<DamageableSystem>();
            damageable.TryChangeDamage(_victim, new DamageSpecifier(SProtoMan.Index(Blunt), 40), true);
            var before = damageable.GetTotalDamage(_victim);

            MoveTo(_second, 6);
            Assert.That(Offer(), Is.Not.Null, "One cultist is enough");
            Assert.That(IsCultist(_victim), Is.False);

            MoveTo(_second, 3);
            Assert.That(Offer(), Is.Null);
            Assert.That(IsCultist(_victim), Is.True);
            Assert.That(damageable.GetTotalDamage(_victim), Is.LessThan(before), "The convert wasn't healed");
            Assert.That(SEntMan.System<SharedHandsSystem>().EnumerateHeld(_victim)
                .Any(held => SComp<MetaDataComponent>(held).EntityPrototype?.ID == Dagger.Id), Is.True, "The convert has no dagger");
            Assert.That(Rules.CountLiving(_rule), Is.EqualTo(3));
        });
    }

    [Test]
    public async Task SomeMindsCantBeConverted([Values("mindshield", "chaplain", "mindless")] string reason)
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            switch (reason)
            {
                case "mindshield":
                    Shield(_victim);
                    break;
                case "chaplain":
                    SEntMan.EnsureComponent<BibleUserComponent>(_victim);
                    break;
                default:
                    SEntMan.DeleteEntity(_victim);
                    _victim = SSpawnAtPosition("MobHuman", Tile(2));
                    break;
            }
        });
        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Offer(), Is.Not.Null);
            Assert.That(IsCultist(_victim), Is.False);
            Assert.That(SEntMan.System<MobStateSystem>().IsAlive(_victim), Is.True, "Two cultists sacrificed somebody alive");

            Rules.AddCultist(_third, Rule);
            MoveTo(_third, 3);
            Assert.That(Offer(), Is.Null, "Three cultists can't sacrifice");
            Assert.That(IsCultist(_victim), Is.False);
            Assert.That(SEntMan.System<MobStateSystem>().IsDead(_victim), Is.True);
            Assert.That(SEntMan.EntityExists(_victim), Is.True, "The body is gone, so nobody can bring them back");
            Assert.That(Cult.Sacrificed, Is.EqualTo(1));
            Assert.That(Offer(), Is.Not.Null, "The same body can be sacrificed twice");

            SEntMan.System<MobStateSystem>().ChangeMobState(_victim, MobState.Alive);
            Assert.That(Offer(), Is.Null, "Somebody revived can't be offered again");
        });
    }

    [Test]
    public async Task AFullCultTakesPrisoners()
    {
        await Setup(limit: 2);
        await Server.WaitAssertion(() =>
        {
            var cuffs = SEntMan.System<SharedCuffableSystem>();
            Assert.That(Rules.IsFull(Rule), Is.True);
            Assert.That(Offer(), Is.Null);
            Assert.That(IsCultist(_victim), Is.False, "The cult went over its limit");
            Assert.That(cuffs.IsCuffed(_victim), Is.True, "The prisoner isn't shackled");
            Assert.That(Cult.Prisoners, Is.EquivalentTo(new[] { _victim }));

            Assert.That(Offer(), Is.Null);
            Assert.That(cuffs.GetAllCuffs(_victim).Count(), Is.EqualTo(1), "The prisoner was shackled twice");

            // A dead cultist makes room for the prisoner
            Rules.AddCultist(_third, Rule);
            MoveTo(_third, 1);
            Kill(_second);
            Kill(_third);
            Assert.That(Rules.IsFull(Rule), Is.False);
            Rules.RemoveCultist(_third);
            Rules.AddMember(_third, Rule);
            SEntMan.System<MobStateSystem>().ChangeMobState(_third, MobState.Alive);
            Assert.That(Offer(), Is.Null);
            Assert.That(IsCultist(_victim), Is.True);
            Assert.That(cuffs.IsCuffed(_victim), Is.False);
            Assert.That(Cult.Prisoners, Is.Empty);
        });
    }

    [Test]
    public async Task TheLimitNeverGoesDown()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Cult.PlayersPerCultist = 1;
            Cult.MinLimit = 1;
            Cult.MaxLimit = 9;
            Cult.Limit = 0;
            var limit = Rules.RefreshLimit(Rule);
            Assert.That(limit, Is.GreaterThanOrEqualTo(5).And.LessThanOrEqualTo(9));

            Cult.PlayersPerCultist = 100;
            Assert.That(Rules.RefreshLimit(Rule), Is.EqualTo(limit));
        });
    }

    [Test]
    public async Task ASacrificedCrewmanBecomesASoulShardAndAConstruct()
    {
        await Setup(3);
        EntityUid shard = default;
        EntityUid shell = default;
        EntityUid mind = default;
        await Server.WaitAssertion(() =>
        {
            mind = MindOf(_victim);
            Kill(_victim);
            var souls = Cult.Souls;
            Assert.That(Offer(), Is.Null);
            Assert.That(Cult.Souls, Is.EqualTo(souls + 1));

            shard = SComp<MindComponent>(mind).OwnedEntity!.Value;
            Assert.That(SEntMan.HasComponent<SoulShardComponent>(shard), Is.True);
            Assert.That(Members.IsMember(shard), Is.True);

            shell = SSpawnAtPosition("ConstructShell", Tile(5));
            var empty = SSpawnAtPosition("SoulShard", Tile(5));
            var slots = SEntMan.System<ItemSlotsSystem>();
            Assert.That(slots.TryInsert(shell, SComp<ConstructShellComponent>(shell).Slot, empty, null), Is.False, "An empty shard fits");
            Assert.That(slots.TryInsert(shell, SComp<ConstructShellComponent>(shell).Slot, shard, null), Is.True);

            Send(shard, new BloodCultPickMessage("ConstructHarvester"), BloodCultUiKey.Pick, shard);
            Assert.That(SComp<MindComponent>(mind).OwnedEntity, Is.EqualTo(shard), "A shard can pick any entity");
            Send(shard, new BloodCultPickMessage("ConstructJuggernaut"), BloodCultUiKey.Pick, shard);
        });
        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            var construct = SComp<MindComponent>(mind).OwnedEntity!.Value;
            Assert.That(SComp<MetaDataComponent>(construct).EntityPrototype?.ID, Is.EqualTo("ConstructJuggernaut"));
            Assert.That(Members.IsMember(construct), Is.True);
            Assert.That(SEntMan.System<SharedRoleSystem>().MindHasRole<BloodCultConstructRoleComponent>(mind), Is.True);
            Assert.That(SEntMan.EntityExists(shell), Is.False);
            Assert.That(Rules.CountLiving(_rule), Is.EqualTo(3), "A construct takes a place in the cult");
        });
    }

    #endregion

    #region Rituals and power

    [Test]
    public async Task RitualsGivePower()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            SetRituals(_first, "BloodCultSilencing", "BloodCultBloodTribute");
            var rituals = Cult.Personal[MindOf(_first)];

            Rules.AddDeed(_first, CultDeed.Stunned, "a");
            Rules.AddDeed(_first, CultDeed.Stunned, "a");
            Assert.That(rituals.Single().Progress, Is.EqualTo(1), "The same person counts twice");
            Rules.AddDeed(_second, CultDeed.Stunned, "b");
            Assert.That(rituals.Single().Progress, Is.EqualTo(1), "Somebody else's deed counts");
            Assert.That(Cult.Power, Is.Zero);

            Rules.AddDeed(_first, CultDeed.Stunned, "b");
            Assert.That(Cult.Power, Is.EqualTo(4));
            Assert.That(rituals, Has.Count.EqualTo(1), "The finished ritual wasn't replaced");
            Assert.That(rituals.Single().Ritual.Id, Is.Not.EqualTo("BloodCultSilencing"));

            Rules.AddDeed(_first, CultDeed.CrewSacrificed);
            Rules.AddDeed(_second, CultDeed.CrewSacrificed);
            Assert.That(Cult.Power, Is.EqualTo(19));
            Assert.That(Cult.Shared.Single().Ritual.Id, Is.Not.EqualTo("BloodCultBloodTribute"));
        });
    }

    [Test]
    public async Task PowerChangesTheCult()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Assert.That(Runes.GetDrawProblem(_first, Rule, SProtoMan.Index<BloodRunePrototype>(Rending)), Is.Not.Null);
            Cult.MarksDelay = TimeSpan.FromSeconds(1);
            Rules.AddPower(Rule, Cult.EyesPower - 1, "test");
            Assert.That(Cult.EyesTime, Is.Null);
            Rules.AddPower(Rule, 1, "test");
            Assert.That(SEntMan.HasComponent<BloodCultMarksComponent>(_first), Is.False, "There was no warning");
        });
        await RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            var marks = SComp<BloodCultMarksComponent>(_first);
            Assert.That((marks.Eyes, marks.Halo), Is.EqualTo((true, false)));
            Rules.AddPower(Rule, 1000, "test");
            Assert.That(Cult.Power, Is.EqualTo(Cult.FullPower));

            // Somebody who joins later looks the same as the rest
            Rules.AddCultist(_other, Rule);
            Assert.That(SComp<BloodCultMarksComponent>(_other).Eyes, Is.True);
        });
        await RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<BloodCultMarksComponent>(_first).Halo, Is.True);
            Assert.That(SComp<BloodCultMarksComponent>(_other).Halo, Is.True);

            var mind = MindOf(_first);
            var progress = SComp<MindComponent>(mind).Objectives
                .Select(objective => SEntMan.System<SharedObjectivesSystem>().GetProgress(objective, (mind, SComp<MindComponent>(mind))));
            Assert.That(progress, Is.EquivalentTo(new float?[] { 1f, 0f }));
        });
    }

    #endregion

    #region Runes and spells

    [Test]
    public async Task ARuneIsDrawnWithADagger()
    {
        await Setup();
        EntityUid dagger = default;
        await Server.WaitAssertion(() =>
        {
            dagger = SSpawnAtPosition(Dagger, Tile(1));
            Assert.That(SEntMan.System<SharedHandsSystem>().TryPickupAnyHand(_first, dagger), Is.True);
            Assert.That(Runes.TryStartDrawing((dagger, SComp<RuneDrawerComponent>(dagger)), _first, SProtoMan.Index<BloodRunePrototype>(Offering)), Is.False, "Runes work outside of the station");

            MakeStation();
            Send(dagger, new BloodCultPickMessage(Offering), BloodCultUiKey.Pick, _victim);
            Assert.That(SComp<DoAfterComponent>(_victim).DoAfters, Is.Empty, "A crewman can draw runes");
            Assert.That(SEntMan.System<SharedInteractionSystem>().UseInHandInteraction(_first, dagger), Is.True);
            Assert.That(SEntMan.System<SharedUserInterfaceSystem>().IsUiOpen(dagger, BloodCultUiKey.Pick, _first), Is.True, "The dagger didn't open its menu");
            Send(dagger, new BloodCultPickMessage(Offering), BloodCultUiKey.Pick, _first);
        });
        await RunSeconds(1);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityQuery<CultRuneOfferingComponent>(), Is.Empty);
            Assert.That(SEntMan.EntityQuery<CultBloodComponent>().Count(), Is.EqualTo(1), "There's no unfinished ring");
        });
        await RunSeconds((float) SProtoMan.Index<BloodRunePrototype>(Offering).DrawTime.TotalSeconds + 1);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityQuery<CultRuneOfferingComponent>().Count(), Is.EqualTo(1));
            Assert.That(SEntMan.EntityQuery<CultBloodComponent>().Count(), Is.EqualTo(1), "The ring stayed under the rune");
            Assert.That(Runes.GetDrawProblem(_first, Rule, SProtoMan.Index<BloodRunePrototype>(Offering)), Is.Not.Null, "Two runes fit on one tile");
        });
    }

    [Test]
    public async Task OnlyAChaplainErasesARuneWithTheBible([Values] bool chaplain)
    {
        await Setup();
        EntityUid rune = default;
        await Server.WaitAssertion(() =>
        {
            rune = Rune(Offering);
            if (chaplain)
                SEntMan.EnsureComponent<BibleUserComponent>(_other);

            Interact(_other, SSpawnAtPosition("Bible", Tile(6)), rune);
        });
        await RunTicksSync(3);
        await Server.WaitAssertion(() => Assert.That(SEntMan.EntityExists(rune), Is.EqualTo(!chaplain)));
    }

    [Test]
    public async Task ASpellIsPreparedAndUsedOnce()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var spells = SComp<BloodCultSpellsComponent>(_first);
            spells.PrepareTime = TimeSpan.FromSeconds(1);
            var system = SEntMan.System<BloodCultSpellSystem>();
            Send(_first, new BloodCultPickMessage("ActionWraithJaunt"), BloodCultUiKey.Pick, _first);
            Assert.That(SComp<DoAfterComponent>(_first).DoAfters, Is.Empty, "Any action can be prepared");
            Assert.That(system.TryPrepare((_first, spells), StunSpell), Is.True);
        });
        await RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            var spells = SComp<BloodCultSpellsComponent>(_first);
            Assert.That(spells.Prepared, Has.Count.EqualTo(1));
            Assert.That(SEntMan.System<BloodCultSpellSystem>().TryPrepare((_first, spells), "ActionBloodCultEmp"), Is.False, "There's no limit of spells");

            MoveTo(_second, 2);
            Assert.That(Use(_first, StunSpell, _second), Is.False, "A cultist can be stunned");
            Assert.That(Use(_first, StunSpell, _victim), Is.True);
            Assert.That(HasStatus(_victim, "StatusEffectMuted"), Is.True);
            Assert.That(SEntMan.HasComponent<BloodCultCombatMarkComponent>(_victim), Is.True);

            var dagger = SSpawnAtPosition(Dagger, Tile(1));
            var hit = new MeleeHitEvent(new HashSet<EntityUid> { _victim }, _first, dagger, new DamageSpecifier(), null);
            SEntMan.EventBus.RaiseLocalEvent(dagger, hit);
            Assert.That(SEntMan.HasComponent<BloodCultCombatMarkComponent>(_victim), Is.False, "The mark wasn't used up");
        });
        await RunTicksSync(5);
        await Server.WaitAssertion(() => Assert.That(SComp<BloodCultSpellsComponent>(_first).Prepared, Is.Empty, "The spell can be used again"));
    }

    [Test]
    public async Task ShacklesNeedAHelplessVictim()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var spells = SComp<BloodCultSpellsComponent>(_first);
            var actions = SEntMan.System<SharedActionsSystem>();
            spells.Prepared.Add(actions.AddAction(_first, ShacklesSpell)!.Value);
            var cuffs = SEntMan.System<SharedCuffableSystem>();
            Assert.That(Use(_first, ShacklesSpell, _victim), Is.False);
            Assert.That(cuffs.IsCuffed(_victim), Is.False);

            SEntMan.System<SharedStunSystem>().TryUpdateParalyzeDuration(_victim, TimeSpan.FromSeconds(10));
            Assert.That(Use(_first, ShacklesSpell, _victim), Is.True);
            Assert.That(cuffs.IsCuffed(_victim), Is.True);
        });
    }

    [Test]
    public async Task ADeadCultistReturnsForSouls()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            MoveTo(_victim, 7);
            MoveTo(_second, 2);
            Kill(_second);
            Cult.Souls = 2;
            Assert.That(Invoke(Rune("CultRuneRevive")), Is.Not.Null);
            Cult.Souls = 3;
            Assert.That(Invoke(Rune("CultRuneRevive", 2)), Is.Null);
            Assert.That(SEntMan.System<MobStateSystem>().IsAlive(_second), Is.True);
            Assert.That(Cult.Souls, Is.Zero);
        });
    }

    [Test]
    public async Task TeleportMovesPeopleBetweenRunes()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var start = Rune("CultRuneTeleport", 1);
            Assert.That(Invoke(start), Is.Not.Null, "There's nowhere to go");
            var end = Rune("CultRuneTeleport", 6);
            Send(end, new BloodCultNameMessage(new string('x', 500)), BloodCultUiKey.Name, _first);
            Assert.That(SComp<CultRuneTeleportComponent>(end).Label, Has.Length.EqualTo(CultRuneTeleportComponent.MaxNameLength));

            var transform = SEntMan.System<SharedTransformSystem>();
            var before = transform.GetWorldPosition(_first);
            // Another cult's rune, or anything else, isn't a destination
            Send(start, new BloodCultDestinationMessage(SEntMan.GetNetEntity(_other)), BloodCultUiKey.Destination, _first);
            Assert.That(transform.GetWorldPosition(_first), Is.EqualTo(before));
            Send(start, new BloodCultDestinationMessage(SEntMan.GetNetEntity(end)), BloodCultUiKey.Destination, _first);
            Assert.That((transform.GetWorldPosition(_first) - transform.GetWorldPosition(end)).Length(), Is.LessThan(0.1f));
        });
    }

    [Test]
    public async Task AVeilShifterBringsWhoeverIsPulled()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var transform = SEntMan.System<SharedTransformSystem>();
            transform.SetLocalRotation(_first, Direction.East.ToAngle());
            foreach (var other in new[] { _second, _third, _other })
                SEntMan.DeleteEntity(other);

            var shifter = SSpawnAtPosition("VeilShifter", Tile(1));
            var comp = SComp<VeilShifterComponent>(shifter);
            comp.MinDistance = comp.MaxDistance = 5;
            Assert.That(SEntMan.System<SharedHandsSystem>().TryPickupAnyHand(_first, shifter), Is.True);
            Assert.That(SEntMan.System<PullingSystem>().TryStartPull(_first, _victim), Is.True);
            SEntMan.EventBus.RaiseLocalEvent(shifter, new UseInHandEvent(_first));

            Assert.That(transform.GetWorldPosition(_first).X, Is.GreaterThan(5));
            Assert.That((transform.GetWorldPosition(_victim) - transform.GetWorldPosition(_first)).Length(), Is.LessThan(1.5f), "The victim stayed behind");
            Assert.That(SComp<PullerComponent>(_first).Pulling, Is.EqualTo(_victim));
        });
    }

    [Test]
    public async Task HiddenThingsComeBack()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var rune = Rune(Offering);
            var door = SSpawnAtPosition("CultDoor", Tile(4));
            var actions = SEntMan.System<SharedActionsSystem>();
            SComp<BloodCultSpellsComponent>(_first).Prepared.Add(actions.AddAction(_first, ConcealSpell)!.Value);
            var structures = SEntMan.System<BloodCultStructureSystem>();
            var name = SComp<MetaDataComponent>(door).EntityName;

            Assert.That(Use(_first, ConcealSpell), Is.True);
            Assert.That(structures.IsConcealed(rune), Is.True);
            Assert.That(structures.IsConcealed(door), Is.True);
            Assert.That(SComp<MetaDataComponent>(door).EntityName, Is.Not.EqualTo(name));

            Assert.That(Use(_first, ConcealSpell), Is.True);
            Assert.That(structures.IsConcealed(rune), Is.False);
            Assert.That(SComp<MetaDataComponent>(door).EntityName, Is.EqualTo(name));
        });
    }

    #endregion

    #region Nar'Sie

    [Test]
    public async Task NarsieComesAndEndsTheRound()
    {
        await Setup(3);
        await Server.WaitPost(() => SEntMan.System<ServerGameTicker>().StartRound(true));
        await RunTicksSync(10);
        await StartSummoning();
        var mind = EntityUid.Invalid;
        await Server.WaitPost(() => mind = MindOf(_first));
        await RunSeconds(4);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Cult.NarsieSummoned, Is.True);
            var harvester = SComp<MindComponent>(mind).OwnedEntity!.Value;
            Assert.That(SComp<MetaDataComponent>(harvester).EntityPrototype?.ID, Is.EqualTo(Cult.Harvester.Id));
            Assert.That(SEntMan.EntityQuery<CultRuneRendingComponent>(), Is.Empty);
            Cult.EndTime = SGameTiming.CurTime;
        });
        await RunSeconds(1);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.System<ServerGameTicker>().RunLevel, Is.EqualTo(GameRunLevel.PostRound));
        });
    }

    [Test]
    public async Task TheSummoningCanBeStopped([Values("walk", "bible", "deleted")] string how)
    {
        await Setup(3);
        var rune = await StartSummoning();
        await Server.WaitPost(() =>
        {
            if (how == "walk")
            {
                MoveTo(_third, 8);
                return;
            }

            if (how == "deleted")
            {
                SEntMan.DeleteEntity(_first);
                return;
            }

            SEntMan.EnsureComponent<BibleUserComponent>(_other);
            Interact(_other, SSpawnAtPosition("Bible", Tile(6)), rune);
        });
        await RunSeconds(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Cult.NarsieSummoned, Is.False);
            Assert.That(IsCultist(_second), Is.True);
            if (how == "bible")
                Assert.That(SEntMan.EntityExists(rune), Is.False);
            else
                Assert.That(SComp<CultRuneRendingComponent>(rune).Ritual, Is.Null);
        });
    }

    [Test]
    public async Task TheSummoningCantBeHidden()
    {
        await Setup(3);
        var rune = await StartSummoning();
        await Server.WaitAssertion(() =>
        {
            var actions = SEntMan.System<SharedActionsSystem>();
            SComp<BloodCultSpellsComponent>(_first).Prepared.Add(actions.AddAction(_first, ConcealSpell)!.Value);
            var other = Rune("CultRuneBarrier", 4);
            Assert.That(Use(_first, ConcealSpell), Is.True);
            var structures = SEntMan.System<BloodCultStructureSystem>();
            Assert.That(structures.IsConcealed(other), Is.True);
            Assert.That(structures.IsConcealed(rune), Is.False);
        });
    }

    private async Task<EntityUid> StartSummoning()
    {
        EntityUid rune = default;
        await Server.WaitAssertion(() =>
        {
            MoveTo(_victim, 7);
            rune = Rune(Rending);
            SComp<CultRuneRendingComponent>(rune).Time = TimeSpan.FromSeconds(3);
            Assert.That(Invoke(rune), Is.Not.Null, "Nar'Sie comes without power");
            SEntMan.DeleteEntity(rune);

            Cult.Power = Cult.FullPower;
            rune = Rune(Rending);
            SComp<CultRuneRendingComponent>(rune).Time = TimeSpan.FromSeconds(3);
            Assert.That(Invoke(rune), Is.Null);
        });
        return rune;
    }

    #endregion
}
