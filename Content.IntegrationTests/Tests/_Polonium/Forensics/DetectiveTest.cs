using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Tests.Interaction;
using Content.Server._Polonium.Forensics;
using Content.Server.Chat.Systems;
using Content.Shared._Polonium.Forensics;
using Content.Shared.Chat;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Fluids;
using Content.Shared.Forensics;
using Content.Shared.Forensics.Components;
using Content.Shared.Inventory;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Roles;
using Content.Shared.Verbs;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map.Components;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests._Polonium.Forensics;

public sealed class DetectiveTest : InteractionTest
{
    private const string Dna = "TESTDNA";

    // Not "Paper", which the helpers read as a stack of the material.
    private const string PaperProto = "PaperOffice";

    protected override string PlayerPrototype => "MobHuman";

    [Test]
    [TestOf(typeof(LatentBloodSystem))]
    public async Task LuminolRevealsWashedBlood()
    {
        await Server.WaitAssertion(() =>
        {
            var latent = SEntMan.System<LatentBloodSystem>();
            var puddles = SEntMan.System<SharedPuddleSystem>();
            var coords = MapData.GridCoords;

            var blood = new Solution();
            blood.AddReagent(new ReagentId("Blood", [new DnaData { DNA = Dna }]), 20);
            Assert.That(puddles.TrySpillAt(coords, blood.Clone(), out var puddle, sound: false));

            var washed = new PuddleWashedEvent(blood);
            SEntMan.EventBus.RaiseLocalEvent(puddle, ref washed);
            SEntMan.DeleteEntity(puddle);

            var grid = SEntMan.System<SharedTransformSystem>().GetGrid(coords)!.Value;
            var tile = SEntMan.System<SharedMapSystem>().GetTileRef(grid, SEntMan.GetComponent<MapGridComponent>(grid), coords);
            latent.RevealTile(tile, 10);

            var glows = SEntMan.EntityQuery<MetaDataComponent>().Where(m => m.EntityPrototype?.ID == "LatentBloodGlow").ToList();
            Assert.That(glows, Has.Count.EqualTo(1));
            Assert.That(SEntMan.GetComponent<ForensicsComponent>(glows[0].Owner).DNAs, Does.Contain(Dna));

            SEntMan.DeleteEntity(glows[0].Owner);
            latent.EraseTile(tile);
            latent.RevealTile(tile, 10);
            Assert.That(SEntMan.EntityQuery<MetaDataComponent>().Any(m => m.EntityPrototype?.ID == "LatentBloodGlow"), Is.False);
        });
    }

    [Test]
    [TestOf(typeof(DetectiveBoardSystem))]
    public async Task BoardKeepsCases()
    {
        await SpawnTarget("DetectiveBoard");
        var board = STarget!.Value;
        var comp = SEntMan.GetComponent<DetectiveBoardComponent>(board);

        await InteractUsing(PaperProto);
        Assert.That(comp.Pinned.Count, Is.Zero, "Pinned something without a case");
        await DeleteHeldEntity();

        await Activate();
        await SendBui(DetectiveBoardUiKey.Key, new DetectiveBoardAddCaseMessage(new string('a', 500), DetectiveCaseColor.Blue));
        Assert.That(comp.Cases, Has.Count.EqualTo(1));
        Assert.That(comp.Cases[0].Name, Has.Length.EqualTo(DetectiveBoardComponent.MaxNameLength));

        await InteractUsing(PaperProto);
        await InteractUsing(PaperProto);
        var evidence = comp.Cases[0].Evidence;
        Assert.That(evidence, Has.Count.EqualTo(2));
        var first = evidence[0];
        var second = evidence[1];

        await SendBui(DetectiveBoardUiKey.Key, new DetectiveBoardStringMessage(second.Id, first.Id));
        await SendBui(DetectiveBoardUiKey.Key, new DetectiveBoardStringMessage(first.Id, first.Id));
        Assert.That(comp.Cases[0].Strings, Is.EquivalentTo(new[] { (first.Id, second.Id) }));

        await SendBui(DetectiveBoardUiKey.Key, new DetectiveBoardMoveMessage(first.Id, new Vector2(-50, 99999)));
        Assert.That(first.Position, Is.EqualTo(new Vector2(0, DetectiveBoardComponent.Size.Y)));
        await SendBui(DetectiveBoardUiKey.Key, new DetectiveBoardMoveMessage(first.Id, new Vector2(float.NaN, 5)));
        Assert.That(first.Position.X, Is.Zero);

        await SendBui(DetectiveBoardUiKey.Key, new DetectiveBoardUnpinMessage(first.Id));
        Assert.That(evidence, Has.Count.EqualTo(1));
        Assert.That(comp.Cases[0].Strings, Is.Empty);

        await SendBui(DetectiveBoardUiKey.Key, new DetectiveBoardRemoveCaseMessage(comp.Cases[0].Id));
        Assert.That(comp.Cases, Is.Empty);
        Assert.That(comp.Pinned.Count, Is.Zero);
    }

