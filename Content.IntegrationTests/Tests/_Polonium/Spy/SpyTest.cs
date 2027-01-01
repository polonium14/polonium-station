#nullable enable
#pragma warning disable RA0002
using System.Collections.Generic;
using System.Linq;
using Content.Server._Polonium.Photography;
using Content.Server._Polonium.Spy;
using Content.Server.Station.Systems;
using Content.Shared._Polonium.Spy;
using Content.Shared._Shitmed.Body;
using Content.Shared.Antag;
using Content.Shared.Body;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Mind;
using Content.Shared.Objectives.Components;
using Content.Shared.PDA;
using Content.Shared.Roles;
using Content.Shared.Station.Components;
using Content.Shared.Stunnable;
using Content.Shared.Verbs;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Spy;

[TestOf(typeof(SpyUplinkSystem))]
public sealed class SpyTest : PeopleTestBase
{
    private const string Item = "ForensicScanner";
    private static readonly EntProtoId Pda = "PassengerPDA";

    private ICommonSession[] _sessions = default!;
    private EntityUid _spy;
    private EntityUid _other;
    private EntityUid _crew;
    private EntityUid _pda;
    private Entity<SpyRuleComponent> _rule;

    private SpyUplinkSystem Uplinks => SEntMan.System<SpyUplinkSystem>();
    private SpyRuleSystem Rules => SEntMan.System<SpyRuleSystem>();
    private SpyUplinkComponent Uplink => SComp<SpyUplinkComponent>(_pda);

    /// <summary>
    /// A station with a security beacon on the left, a medical one on the right, a spy and two people without the role.
    /// </summary>
    private async Task Setup()
    {
        _sessions = await SetupRow(20, 3);
        await Server.WaitPost(() =>
        {
            var station = SEntMan.Spawn(null, MapCoordinates.Nullspace);
            SEntMan.AddComponent<StationDataComponent>(station);
            SEntMan.System<ServerStationSystem>().AddGridToStation(station, Grid);
            Spawn("DefaultStationBeaconSecurity", 0);
            Spawn("DefaultStationBeaconMedical", 19);

            _spy = Crew(3, "Spy Spyowski", _sessions[0], "Passenger");
            _crew = Crew(5, "Crew Crewowski", _sessions[1], "SecurityOfficer");
            _other = Crew(7, "Other Otherowski", _sessions[2], "MedicalDoctor");
            SEntMan.System<InventorySystem>().TryGetSlotEntity(_spy, "id", out var pda);
            _pda = pda!.Value;
            MakeSpy(_sessions[0]);
        });
        await RunTicksSync(5);
        await Server.WaitPost(() => _rule.Comp.Bounties.Clear());
    }

    private EntityUid Crew(float x, string name, ICommonSession session, ProtoId<JobPrototype> job)
    {
        var person = Human(x, name, session);
        SEntMan.System<SharedRoleSystem>().MindAddJobRole(MindOf(person), silent: true, jobPrototype: job);
        var pda = Spawn(Pda, x);
        Assert.That(SEntMan.System<InventorySystem>().TryEquip(person, pda, "id", true, true), Is.True);
        return person;
    }

    private void MakeSpy(ICommonSession session)
    {
        SEntMan.System<AntagSelectionSystem>().ForceMakeAntag<SpyRuleComponent>(session, "Spy", "Spy");
        var query = SEntMan.EntityQueryEnumerator<SpyRuleComponent>();
        Assert.That(query.MoveNext(out var uid, out var comp), Is.True);
        _rule = (uid, comp!);
    }

    private EntityUid Spawn(EntProtoId proto, float x)
    {
        return SSpawnAtPosition(proto, Tile(x));
    }

    private EntityUid MindOf(EntityUid uid)
    {
        return Minds.GetMind(uid)!.Value;
    }

