using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Tests._Polonium.Medical;
using Content.Server._Polonium.Body;
using Content.Shared._Shitmed.Medical;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Components;
using Content.Shared.Body;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.FixedPoint;
using Content.Shared.StatusEffectNew;
using Content.Shared.Traits.Assorted;
using NUnit.Framework;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Body;

/// <summary>
/// Blindness and muteness from the character traits are for life: no organ, new or healed, takes them away.
/// </summary>
[TestFixture]
[TestOf(typeof(OrganFunctionSystem))]
public sealed class TraitDisabilityTest : GameTest
{
    private static readonly EntProtoId TraitMuted = "TraitStatusEffectMuted";

    [Test]
    public async Task TraitBlindnessSurvivesNewAndHealedEyes()
    {
        var map = await Pair.CreateTestMap();
        EntityUid blind = default;
        EntityUid sighted = default;
        var floor = 0;

        await Server.WaitAssertion(() =>
        {
            PatientIntakeMachineTest.AddAir(SEntMan, map.MapUid);
            blind = SEntMan.CreateEntityUninitialized("MobHuman", map.GridCoords);
            SEntMan.AddComponent<PermanentBlindnessComponent>(blind);
            SEntMan.InitializeAndStartEntity(blind);
            sighted = SEntMan.SpawnAtPosition("MobHuman", map.GridCoords);

            floor = SEntMan.GetComponent<BlindableComponent>(blind).MinDamage;
            Assert.That(floor, Is.GreaterThan(0), "The trait blinds from the start.");

            // Eyes that die and come back, as after a transplant.
            foreach (var body in new[] { blind, sighted })
            {
                var debug = SEntMan.System<BodyDebugSystem>();
                Assert.That(debug.TrySetOrganIntegrity(body, Organ(body, "Eyes"), FixedPoint2.Zero));
                Assert.That(debug.TryReviveOrgan(body, Organ(body, "Eyes")));
            }
        });
        await Pair.RunTicksSync(5);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.GetComponent<BlindableComponent>(blind).MinDamage, Is.EqualTo(floor), "New eyes don't cure the trait.");
            Assert.That(SEntMan.GetComponent<BlindableComponent>(sighted).MinDamage, Is.Zero, "Without the trait, new eyes see.");

            // Sick eyes that heal again.
            var debug = SEntMan.System<BodyDebugSystem>();
            var eyes = Organ(blind, "Eyes");
            var cap = SEntMan.GetComponent<OrganIntegrityComponent>(eyes).IntegrityCap;
            Assert.That(debug.TrySetOrganIntegrity(blind, eyes, cap / 4));
        });
        await Pair.RunTicksSync(5);

        await Server.WaitPost(() =>
        {
            var eyes = Organ(blind, "Eyes");
            var cap = SEntMan.GetComponent<OrganIntegrityComponent>(eyes).IntegrityCap;
            SEntMan.System<BodyDebugSystem>().TrySetOrganIntegrity(blind, eyes, cap);
        });
        await Pair.RunTicksSync(5);

        await Server.WaitAssertion(() =>
            Assert.That(SEntMan.GetComponent<BlindableComponent>(blind).MinDamage, Is.GreaterThanOrEqualTo(floor), "Healed eyes don't cure the trait."));
    }

    [Test]
    public async Task TraitMutenessSurvivesANewTongue()
    {
        var map = await Pair.CreateTestMap();
        EntityUid mute = default;

        await Server.WaitAssertion(() =>
        {
            PatientIntakeMachineTest.AddAir(SEntMan, map.MapUid);
            mute = SEntMan.SpawnAtPosition("MobHuman", map.GridCoords);
            Assert.That(SEntMan.System<StatusEffectsSystem>().TryUpdateStatusEffectDuration(mute, TraitMuted));

            var debug = SEntMan.System<BodyDebugSystem>();
            Assert.That(debug.TrySetOrganIntegrity(mute, Organ(mute, "Tongue"), FixedPoint2.Zero));
            Assert.That(debug.TryReviveOrgan(mute, Organ(mute, "Tongue")));
        });
        await Pair.RunTicksSync(5);

        await Server.WaitAssertion(() =>
            Assert.That(SEntMan.System<StatusEffectsSystem>().HasStatusEffect(mute, TraitMuted), "A new tongue doesn't cure the trait."));
    }

    private EntityUid Organ(EntityUid body, string category)
    {
        return Organs(body).First(o => SEntMan.GetComponent<OrganComponent>(o).Category == category);
    }

    private IEnumerable<EntityUid> Organs(EntityUid body)
    {
        return SEntMan.GetComponent<BodyComponent>(body).Organs!.ContainedEntities;
    }
}