    [Test]
    [TestOf(typeof(DetectiveBoardSystem))]
    public async Task BoardComesOffTheWall()
    {
        await SpawnTarget("DetectiveBoard");
        await InteractUsing("Wrench");
        AssertDeleted();
        Assert.That(SEntMan.EntityQuery<MetaDataComponent>().Count(m => m.EntityPrototype?.ID == "DetectiveBoardFrame"), Is.EqualTo(1));
    }

    [Test]
    [TestOf(typeof(EvidenceBagSystem))]
    public async Task BagTakesEvidence()
    {
        await SpawnTarget(PaperProto);
        var paper = STarget!.Value;
        var bag = ToServer(await PlaceInHands("EvidenceBag"));

        await Interact();
        var comp = SEntMan.GetComponent<EvidenceBagComponent>(bag);
        Assert.That(comp.Contents.ContainedEntity, Is.EqualTo(paper));

        await UseInHand();
        Assert.That(comp.Contents.ContainedEntity, Is.Null);
    }

    [Test]
    [TestOf(typeof(DetectiveRevolverSystem))]
    public async Task RevolverTakesOneCaliber()
    {
        await SpawnTarget("WeaponRevolverDetective");
        var gun = STarget!.Value;
        var comp = SEntMan.GetComponent<DetectiveRevolverComponent>(gun);
        await Server.WaitPost(() => SGun.EmptyRevolver((gun, SEntMan.GetComponent<RevolverAmmoProviderComponent>(gun))));
        await RunTicks(2);

        await InteractUsing("CartridgeMagnum");
        Assert.That(CountRounds(gun), Is.Zero);
        await DeleteHeldEntity();
        await InteractUsing("Cartridge38Special");
        Assert.That(CountRounds(gun), Is.EqualTo(1));

        await InteractUsing("Screwdriver");
        Assert.That(comp.Modified, Is.False, "Changed the caliber of a loaded gun");

        await Server.WaitPost(() => SGun.EmptyRevolver((gun, SEntMan.GetComponent<RevolverAmmoProviderComponent>(gun))));
        await InteractUsing("Screwdriver");
        Assert.That(comp.Modified);
        await DeleteHeldEntity();

        await InteractUsing("Cartridge38Special");
        Assert.That(CountRounds(gun), Is.Zero);
        await DeleteHeldEntity();
        await InteractUsing("CartridgeMagnum");
        Assert.That(CountRounds(gun), Is.EqualTo(1));
    }

    private int CountRounds(EntityUid gun)
    {
        var ev = new GetAmmoCountEvent();
        SEntMan.EventBus.RaiseLocalEvent(gun, ref ev);
        return ev.Count;
    }

    [Test]
    [TestOf(typeof(BallisticsSystem))]
    public async Task GunsLeaveTheirOwnMarks()
    {
        await Server.WaitAssertion(() =>
        {
            var ballistics = SEntMan.System<BallisticsSystem>();
            var coords = SEntMan.GetCoordinates(TargetCoords);
            var first = SEntMan.SpawnEntity("WeaponRevolverDetective", coords);
            var second = SEntMan.SpawnEntity("WeaponRevolverDetective", coords);

            Assert.That(ballistics.GetSignature(first), Is.EqualTo(ballistics.GetSignature(first)));
            Assert.That(ballistics.GetSignature(first), Is.Not.EqualTo(ballistics.GetSignature(second)));
            Assert.That(SEntMan.GetComponent<GunSerialComponent>(first).Serial, Is.Not.Empty);
            Assert.That(SEntMan.GetComponent<GunSerialComponent>(first).Serial,
                Is.Not.EqualTo(SEntMan.GetComponent<GunSerialComponent>(second).Serial));
        });
    }