    /// <summary>
    /// Kinds of bounties draw their target at random, so this tries until the wanted one comes up.
    /// </summary>
    private SpyBounty AddBounty(ProtoId<SpyBountyPrototype> kind, Func<SpyBounty, bool>? wanted = null)
    {
        for (var i = 0; i < 500; i++)
        {
            if (!Rules.TryAddBounty(_rule, SProtoMan.Index(kind)))
                continue;

            var bounty = _rule.Comp.Bounties[^1];
            if (wanted == null || wanted(bounty))
                return bounty;

            _rule.Comp.Bounties.Remove(bounty);
        }

        Assert.Fail($"Bounty {kind} was never drawn");
        return default!;
    }

    private bool Scan(EntityUid target, EntityUid? user = null, EntityUid? pda = null)
    {
        var uplink = pda ?? _pda;
        user ??= _spy;
        Hold(user.Value, uplink);
        return Uplinks.TryScan((uplink, SComp<SpyUplinkComponent>(uplink)), user.Value, target);
    }

    private void Hold(EntityUid user, EntityUid uplink)
    {
        var hands = SEntMan.System<SharedHandsSystem>();
        if (!hands.IsHolding(user, uplink))
        {
            SEntMan.System<InventorySystem>().TryUnequip(user, "id", true, true);
            Assert.That(hands.TryForcePickupAnyHand(user, uplink, checkActionBlocker: false), Is.True);
        }

        Assert.That(hands.TrySelect(user, uplink), Is.True);
    }

    private Task FinishScan(SpyBounty bounty)
    {
        return RunSeconds((float) bounty.Proto.ScanTime.TotalSeconds + 0.5f);
    }

    [Test]
    public async Task RoleComesWithUplinkAndObjectives()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Assert.That(Uplinks.TryGetSpy(_spy, out var role, out var rule), Is.True);
            Assert.That(rule!.Value.Owner, Is.EqualTo(_rule.Owner));
            Assert.That(role!.Value.Comp.Uplink, Is.EqualTo(_pda));
            Assert.That(Uplink.OwnerMind, Is.EqualTo(MindOf(_spy)));

            // The rule itself starts minutes later.
            Assert.That(_rule.Comp.Refreshes, Is.EqualTo(1), "The first spy has to wait for a list");

            var objectives = SComp<MindComponent>(MindOf(_spy)).Objectives;
            Assert.That(objectives, Has.Count.GreaterThanOrEqualTo(2));
            var flavor = objectives.Where(uid => SEntMan.HasComponent<SpyFlavorObjectiveComponent>(uid)).ToList();
            Assert.That(flavor, Is.Not.Empty);
            foreach (var objective in flavor)
            {
                var title = SComp<MetaDataComponent>(objective).EntityName;
                Assert.That(title, Does.Not.Contain("spy-objective").And.Not.Contain("{"));
            }

