using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server._Polonium.Body;
using Content.Shared._Polonium.Body;
using Content.Shared._Shitmed.Medical.Surgery.Steps.Parts;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Components;
using Content.Shared.Body;
using Content.Shared.CCVar;
using Content.Shared.Chat;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.StatusEffectNew;
using NUnit.Framework;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Polonium.Body;

/// <summary>
/// Damaged eyes blur sight, a damaged tongue lisps in Polish, damaged or missing ears garble what is heard,
/// and a damaged brain weakens all of them.
/// </summary>
[TestFixture]
public sealed class SensesTest : GameTest
{
    private OrganHealingSystem Healing => SEntMan.System<OrganHealingSystem>();

    private EntityUid Organ(EntityUid body, string category)
    {
        return SEntMan.GetComponent<BodyComponent>(body).Organs!.ContainedEntities
            .Single(o => SEntMan.GetComponent<OrganComponent>(o).Category == category);
    }

    private void Wear(EntityUid body, string category, float fraction)
    {
        var organ = Organ(body, category);
        var integrity = SEntMan.GetComponent<OrganIntegrityComponent>(organ);
        Healing.DamageOrgan((organ, integrity), integrity.IntegrityCap * (1f - fraction));
    }

    private void Heal(EntityUid body, string category)
    {
        var organ = Organ(body, category);
        var integrity = SEntMan.GetComponent<OrganIntegrityComponent>(organ);
        Healing.HealOrgan((organ, integrity), integrity.IntegrityCap);
    }

    private ListenerHearsMessageEvent Hear(EntityUid listener, ChatChannel channel, float distance, string message)
    {
        var heard = new ListenerHearsMessageEvent(EntityUid.Invalid, channel, distance, message, $"Someone says, \"{message}\"");
        SEntMan.EventBus.RaiseLocalEvent(listener, ref heard);
        return heard;
    }