    [Test]
    [TestOf(typeof(TapeRecorderSystem))]
    public async Task RecorderRecordsSpeech()
    {
        var recorder = ToServer(await PlaceInHands("DetectiveTapeRecorder"));
        var comp = SEntMan.GetComponent<TapeRecorderComponent>(recorder);

        await UseInHand();
        Assert.That(comp.Mode, Is.EqualTo(TapeRecorderMode.Recording));

        await Server.WaitPost(() => SEntMan.System<ChatSystem>().TrySendInGameICMessage(SPlayer, "Przyznaje sie", InGameICChatType.Speak, false));
        await RunTicks(5);

        var tape = SEntMan.GetComponent<CassetteTapeComponent>(comp.TapeSlot.Item!.Value);
        Assert.That(tape.Lines, Has.Count.EqualTo(1));
        Assert.That(tape.Lines[0].Text, Does.Contain("Przyznaje"));

        await UseInHand();
        Assert.That(comp.Mode, Is.EqualTo(TapeRecorderMode.Idle));

        // The playback is heard by another recorder.
        await Drop();
        var second = ToServer(await PlaceInHands("DetectiveTapeRecorder"));
        await UseInHand();
        await Server.WaitPost(() =>
        {
            var verbs = SEntMan.System<SharedVerbSystem>().GetLocalVerbs(recorder, SPlayer, typeof(AlternativeVerb));
            var play = Server.ResolveDependency<ILocalizationManager>().GetString("tape-recorder-verb-play");
            verbs.First(verb => verb.Text == play).Act!.Invoke();
        });
        await RunSeconds(3);

        var copy = SEntMan.GetComponent<CassetteTapeComponent>(SEntMan.GetComponent<TapeRecorderComponent>(second).TapeSlot.Item!.Value);
        Assert.That(copy.Lines, Has.Count.EqualTo(1));
        Assert.That(copy.Lines[0].Text, Does.Contain("Przyznaje"));
    }

    [Test]
    [TestOf(typeof(SpyBugSystem))]
    public async Task GlassesTuneToBug()
    {
        await SpawnTarget("SpyPenCase");
        var bug = SEntMan.GetComponent<SpyBugComponent>(STarget!.Value);
        var glasses = ToServer(await PlaceInHands("ClothingEyesGlassesSpy"));
        var receiver = SEntMan.GetComponent<SpyReceiverComponent>(glasses);
        Assert.That(receiver.Frequency, Is.Not.EqualTo(bug.Frequency));

        await Interact();
        Assert.That(receiver.Frequency, Is.EqualTo(bug.Frequency));
        Assert.That(HandSys.IsHolding(SPlayer, glasses), "Put the glasses away instead");
    }

    [Test]
    [TestOf(typeof(EvidenceBagSystem))]
    public async Task BagRefusesCreatures()
    {
        await SpawnTarget("MobMouse");
        var bag = ToServer(await PlaceInHands("EvidenceBag"));

        await Interact();
        Assert.That(SEntMan.GetComponent<EvidenceBagComponent>(bag).Contents.ContainedEntity, Is.Null);
    }

    [Test]
    [TestOf(typeof(BallisticsSystem))]
    public async Task RevolverLeavesEvidence()
    {
        var gun = ToServer(await PlaceInHands("WeaponRevolverDetective"));
        await RunSeconds(2); // Guns have a cooldown when picked up.
        await AttemptShoot(TargetCoords);
        await RunTicks(2);

        var signature = SEntMan.System<BallisticsSystem>().GetSignature(gun);
        var marked = SEntMan.GetComponent<RevolverAmmoProviderComponent>(gun).AmmoSlots
            .Where(slot => SEntMan.TryGetComponent(slot, out BallisticTraceComponent trace) && trace.Casing)
            .Select(slot => SEntMan.GetComponent<BallisticTraceComponent>(slot!.Value).Signature)
            .ToList();
        Assert.That(marked, Is.EqualTo(new[] { signature }));
        Assert.That(SEntMan.GetComponent<ForensicTracesComponent>(gun).GunshotResidue, Has.Count.EqualTo(1));
        Assert.That(SEntMan.GetComponent<ForensicTracesComponent>(SPlayer).GunshotResidue, Has.Count.EqualTo(1));
    }

