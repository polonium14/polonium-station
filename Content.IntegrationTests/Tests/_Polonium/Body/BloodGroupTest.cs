using System.Collections.Generic;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Tests._Polonium.Medical;
using Content.Shared._Polonium.Body;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Server.Cloning;
using Content.Shared.Cloning;
using Content.Shared.Forensics;
using Content.Shared.Forensics.Components;
using NUnit.Framework;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Body;

[TestFixture]
[TestOf(typeof(BloodGroupSystem))]
public sealed class BloodGroupTest : GameTest
{
    private static readonly ProtoId<DamageTypePrototype> PoisonType = "Poison";
    private const string Blood = "Blood";
    private static readonly ProtoId<CloningSettingsPrototype> ChangelingCloning = "ChangelingCloningSettings";

    private FixedPoint2 Poison(EntityUid body)
    {
        var damage = SEntMan.System<DamageableSystem>().GetPositiveDamage((body, SEntMan.GetComponent<DamageableComponent>(body)));
        return damage.DamageDict.GetValueOrDefault(PoisonType);
    }

    private FixedPoint2 InBlood(EntityUid body, ReagentId reagent)
    {
        var bloodstream = SEntMan.GetComponent<BloodstreamComponent>(body);
        Entity<SolutionComponent>? blood = null;
        SEntMan.System<SharedSolutionContainerSystem>().ResolveSolution(body, bloodstream.BloodSolutionName, ref blood);
        return blood!.Value.Comp.Solution.GetReagentQuantity(reagent);
    }

    /// <summary>
    /// A DNA string whose blood has the group with this name.
    /// </summary>
    private string DnaOfGroup(BloodGroupSystem groups, string name, string reagent = Blood)
    {
        for (var i = 0; i < 10000; i++)
        {
            var dna = $"TESTDNA{i}";
            if (groups.GetGroup(reagent, dna)?.Name == name)
                return dna;
        }

        Assert.Fail($"No DNA found for {name}.");
        return string.Empty;
    }

    private static ReagentId Donor(string dna)
    {
        return new ReagentId(Blood, new List<ReagentData> { new DnaData { DNA = dna } });
    }

    [Test]
    public async Task EverySetIsABloodReagent()
    {
        await Server.WaitAssertion(() =>
        {
            var proto = Server.ResolveDependency<IPrototypeManager>();
            foreach (var set in proto.EnumeratePrototypes<BloodGroupSetPrototype>())
            {
                Assert.That(proto.HasIndex<ReagentPrototype>(set.ID), $"Blood group set {set.ID} must be named after a blood reagent.");
            }
        });
    }

    /// <summary>
    /// Groups follow the weights: about a third of human-blood DNA is A Rh+, a few percent 0 Rh-.
    /// </summary>
    [Test]
    public async Task GroupsFollowTheirWeights()
    {
        await Server.WaitAssertion(() =>
        {
            var groups = SEntMan.System<BloodGroupSystem>();
            var counts = new Dictionary<string, int>();
            const int total = 20000;
            for (var i = 0; i < total; i++)
            {
                var name = groups.GetGroup(Blood, $"{i:X8}{i * 7919}")!.Name.Id;
                counts[name] = counts.GetValueOrDefault(name) + 1;
            }

            var first = groups.GetGroup(Blood, "AAAA");
            var again = groups.GetGroup(Blood, "AAAA");
            Assert.That(again, Is.SameAs(first), "The same DNA always gives the same group.");
            Assert.That(counts["blood-group-a-pos"] / (float) total, Is.InRange(0.28f, 0.36f));
            Assert.That(counts["blood-group-o-neg"] / (float) total, Is.InRange(0.04f, 0.08f));
        });
    }