    [Test]
    public async Task OrgansWithoutIntegrityAreNotImpaired()
    {
        var map = await Pair.CreateTestMap();
        var body = EntityUid.Invalid;

        // Gray organs carry no OrganIntegrity, so the body does not expect them and nothing can wear them down.
        await Server.WaitPost(() => body = SEntMan.SpawnAtPosition("MobGray", map.GridCoords));
        await Pair.RunTicksSync(3);

        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(SEntMan.System<SensesSystem>().GetEfficiency(body, "Ears"), Is.Null);
                Assert.That(SEntMan.HasComponent<HearingLossComponent>(body), Is.False);
                Assert.That(SEntMan.GetComponent<BlindableComponent>(body).MinDamage, Is.Zero);
            });
        });
    }

    [TestCase("MobHuman", "OrganGrayEars")]
    [TestCase("MobGray", "OrganHumanEars")]
    public async Task TransplantAcrossSpeciesHears(string species, string ears)
    {
        var map = await Pair.CreateTestMap();
        var body = EntityUid.Invalid;

        await Server.WaitAssertion(() =>
        {
            body = SEntMan.SpawnAtPosition(species, map.GridCoords);
            var organs = SEntMan.GetComponent<BodyComponent>(body).Organs!;
            var containers = SEntMan.System<SharedContainerSystem>();
            Assert.That(containers.Remove(Organ(body, "Ears"), organs));
            Assert.That(containers.Insert(SEntMan.SpawnAtPosition(ears, map.GridCoords), organs));
        });

        await Pair.RunTicksSync(3);

        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(SEntMan.System<SensesSystem>().GetEfficiency(body, "Ears"), Is.Null.Or.EqualTo(1f));
                Assert.That(SEntMan.HasComponent<HearingLossComponent>(body), Is.False);
            });
        });
    }

    [Test]
    public async Task DamagedEyesBlurAndHeal()
    {
        var map = await Pair.CreateTestMap();
        var body = EntityUid.Invalid;

        await Server.WaitAssertion(() =>
        {
            body = SEntMan.SpawnAtPosition("MobHuman", map.GridCoords);
            Wear(body, "Eyes", 0.5f);
        });

        await Pair.RunTicksSync(3);

        await Server.WaitAssertion(() =>
        {
            var blindable = SEntMan.GetComponent<BlindableComponent>(body);
            Assert.That(blindable.MinDamage, Is.EqualTo((blindable.MaxDamage - 1) / 2), "Half the eyes' integrity lost, half the blur.");
            Wear(body, "Eyes", 0.7f); // 50% - 30% = 20% left
        });

        await Pair.RunTicksSync(3);

        await Server.WaitAssertion(() =>
        {
            var blindable = SEntMan.GetComponent<BlindableComponent>(body);
            Assert.Multiple(() =>
            {
                Assert.That(blindable.MinDamage, Is.InRange(1, blindable.MaxDamage - 1), "Blurry, not blind.");
                Assert.That(blindable.IsBlind, Is.False);
            });

            Heal(body, "Eyes");
        });

        await Pair.RunTicksSync(3);

        await Server.WaitAssertion(() =>
        {
            var blindable = SEntMan.GetComponent<BlindableComponent>(body);
            Assert.That(blindable.MinDamage, Is.Zero);
            Assert.That(blindable.EyeDamage, Is.Zero, "Healed eyes see sharp again.");
        });
    }

    [Test]
    public async Task DamagedBrainWeakensSenses()
    {
        var map = await Pair.CreateTestMap();
        var body = EntityUid.Invalid;

        await Server.WaitAssertion(() =>
        {
            body = SEntMan.SpawnAtPosition("MobHuman", map.GridCoords);
            Wear(body, "Brain", 0.3f);
        });

        await Pair.RunTicksSync(3);

        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(SEntMan.GetComponent<BlindableComponent>(body).MinDamage, Is.GreaterThan(0), "Healthy eyes, damaged brain: blurry.");
                Assert.That(SEntMan.GetComponent<HearingLossComponent>(body).Garble, Is.GreaterThan(0f));
                Assert.That(SEntMan.GetComponent<PolishLispComponent>(body).Chance, Is.EqualTo(0.7f).Within(0.02f));
            });
        });
    }

    [Test]
    public async Task DamagedBrainShowsSymptoms()
    {
        // A roll every interval, mild symptoms only, so each roll leaves a status effect three times in four.
        Server.CfgMan.SetCVar(CCVars.OrgansBrainSymptomChance, 10f);
        Server.CfgMan.SetCVar(CCVars.OrgansBrainSeizureBelow, 0f);
        var map = await Pair.CreateTestMap();
        EntityUid healthy = default, damaged = default;
        string[] effects = ["StatusEffectWoozy", "StatusEffectSlurred", "StatusEffectStutter", "StatusEffectClumsyDrunk"];

        await Server.WaitAssertion(() =>
        {
            healthy = SEntMan.SpawnAtPosition("MobHuman", map.GridCoords);
            damaged = SEntMan.SpawnAtPosition("MobHuman", map.GridCoords);
            Wear(damaged, "Brain", 0.2f);
        });

        var status = SEntMan.System<StatusEffectsSystem>();
        var shown = false;
        for (var i = 0; i < 12 && !shown; i++)
        {
            await Pair.RunSeconds(5);
            await Server.WaitAssertion(() =>
            {
                shown = effects.Any(effect => status.HasStatusEffect(damaged, effect));
                Assert.That(effects.Any(effect => status.HasStatusEffect(healthy, effect)), Is.False, "A healthy brain shows nothing.");
            });
        }

        Assert.That(shown, "A damaged brain shows symptoms.");
    }

    [Test]
    public async Task LobotomyCapsTheBrainUntilMended()
    {
        var map = await Pair.CreateTestMap();
        var body = EntityUid.Invalid;

        // The lobotomy step marks the head, the mending step takes the mark off.
        await Server.WaitAssertion(() =>
        {
            body = SEntMan.SpawnAtPosition("MobHuman", map.GridCoords);
            SEntMan.AddComponent<LobotomizedComponent>(Organ(body, "Head"));
        });
        await Pair.RunTicksSync(3);

        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(SEntMan.System<SensesSystem>().GetEfficiency(body, "Eyes"), Is.EqualTo(0.2f).Within(0.01f),
                    "A healthy brain counts for 20% once lobotomized.");
                Assert.That(SEntMan.GetComponent<BlindableComponent>(body).MinDamage, Is.GreaterThan(0));
                Assert.That(SEntMan.GetComponent<PolishLispComponent>(body).Chance, Is.EqualTo(0.8f).Within(0.02f));
            });

            SEntMan.RemoveComponent<LobotomizedComponent>(Organ(body, "Head"));
        });
        await Pair.RunTicksSync(3);

        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(SEntMan.System<SensesSystem>().GetEfficiency(body, "Eyes"), Is.EqualTo(1f).Within(0.01f));
                Assert.That(SEntMan.GetComponent<BlindableComponent>(body).MinDamage, Is.Zero);
                Assert.That(SEntMan.HasComponent<PolishLispComponent>(body), Is.False);
            });
        });
    }

    [Test]
    public async Task DamagedTongueLispsInPolish()
    {
        var map = await Pair.CreateTestMap();
        var body = EntityUid.Invalid;

        await Server.WaitAssertion(() =>
        {
            body = SEntMan.SpawnAtPosition("MobHuman", map.GridCoords);
            Assert.That(SEntMan.HasComponent<PolishLispComponent>(body), Is.False, "A healthy tongue does not lisp.");
            Wear(body, "Tongue", 0.001f);
        });

        await Pair.RunTicksSync(3);

        await Server.WaitAssertion(() =>
        {
            var lisp = SEntMan.GetComponent<PolishLispComponent>(body);
            Assert.That(lisp.Chance, Is.GreaterThan(0.99f));

            var accented = SEntMan.System<PolishLispSystem>().Accentuate("Czy słyszysz mnie? Rzeka, żaba, dżem. SZYBKO!", (body, lisp));
            Assert.That(accented, Is.EqualTo("Cy słysys mnie? Zeka, zaba, dzem. SYBKO!"));
        });
    }

    [Test]
    public async Task EarsGarbleWhatIsHeard()
    {
        var map = await Pair.CreateTestMap();
        var deaf = EntityUid.Invalid;
        var hard = EntityUid.Invalid;
        var healthy = EntityUid.Invalid;

        await Server.WaitAssertion(() =>
        {
            deaf = SEntMan.SpawnAtPosition("MobHuman", map.GridCoords);
            hard = SEntMan.SpawnAtPosition("MobHuman", map.GridCoords);
            healthy = SEntMan.SpawnAtPosition("MobHuman", map.GridCoords);
            Assert.That(SEntMan.System<BodyDebugSystem>().TryKillOrgan(deaf, Organ(deaf, "Ears")));
            Wear(hard, "Ears", 0.1f);
        });

        await Pair.RunTicksSync(3);

        await Server.WaitAssertion(() =>
        {
            var message = new string('a', 400);
            int Lost(ListenerHearsMessageEvent heard) => heard.Message.Count(c => c == '~');

            var close = Hear(deaf, ChatChannel.Local, 1f, message);
            Assert.Multiple(() =>
            {
                Assert.That(SEntMan.GetComponent<HearingLossComponent>(deaf).Deaf);
                Assert.That(Lost(close), Is.InRange(140, 260), "Right next to a deaf listener half the letters get through.");
                Assert.That(close.WrappedMessage, Does.Contain(close.Message), "The chat line shows the garbled text.");
                Assert.That(Lost(Hear(deaf, ChatChannel.Local, 4f, message)), Is.EqualTo(400), "From 4 tiles on nothing.");
                Assert.That(Lost(Hear(deaf, ChatChannel.Radio, 0f, message)), Is.InRange(140, 260), "Radio half-way.");
                Assert.That(Lost(Hear(hard, ChatChannel.Local, 5f, message)), Is.InRange(1, 399), "Hard of hearing: some letters lost.");
                Assert.That(Lost(Hear(healthy, ChatChannel.Local, 5f, message)), Is.Zero);
                Assert.That(Lost(Hear(deaf, ChatChannel.Emotes, 1f, message)), Is.Zero, "Emotes are seen, not heard.");
            });
        });
    }
}