            // Only people who may open it find out that the PDA is an uplink.
            Assert.That(CanSee(_sessions[0]), Is.True);
            Assert.That(CanSee(_sessions[1]), Is.False);
            Uplink.Rewards.Add("UplinkEmag");
            Assert.That(CanSee(_sessions[1]), Is.True);
        });
    }

    private bool CanSee(ICommonSession session)
    {
        return SEntMan.CanGetComponentState(SEntMan.EventBus, Uplink, session);
    }

    [Test]
    public async Task ListKeepsItsShape()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            for (var x = 0; x < 20; x++)
            {
                Spawn(x % 2 == 0 ? "ComputerComms" : "ComputerId", x);
                Spawn(x % 2 == 0 ? "KitchenMicrowave" : "ChemDispenser", x);
            }

            foreach (var item in new[] { Item, "BoxFolderQmClipboard", "Hypospray", "HandTeleporter", "FireAxe", "Bible", "CaptainIDCard", "WeaponAntiqueLaser" })
                Spawn(item, 1);

            _rule.Comp.Refreshes = 0;
            for (var refresh = 0; refresh < 4; refresh++)
            {
                Rules.Refresh(_rule);
                var bounties = _rule.Comp.Bounties;
                var hard = bounties.Count(bounty => bounty.Proto.Difficulty == SpyBountyDifficulty.Hard);
                Assert.That(hard, Is.LessThanOrEqualTo(Math.Min(refresh, 2)));
                Assert.That(bounties, Has.Count.LessThanOrEqualTo(8));
                Assert.That(bounties, Is.Not.Empty);
                Assert.That(bounties.SelectMany(bounty => bounty.Keys), Is.Unique);
                Assert.That(bounties.Select(bounty => bounty.Reward).Where(reward => reward != _rule.Comp.FallbackReward), Is.Unique);
                Assert.That(bounties.All(bounty => bounty.PersonMind != MindOf(_spy)), "A lone spy got a bounty on themselves");
            }
        });
    }

    [Test]
    public async Task RewardPoolCoversEveryDifficulty()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            _rule.Comp.RewardPool = null;
            Rules.Refresh(_rule);
            var pool = _rule.Comp.RewardPool!;
            foreach (var (difficulty, range) in _rule.Comp.RewardPrices)
            {
                var count = pool.Count(pair => pair.Value >= range.Min && pair.Value <= range.Max);
                Assert.That(count, Is.GreaterThanOrEqualTo(5), $"Too few {difficulty} rewards");
            }

            Assert.That(pool.Keys.Select(id => id.Id), Has.No.Member("UplinkPistol9mmMagazine"), "Ammunition came before its gun");
            Assert.That(pool.Keys.Select(id => id.Id), Has.No.Member("UplinkReinforcementRadioSyndicate"));
        });
    }

    [Test]
    public async Task ItemIsTakenAndPaidFor()
    {
        await Setup();
        SpyBounty bounty = default!;
        EntityUid item = default;
        await Server.WaitAssertion(() =>
        {
            item = Spawn(Item, 3);
            bounty = AddBounty("EasyItem", drawn => drawn.Group == "ForensicScanner");
            Assert.That(Scan(Spawn("Crowbar", 3)), Is.False, "Something that is not on the list was scanned");
            Assert.That(Scan(item), Is.True);
            Assert.That(SEntMan.HasComponent<SpyScannerComponent>(_pda), Is.True);
        });

        await FinishScan(bounty);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.Deleted(item), Is.True);
            Assert.That(SEntMan.HasComponent<SpyScannerComponent>(_pda), Is.False);
            Assert.That(bounty.Claimed, Is.True);
            Assert.That(Uplink.Rewards, Is.EqualTo(new[] { bounty.Reward }));

            // The same bounty does not pay twice.
            Assert.That(Scan(Spawn(Item, 3)), Is.False);

            var message = new SpyUplinkCollectMessage("UplinkEmag") { Actor = _spy };
            if (bounty.Reward != "UplinkEmag")
            {
                SEntMan.EventBus.RaiseLocalEvent(_pda, message);
                Assert.That(Uplink.Rewards, Has.Count.EqualTo(1), "A reward that was not earned was given out");
            }

            message = new SpyUplinkCollectMessage(bounty.Reward) { Actor = _spy };
            SEntMan.EventBus.RaiseLocalEvent(_pda, message);
            SEntMan.EventBus.RaiseLocalEvent(_pda, message);
            Assert.That(Uplink.Rewards, Is.Empty);

            var product = SProtoMan.Index(bounty.Reward).ProductEntity;
            var given = SEntMan.EntityQuery<MetaDataComponent>().Count(meta => meta.EntityPrototype?.ID == product?.Id);
            Assert.That(given, Is.EqualTo(1));
        });
    }

    /// <summary>
    /// Containers use up every click with an item, even one that does not fit inside.
    /// </summary>
    [Test]
    public async Task ClickingContainerScansIt()
    {
        await Setup();
        SpyBounty bounty = default!;
        EntityUid clipboard = default;
        await Server.WaitAssertion(() =>
        {
            clipboard = Spawn("BoxFolderQmClipboard", 3);
            Hold(_spy, _pda);
            Click();
            Assert.That(SEntMan.HasComponent<SpyScannerComponent>(_pda), Is.False);

            bounty = AddBounty("EasyItem", drawn => drawn.Group == "BoxFolderQmClipboard");
            Click();
            Assert.That(SEntMan.HasComponent<SpyScannerComponent>(_pda), Is.True);
            Click();
            Assert.That(SEntMan.System<SharedHandsSystem>().IsHolding(_spy, _pda), Is.True);
        });

        await FinishScan(bounty);
        await Server.WaitAssertion(() =>
        {
            Assert.That(bounty.Claimed, Is.True);
            Assert.That(SEntMan.EntityExists(clipboard), Is.False);
        });

        void Click()
        {
            SEntMan.System<SharedInteractionSystem>().InteractUsing(_spy, _pda, clipboard, SComp<TransformComponent>(clipboard).Coordinates);
        }
    }

    [Test]
    public async Task UplinkWorksAfterItsUserVanishes()
    {
        await Setup();
        SpyBounty bounty = default!;
        await Server.WaitAssertion(() =>
        {
            MakeSpy(_sessions[2]);
            Assert.That(SEntMan.System<SharedUserInterfaceSystem>().HasUi(Spawn(Pda, 7), SpyUplinkUiKey.Key), Is.True,
                "Only uplinks have the interface, which gives them away to clients");

            _rule.Comp.Bounties.Clear();
            Spawn(Item, 3);
            bounty = AddBounty("EasyItem", drawn => drawn.Group == "ForensicScanner");
            Assert.That(Scan(Spawn(Item, 3)), Is.True);
            SEntMan.System<SharedHandsSystem>().TryDrop(_spy, _pda, checkActionBlocker: false);
            SEntMan.DeleteEntity(_spy);
        });

        await FinishScan(bounty);
        await Server.WaitAssertion(() =>
        {
            Assert.That(bounty.Claimed, Is.False);
            MoveTo(_other, 3);
            Assert.That(Scan(Spawn(Item, 3), _other), Is.True);
        });
    }

    [Test]
    public async Task OnlyTheFasterSpyIsPaid()
    {
        await Setup();
        SpyBounty bounty = default!;
        EntityUid otherPda = default;
        await Server.WaitAssertion(() =>
        {
            MakeSpy(_sessions[2]);
            SEntMan.System<InventorySystem>().TryGetSlotEntity(_other, "id", out var pda);
            otherPda = pda!.Value;
            MoveTo(_other, 4);
            _rule.Comp.Bounties.Clear();

            var first = Spawn(Item, 3);
            var second = Spawn(Item, 4);
            bounty = AddBounty("EasyItem", drawn => drawn.Group == "ForensicScanner");
            Assert.That(Scan(first), Is.True);
            Assert.That(Scan(second, _other, otherPda), Is.True);
        });

        await FinishScan(bounty);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Uplink.Rewards.Count + SComp<SpyUplinkComponent>(otherPda).Rewards.Count, Is.EqualTo(1));
            Assert.That(SEntMan.EntityQuery<StealTargetComponent>().Count(steal => steal.StealGroup.Contains("ForensicScanner")), Is.EqualTo(1));
        });
    }

    [Test]
    public async Task PeopleHaveToBeHelpless([Values("ArmLeft", "Liver")] string category)
    {
        await Setup();
        SpyBounty bounty = default!;
        await Server.WaitAssertion(() =>
        {
            MoveTo(_crew, 3);
            bounty = AddBounty("MediumOrgan", drawn =>
                drawn.Person == _crew && SComp<OrganComponent>(drawn.Entities.Single()).Category == category);
            Assert.That(Scan(_crew), Is.False, "Someone who can defend themselves was scanned");
            Assert.That(Scan(_other), Is.False);

            SEntMan.System<SharedStunSystem>().TryUpdateParalyzeDuration(_crew, TimeSpan.FromMinutes(1));
            Assert.That(Scan(_crew), Is.True);
        });

        await FinishScan(bounty);
        await Server.WaitAssertion(() =>
        {
            Assert.That(bounty.Claimed, Is.True);
            Assert.That(SEntMan.Deleted(bounty.Entities.Single()), Is.True);
            Assert.That(LimbTargetMap.TryGetOrganByCategory(SEntMan, SComp<BodyComponent>(_crew), category, out _), Is.False);
            Assert.That(SEntMan.HasComponent<StunnedComponent>(_crew), Is.True);

            if (category == "ArmLeft")
            {
                Assert.That(LimbTargetMap.TryGetOrganByCategory(SEntMan, SComp<BodyComponent>(_crew), "HandLeft", out _), Is.False);
                var loose = SEntMan.EntityQuery<OrganComponent>().Where(organ => organ.Body == null).ToList();
                Assert.That(loose, Is.Empty, "A part of the arm was left behind");
            }
        });
    }

    [Test]
    public async Task PdaIsTakenWithoutTheCard()
    {
        await Setup();
        SpyBounty bounty = default!;
        EntityUid? card = null;
        await Server.WaitAssertion(() =>
        {
            bounty = AddBounty("MediumPda", drawn => drawn.Person == _crew);
            var pda = bounty.Entities.Single();
            card = SComp<PdaComponent>(pda).ContainedId;
            Assert.That(card, Is.Not.Null);

            // Lying around, it can be scanned directly.
            Assert.That(SEntMan.System<InventorySystem>().TryUnequip(_crew, "id", true, true), Is.True);
            SEntMan.System<SharedTransformSystem>().SetCoordinates(pda, Tile(3));
            Assert.That(Scan(pda), Is.True);
        });

        await FinishScan(bounty);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.Deleted(bounty.Entities.Single()), Is.True);
            Assert.That(SEntMan.Deleted(card), Is.False, "The card was deleted together with the PDA");
        });
    }

    [Test]
    public async Task MachineHasToComeFromTheRightPlace()
    {
        await Setup();
        SpyBounty bounty = default!;
        EntityUid near = default;
        EntityUid person = default;
        await Server.WaitAssertion(() =>
        {
            near = Spawn("CryoPod", 2);
            var far = Spawn("CryoPod", 17);
            bounty = AddBounty("MediumMachine", drawn => drawn.Entities.Contains(near));
            Assert.That(bounty.Entities, Is.EqualTo(new[] { near }));

            SEntMan.System<SharedTransformSystem>().SetCoordinates(far, Tile(4));
            Assert.That(Scan(far), Is.False, "A machine from another department counted");

            person = SpawnInPod(near);
            Assert.That(Scan(near), Is.True);
        });

        await FinishScan(bounty);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.Deleted(near), Is.True);
            Assert.That(SEntMan.Deleted(person), Is.False, "The patient was deleted together with the pod");
        });
    }

    private EntityUid SpawnInPod(EntityUid pod)
    {
        var containers = SEntMan.System<Robust.Shared.Containers.SharedContainerSystem>();
        Assert.That(containers.TryGetContainer(pod, "scanner-body", out var container), Is.True);
        Assert.That(containers.Insert(_other, container!, force: true), Is.True);
        return _other;
    }

    [Test]
    public async Task PhotographHasToShowTheRightScene()
    {
        await Setup();
        SpyBounty bounty = default!;
        EntityUid photo = default;
        await Server.WaitAssertion(() =>
        {
            bounty = AddBounty("MediumPhoto", drawn => drawn.Person == _crew);
            Assert.That(bounty.PhotoBeacon, Is.EqualTo((EntProtoId) "DefaultStationBeaconSecurity"));

            Assert.That(Scan(Spawn("PoloniumPhotograph", 3)), Is.False, "A copy without facts counted");
            Assert.That(Scan(Photo(_other, true, "DefaultStationBeaconSecurity")), Is.False);
            Assert.That(Scan(Photo(_crew, false, "DefaultStationBeaconSecurity")), Is.False);
            Assert.That(Scan(Photo(_crew, true, "DefaultStationBeaconMedical")), Is.False);

            // The brig is a part of security.
            photo = Photo(_crew, true, "DefaultStationBeaconBrig");
            Assert.That(Scan(photo), Is.True);
        });

        await FinishScan(bounty);
        await Server.WaitAssertion(() =>
        {
            Assert.That(bounty.Claimed, Is.True);
            Assert.That(SEntMan.Deleted(photo), Is.True);
            Assert.That(SEntMan.Deleted(_crew), Is.False);
        });
    }

    private EntityUid Photo(EntityUid subject, bool alive, EntProtoId beacon)
    {
        var photo = Spawn("PoloniumPhotograph", 3);
        SEntMan.AddComponent(photo, new PhotographSubjectComponent { Subject = subject, Alive = alive, Beacon = beacon });
        return photo;
    }

    [Test]
    public async Task DepartmentIsKeptFromItsOwnThings()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Spawn("Emitter", 3);
            // Bounties for the same place are never on one list.
            Spawn("MobMedibot", 17);
            AddBounty("MediumEmitter");
            MakeSpy(_sessions[2]);
            var emitter = _rule.Comp.Bounties.Single(bounty => bounty.Proto.ID == "MediumEmitter");
            Assert.That(Rules.IsBlocked(emitter, MindOf(_other)), Is.False);

            var bot = AddBounty("EasyBot");
            Assert.That(Rules.IsBlocked(bot, MindOf(_other)), Is.True);
            Assert.That(Rules.IsBlocked(bot, MindOf(_spy)), Is.False);
        });
    }

    [Test]
    public async Task UplinkMovesToAnotherPda()
    {
        await Setup();
        EntityUid pda = default;
        await Server.WaitAssertion(() =>
        {
            pda = Spawn(Pda, 3);
            Uplink.Rewards.Add("UplinkEmag");

            var verbs = SEntMan.System<SharedVerbSystem>();
            const string text = "spy-uplink-verb-make";
            Assert.That(verbs.GetLocalVerbs(pda, _other, typeof(Verb), force: true).Any(verb => verb.Text == Loc.GetString(text)), Is.False);
            var make = verbs.GetLocalVerbs(pda, _spy, typeof(Verb), force: true).Single(verb => verb.Text == Loc.GetString(text));
            make.Act!.Invoke();
        });

        await RunSeconds((float) _rule.Comp.MakeUplinkTime.TotalSeconds + 1);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<SpyUplinkComponent>(pda).OwnerMind, Is.EqualTo(MindOf(_spy)));
            Assert.That(Uplink.OwnerMind, Is.Null);
            Assert.That(Uplink.Rewards, Has.Count.EqualTo(1), "The reward was lost with the old PDA");

            SEntMan.EventBus.RaiseLocalEvent(_pda, new SpyUplinkCollectMessage("UplinkEmag") { Actor = _other });
        });

        await RunTicksSync(2);
        await Server.WaitAssertion(() => Assert.That(SEntMan.HasComponent<SpyUplinkComponent>(_pda), Is.False));
    }

    [Test]
    public async Task ClaimedWeaponUnlocksItsAmmunition()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Spawn(Item, 3);
            var bounty = AddBounty("EasyItem", drawn => drawn.Group == "ForensicScanner");
            bounty.Reward = "UplinkPistolViper";
            Assert.That(Uplinks.TryGetSpy(_spy, out var role, out _), Is.True);
            Rules.Claim(_rule, bounty, role!.Value);
            Assert.That(_rule.Comp.RewardPool!.Keys.Select(id => id.Id), Has.Member("UplinkPistol9mmMagazine"));
        });
    }
}