    [Test]
    [TestOf(typeof(LatentBloodSystem))]
    public async Task FreshBloodInOldPuddle()
    {
        EntityUid puddle = default;
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.System<SharedPuddleSystem>().TrySpillAt(MapData.GridCoords, new Solution("Milk", 10), out puddle, sound: false));
        });
        await RunSeconds(5);

        await Server.WaitAssertion(() =>
        {
            var latent = SEntMan.System<LatentBloodSystem>();
            Assert.That(latent.TryGetSpillTime(puddle, Dna, out var before));

            var blood = new Solution();
            blood.AddReagent(new ReagentId("Blood", [new DnaData { DNA = Dna }]), 5);
            Assert.That(SEntMan.System<SharedPuddleSystem>().TrySpillAt(MapData.GridCoords, blood, out var same, sound: false));
            Assert.That(same, Is.EqualTo(puddle));
            Assert.That(latent.TryGetSpillTime(puddle, Dna, out var after));
            Assert.That((after - before).TotalSeconds, Is.GreaterThan(4));
        });
    }

    [Test]
    [TestOf(typeof(ForensicTracesSystem))]
    public async Task CleaningKeepsLatentBlood()
    {
        await SpawnTarget("Crowbar");
        var item = STarget!.Value;
        const string residue = "TESTRESIDUE";

        await Server.WaitPost(() =>
        {
            // Without the event about leaving evidence, as wall stains and washing machines do.
            var forensics = SEntMan.EnsureComponent<ForensicsComponent>(item);
            forensics.DNAs.Add(Dna);
            forensics.Fingerprints.Add("TESTPRINT");
            forensics.Residues.Add(residue);
            var left = new ForensicEvidenceLeftEvent(residue);
            SEntMan.EventBus.RaiseLocalEvent(item, ref left);
        });

        // Clicking with a rag wipes, it has nothing to soak up here.
        await InteractUsing("RagItem");

        var after = SEntMan.GetComponent<ForensicsComponent>(item);
        Assert.That(after.DNAs, Does.Not.Contain(Dna));
        Assert.That(after.Fingerprints, Does.Not.Contain("TESTPRINT"));
        var traces = SEntMan.GetComponent<ForensicTracesComponent>(item);
        Assert.That(traces.LatentDnas, Does.Contain(Dna));
        Assert.That(traces.LeftAt.Keys, Does.Contain(residue), "The earlier residue lost its age");
    }

    [Test]
    [TestOf(typeof(AutopsySystem))]
    public async Task AutopsyListsWounds()
    {
        await SpawnTarget("MobHuman");
        var body = STarget!.Value;

        await Server.WaitAssertion(() =>
        {
            var weapon = SEntMan.SpawnEntity("Crowbar", SEntMan.GetCoordinates(TargetCoords));
            SEntMan.System<MetaDataSystem>().SetEntityName(weapon, "crowbar [bold]");
            var attacked = new AttackedEvent(weapon, SPlayer, SEntMan.GetCoordinates(TargetCoords));
            SEntMan.EventBus.RaiseLocalEvent(body, attacked);
            var damage = new DamageSpecifier();
            damage.DamageDict.Add("Blunt", 30);
            SEntMan.System<DamageableSystem>().TryChangeDamage(body, damage, true);
            SEntMan.System<MobStateSystem>().ChangeMobState(body, MobState.Dead);

            Assert.That(SEntMan.System<WoundLogSystem>().GetTimeOfDeath(body), Is.Not.Null);
            var report = SEntMan.System<AutopsySystem>().BuildReport(body, SPlayer);
            Assert.That(report, Does.Contain(FormattedMessage.EscapeText("crowbar [bold]")), "A label brought its markup into the report");
            Assert.That(report, Does.Contain(Server.ResolveDependency<ILocalizationManager>().GetString("wound-log-kind-blunt")));
        });
    }

    [Test]
    [TestOf(typeof(CrimeSceneSystem))]
    public async Task BarriersGoOutTogether()
    {
        var projector = ToServer(await PlaceInHands("CrimeBarrierProjector"));
        var comp = SEntMan.GetComponent<CrimeBarrierProjectorComponent>(projector);

        await Interact(null, TargetCoords);
        Assert.That(comp.Barriers, Has.Count.EqualTo(1));
        var barrier = comp.Barriers[0];

        await UseInHand();
        await RunTicks(2);
        Assert.That(comp.Barriers, Is.Empty);
        Assert.That(SEntMan.Deleted(barrier));
    }

    [Test]
    [TestOf(typeof(NoirVisionSystem))]
    public async Task NoirEndsWithTheHat()
    {
        EntityUid detective = default;
        await Server.WaitAssertion(() =>
        {
            var inventory = SEntMan.System<InventorySystem>();
            var coords = SEntMan.GetCoordinates(PlayerCoords);
            var hat = SEntMan.SpawnEntity("ClothingHeadHatFedoraDetective", coords);
            detective = SEntMan.SpawnEntity("MobHuman", coords);

            // At round start the clothes come before the mind.
            Assert.That(inventory.TryEquip(detective, hat, "head", force: true));
            Assert.That(SEntMan.GetComponent<DetectiveHatComponent>(hat).ActionEntity, Is.Not.Null, "No action without a job yet");
            SEntMan.EventBus.RaiseLocalEvent(hat, new ToggleNoirVisionEvent { Performer = detective });
            Assert.That(SEntMan.HasComponent<NoirVisionComponent>(detective), Is.False, "Works for everyone");

            var minds = SEntMan.System<SharedMindSystem>();
            var mind = minds.CreateMind(null);
            minds.TransferTo(mind, detective);
            SEntMan.System<SharedRoleSystem>().MindAddJobRole(mind, silent: true, jobPrototype: "Detective");

            SEntMan.EventBus.RaiseLocalEvent(hat, new ToggleNoirVisionEvent { Performer = detective });
            Assert.That(SEntMan.HasComponent<NoirVisionComponent>(detective));
            Assert.That(inventory.TryUnequip(detective, "head", force: true));
        });
        await RunTicks(2);
        Assert.That(SEntMan.HasComponent<NoirVisionComponent>(detective), Is.False);
    }
}