    /// <summary>
    /// Own blood never poisons; donor blood that fits stays in the bloodstream, blood that does not fit poisons.
    /// </summary>
    [Test]
    public async Task OnlyFittingBloodStays()
    {
        var map = await Pair.CreateTestMap();
        EntityUid fitting = default, wrong = default;
        ReagentId universal = default, everyAntigen = default;

        await Server.WaitAssertion(() =>
        {
            PatientIntakeMachineTest.AddAir(SEntMan, map.MapUid);
            var groups = SEntMan.System<BloodGroupSystem>();
            universal = Donor(DnaOfGroup(groups, "blood-group-o-neg"));
            everyAntigen = Donor(DnaOfGroup(groups, "blood-group-ab-pos"));

            fitting = SEntMan.SpawnAtPosition("MobHuman", map.GridCoords);
            // AB Rh+ takes every group; keep spawning until the recipient lacks an antigen.
            do
            {
                wrong = SEntMan.SpawnAtPosition("MobHuman", map.GridCoords);
            }
            while (groups.GetGroup((wrong, null, null))?.Name == "blood-group-ab-pos");

            var bloodstream = SEntMan.System<BloodstreamSystem>();
            Assert.That(groups.Fits((fitting, null, null), universal), "0 Rh- fits everyone.");
            Assert.That(groups.Fits((wrong, null, null), everyAntigen), Is.False);
            Assert.That(groups.Fits((wrong, null, null), new ReagentId(Blood, null)), "Blood without a donor's DNA, like a universal bag, fits everyone.");

            var donation = new Solution();
            donation.AddReagent(universal, 20);
            Assert.That(bloodstream.TryAddToBloodstream(fitting, donation));
            donation = new Solution();
            donation.AddReagent(everyAntigen, 20);
            Assert.That(bloodstream.TryAddToBloodstream(wrong, donation));
        });

        await Pair.RunSeconds(20);

        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(Poison(fitting), Is.EqualTo(FixedPoint2.Zero), "Own and fitting blood should not poison.");
                Assert.That(InBlood(fitting, universal), Is.EqualTo(FixedPoint2.New(20)), "Fitting blood should stay in the bloodstream.");
                Assert.That(Poison(wrong), Is.GreaterThan(FixedPoint2.Zero), "Blood of the wrong group should poison.");
                Assert.That(InBlood(wrong, everyAntigen), Is.LessThan(FixedPoint2.New(20)), "Blood of the wrong group is metabolised.");
            });
        });
    }

    /// <summary>
    /// A changeling taking a victim's form takes their DNA, so its group too; its blood has to follow, or every
    /// drop it had would stop fitting and poison it.
    /// </summary>
    [Test]
    public async Task ChangelingTransformKeepsItsBloodFitting()
    {
        var map = await Pair.CreateTestMap();
        EntityUid changeling = default;
        string victimGroup = string.Empty;

        await Server.WaitAssertion(() =>
        {
            PatientIntakeMachineTest.AddAir(SEntMan, map.MapUid);
            var groups = SEntMan.System<BloodGroupSystem>();
            changeling = SEntMan.SpawnAtPosition("MobHuman", map.GridCoords);
            var victim = SEntMan.SpawnAtPosition("MobHuman", map.GridCoords);
            SetDna(changeling, DnaOfGroup(groups, "blood-group-ab-pos"));
            SetDna(victim, DnaOfGroup(groups, "blood-group-o-neg"));
            victimGroup = groups.GetGroup((victim, null, null))!.Name;

            SEntMan.System<CloningSystem>().CloneComponents(victim, changeling, Server.ProtoMan.Index(ChangelingCloning));
            Assert.That(groups.GetGroup((changeling, null, null))?.Name, Is.EqualTo(victimGroup), "The changeling takes the victim's group.");

            // Some of the blood is lost and grows back after the transform.
            SEntMan.System<BloodstreamSystem>().TryModifyBloodLevel(changeling, -100);
        });

        await Pair.RunSeconds(30);

        await Server.WaitAssertion(() =>
        {
            var groups = SEntMan.System<BloodGroupSystem>();
            var bloodstream = SEntMan.GetComponent<BloodstreamComponent>(changeling);
            Entity<SolutionComponent>? blood = null;
            SEntMan.System<SharedSolutionContainerSystem>().ResolveSolution(changeling, bloodstream.BloodSolutionName, ref blood);
            Assert.Multiple(() =>
            {
                foreach (var (reagent, _) in blood!.Value.Comp.Solution.Contents)
                {
                    Assert.That(groups.Fits((changeling, null, null), reagent), $"{reagent} in the changeling's blood fits its new group.");
                }

                Assert.That(Poison(changeling), Is.EqualTo(FixedPoint2.Zero), "Its own blood does not poison it.");
            });
        });
    }

    private void SetDna(EntityUid body, string dna)
    {
        var comp = SEntMan.GetComponent<DnaComponent>(body);
        comp.DNA = dna;
        var ev = new GenerateDnaEvent { Owner = body, DNA = dna };
        SEntMan.EventBus.RaiseLocalEvent(body, ref ev);
    }

    /// <summary>
    /// A blood group trait gives the body that group, and its blood carries it; a Vox keeps only the Rh part.
    /// </summary>
    [Test]
    public async Task BloodGroupTraitSetsTheGroup()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            PatientIntakeMachineTest.AddAir(SEntMan, map.MapUid);
            var groups = SEntMan.System<BloodGroupSystem>();
            var human = SEntMan.SpawnAtPosition("MobHuman", map.GridCoords);
            var vox = SEntMan.SpawnAtPosition("MobVox", map.GridCoords);
            foreach (var body in new[] { human, vox })
            {
                SEntMan.AddComponent(body, new BloodGroupTraitComponent { Antigens = new HashSet<string> { "A", "B" } });
            }

            Assert.Multiple(() =>
            {
                Assert.That(groups.GetGroup((human, null, null))?.Name.Id, Is.EqualTo("blood-group-ab-neg"));
                Assert.That(groups.GetGroup((vox, null, null))?.Name.Id, Is.EqualTo("blood-group-neg"), "A and B mean nothing to Vox blood.");
                var own = SEntMan.GetComponent<BloodstreamComponent>(human).BloodReferenceSolution.Contents[0].Reagent;
                Assert.That(groups.Fits((human, null, null), own), "The body's own blood still fits after the new DNA.");
            });
        });
    }

    /// <summary>
    /// Human blood crosses over to another blood reagent by RhD alone, becoming 75% as much of the
    /// recipient's own blood; an Rh- recipient refuses Rh+ human blood, which stays foreign.
    /// </summary>
    [Test]
    public async Task HumanBloodFitsOtherSpeciesByRhAlone()
    {
        var map = await Pair.CreateTestMap();
        EntityUid positive = default, negative = default;
        ReagentId positiveOwn = default, negativeOwn = default;
        var humanRhPos = default(ReagentId);
        FixedPoint2 positiveBefore = 0;

        await Server.WaitAssertion(() =>
        {
            PatientIntakeMachineTest.AddAir(SEntMan, map.MapUid);
            var groups = SEntMan.System<BloodGroupSystem>();
            positive = SEntMan.SpawnAtPosition("MobVox", map.GridCoords);
            negative = SEntMan.SpawnAtPosition("MobVox", map.GridCoords);
            SEntMan.GetComponent<DnaComponent>(positive).DNA = DnaOfGroup(groups, "blood-group-pos", "AmmoniaBlood");
            SEntMan.GetComponent<DnaComponent>(negative).DNA = DnaOfGroup(groups, "blood-group-neg", "AmmoniaBlood");
            positiveOwn = SEntMan.GetComponent<BloodstreamComponent>(positive).BloodReferenceSolution.Contents[0].Reagent;
            negativeOwn = SEntMan.GetComponent<BloodstreamComponent>(negative).BloodReferenceSolution.Contents[0].Reagent;
            positiveBefore = InBlood(positive, positiveOwn);

            // A human of group B Rh+: B means nothing to a Vox, RhD does.
            humanRhPos = Donor(DnaOfGroup(groups, "blood-group-b-pos"));
            Assert.That(groups.Fits((positive, null, null), humanRhPos), "An Rh+ Vox takes Rh+ human blood of any group.");
            Assert.That(groups.Fits((negative, null, null), humanRhPos), Is.False, "An Rh- Vox refuses Rh+ human blood.");
            Assert.That(groups.Fits((negative, null, null), Donor(DnaOfGroup(groups, "blood-group-ab-neg"))), "An Rh- Vox takes Rh- human blood of any group.");

            var bloodstream = SEntMan.System<BloodstreamSystem>();
            foreach (var vox in new[] { positive, negative })
            {
                var donation = new Solution();
                donation.AddReagent(humanRhPos, 100);
                Assert.That(bloodstream.TryAddToBloodstream(vox, donation));
            }
        });

        await Pair.RunTicksSync(2);

        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(InBlood(positive, humanRhPos), Is.EqualTo(FixedPoint2.Zero), "Fitting human blood does not stay human.");
                Assert.That((InBlood(positive, positiveOwn) - positiveBefore).Float(), Is.EqualTo(75f).Within(1f), "100u of human blood becomes 75u of the Vox's own.");
                Assert.That(InBlood(negative, humanRhPos), Is.GreaterThan(FixedPoint2.Zero), "Blood that doesn't fit stays foreign.");
            });
        });
    }

    /// <summary>
    /// Fitting donor blood and a universal bag raise a bled patient's blood level, since saline alone is slow.
    /// </summary>
    [Test]
    public async Task TransfusionRaisesTheBloodLevel()
    {
        var map = await Pair.CreateTestMap();
        EntityUid donorBlood = default, universalBlood = default;
        float before = 0;

        await Server.WaitAssertion(() =>
        {
            PatientIntakeMachineTest.AddAir(SEntMan, map.MapUid);
            var groups = SEntMan.System<BloodGroupSystem>();
            var bloodstream = SEntMan.System<BloodstreamSystem>();
            donorBlood = SEntMan.SpawnAtPosition("MobHuman", map.GridCoords);
            universalBlood = SEntMan.SpawnAtPosition("MobHuman", map.GridCoords);

            foreach (var patient in new[] { donorBlood, universalBlood })
            {
                Assert.That(bloodstream.TryModifyBloodLevel(patient, -300));
            }

            before = bloodstream.GetBloodLevel(donorBlood);
            Assert.That(before, Is.LessThan(0.6f), "Sanity check: the patients are bled.");

            var donation = new Solution();
            donation.AddReagent(Donor(DnaOfGroup(groups, "blood-group-o-neg")), 150);
            Assert.That(bloodstream.TryAddToBloodstream(donorBlood, donation));
            donation = new Solution();
            donation.AddReagent(new ReagentId(Blood, null), 150);
            Assert.That(bloodstream.TryAddToBloodstream(universalBlood, donation));
        });

        await Pair.RunSeconds(5);

        await Server.WaitAssertion(() =>
        {
            var bloodstream = SEntMan.System<BloodstreamSystem>();
            Assert.Multiple(() =>
            {
                Assert.That(bloodstream.GetBloodLevel(donorBlood), Is.GreaterThan(before + 0.2f), "Fitting donor blood should count as blood.");
                Assert.That(bloodstream.GetBloodLevel(universalBlood), Is.GreaterThan(before + 0.2f), "Universal blood should count as blood.");
            });
        });
    }
}
