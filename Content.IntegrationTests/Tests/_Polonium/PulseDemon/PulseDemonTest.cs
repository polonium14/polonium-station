#nullable enable
#pragma warning disable RA0002
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Server._Polonium.PulseDemon;
using Content.Server.GameTicking;
using Content.Server.Power.Components;
using Content.Server.Store.Systems;
using Content.Server.SurveillanceCamera;
using Content.Shared._Polonium.PulseDemon;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Actions.Events;
using Content.Shared.Body;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Doors.Components;
using Content.Shared.Doors.Systems;
using Content.Shared.Electrocution;
using Content.Shared.Emag.Components;
using Content.Shared.Emp;
using Content.Shared.Eye;
using Content.Shared.FixedPoint;
using Content.Shared.GameTicking.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Mind;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Objectives.Systems;
using Content.Shared.Power.Components;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Roles;
using Content.Shared.Store;
using Content.Shared.Store.Components;
using Content.Shared.Verbs;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.PulseDemon;

/// <summary>
/// The demon lives on a row of tiles with a low voltage cable from 0 to <see cref="LastCable"/>, powered by an APC.
/// </summary>
[TestOf(typeof(PulseDemonSystem))]
public sealed class PulseDemonTest : PeopleTestBase
{
    private const int LastCable = 7;
    private const float ApcTile = 3f;

    private static readonly ProtoId<DamageTypePrototype> Blunt = "Blunt";
    private static readonly EntProtoId Rule = "PulseDemonSpawn";

    private EntityUid _demon;
    private EntityUid _mind;
    private EntityUid _apc;

    private PulseDemonSystem System => SEntMan.System<PulseDemonSystem>();
    private PulseDemonComponent Comp => SComp<PulseDemonComponent>(_demon);
    private Entity<PulseDemonComponent> Demon => (_demon, Comp);

    private async Task Setup()
    {
        var sessions = await SetupRow(14, 1);
        await Server.WaitAssertion(() =>
        {
            for (var x = 0; x <= LastCable; x++)
            {
                SSpawnAtPosition("CableApcExtension", Tile(x));
            }

            _apc = SSpawnAtPosition("APCBasic", Tile(ApcTile));
            SetCharge(_apc, 50_000f);
        });

        // The power network has to come up before a demon can live on it.
        await RunTicksSync(30);
        await Server.WaitAssertion(() =>
        {
            _demon = SSpawnAtPosition("MobPulseDemon", Tile(1));
            _mind = GiveMind(_demon, "demon", sessions[0]);
            SEntMan.System<SharedRoleSystem>().MindAddRole(_mind, "MindRolePulseDemon");
        });
        await RunTicksSync(5);
    }

    /// <summary>
    /// Puts the demon into the APC and makes that APC its own.
    /// </summary>
    private async Task Hijack()
    {
        await Server.WaitAssertion(() =>
        {
            Comp.HijackTime = TimeSpan.FromSeconds(0.5);
            MoveTo(_demon, ApcTile);
        });
        await RunSeconds(1.5f);
        Assert.That(Comp.HijackedApcs, Does.Contain(_apc));
    }

    private void SetCharge(EntityUid uid, float charge)
    {
        SEntMan.System<SharedBatterySystem>().SetCharge((uid, null), charge);
    }

    private float GetCharge(EntityUid uid)
    {
        return SEntMan.System<SharedBatterySystem>().GetCharge((uid, null));
    }

    private void Hurt(EntityUid uid, int amount)
    {
        SEntMan.System<DamageableSystem>().TryChangeDamage(uid, new DamageSpecifier(SProtoMan.Index(Blunt), amount), true);
    }

    private FixedPoint2 Damage(EntityUid uid)
    {
        return SEntMan.System<DamageableSystem>().GetTotalDamage(uid);
    }

    private void Buy(ProtoId<ListingPrototype> listing)
    {
        SEntMan.EventBus.RaiseLocalEvent(_demon, new StoreBuyListingMessage(listing, null) { Actor = _demon });
    }

    private void GiveApcs(int amount)
    {
        var currency = new Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2> { [Comp.Currency] = amount };
        SEntMan.System<StoreSystem>().TryAddCurrency(currency, _demon);
    }

    /// <summary>
    /// Buys an ability and gives enough charge for using it.
    /// </summary>
    private void Learn(ProtoId<ListingPrototype> listing)
    {
        GiveApcs(10);
        Buy(listing);
        Comp.BaseMaxCharge = 2_000_000f;
        Comp.Charge = 1_000_000f;
    }

    private EntityUid Action(EntProtoId id)
    {
        return SComp<ActionsComponent>(_demon).Actions.Single(action => SComp<MetaDataComponent>(action).EntityPrototype?.ID == id.Id);
    }

    private bool UseAt(EntProtoId id, EntityCoordinates target)
    {
        var actions = SEntMan.System<SharedActionsSystem>();
        var action = Action(id);
        var attempt = new ActionAttemptEvent(_demon, null);
        SEntMan.EventBus.RaiseLocalEvent(action, ref attempt);
        if (attempt.Cancelled || !actions.ValidateWorldTarget(_demon, target, (action, SComp<WorldTargetActionComponent>(action))))
            return false;

        var ev = (WorldTargetActionEvent) actions.GetEvent(action)!;
        ev.Target = target;
        ev.Handled = false;
        actions.PerformAction(_demon, (action, SComp<ActionComponent>(action)), ev);
        return ev.Handled;
    }

    private float X(EntityUid uid)
    {
        return SComp<TransformComponent>(uid).LocalPosition.X;
    }

    [Test]
    public async Task StaysInCables()
    {
        await Setup();
        await Server.WaitAssertion(() => SComp<InputMoverComponent>(_demon).HeldMoveButtons = MoveButtons.Right);
        await RunSeconds(3);
        Assert.That(X(_demon), Is.InRange(LastCable + 0.5f, LastCable + 1f), "It didn't run to the end of the cable and stop there");

        await Server.WaitAssertion(() => SComp<InputMoverComponent>(_demon).HeldMoveButtons = MoveButtons.Up);
        await RunSeconds(1);
        Assert.That(SComp<TransformComponent>(_demon).LocalPosition.Y, Is.InRange(0f, 1f), "It left the cable sideways");

        await Server.WaitAssertion(() =>
        {
            Assert.That(Use(_demon, "ActionPulseDemonToggleSelfSustain"), Is.True);
            SComp<InputMoverComponent>(_demon).HeldMoveButtons = MoveButtons.Right;
        });
        await RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(X(_demon), Is.InRange(LastCable + 1.5f, LastCable + 1f + 2f * Comp.OffCableSpeed + 0.5f), "It should crawl outside of the cables");
            Assert.That(Use(_demon, "ActionPulseDemonToggleSelfSustain"), Is.False, "Turning it off here would kill it");
            Assert.That(Damage(_demon), Is.GreaterThan(FixedPoint2.Zero), "Crawling costs health");

            // Nothing but space behind the last tile.
            SComp<InputMoverComponent>(_demon).HeldMoveButtons = MoveButtons.Right;
            Comp.OffCableSpeed = 6f;
        });
        await RunSeconds(1.5f);
        Assert.That(X(_demon), Is.InRange(12f, 14f), "It went into space");
    }

    [Test]
    public async Task FeedsOnPower()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Assert.That(Comp.Hidden, Is.False, "Nothing covers the cables here");
            Hurt(_demon, 40);
            Comp.HealthRegen = 5f;
        });

        // In a cable it only heals to the half.
        await RunSeconds(12);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Damage(_demon), Is.EqualTo(FixedPoint2.New(25)));
            Comp.HijackTime = TimeSpan.FromMinutes(5);
            Comp.Charge = 10_000f;
            Comp.HealthRegen = 20f;
            MoveTo(_demon, ApcTile);
        });

        await RunSeconds(5);
        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(Comp.Machine, Is.EqualTo(_apc));
                Assert.That(Comp.Hidden, Is.True);
                Assert.That(Damage(_demon), Is.EqualTo(FixedPoint2.Zero));
                Assert.That(Comp.Charge, Is.GreaterThanOrEqualTo(30_000f));
                Assert.That(GetCharge(_apc), Is.LessThan(31_000f));
                Assert.That(SComp<PulseDemonRoleComponent>(Role()).Drained, Is.EqualTo(Comp.Charge - 10_000f).Within(1f));
            });

            Assert.That(Use(_demon, "ActionPulseDemonToggleDrain"), Is.True);
        });

        var charge = Comp.Charge;
        await RunSeconds(3);
        Assert.That(Comp.Charge, Is.EqualTo(charge), "It doesn't drain when told not to");
    }

    private EntityUid Role()
    {
        Assert.That(SEntMan.System<SharedRoleSystem>().MindHasRole<PulseDemonRoleComponent>(_mind, out var role), Is.True);
        return role!.Value;
    }

    [Test]
    public async Task StarvesWithoutPower()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            SetCharge(_apc, 0f);
            // Nothing charges the APC here.
            Assert.That(Damage(_demon), Is.EqualTo(FixedPoint2.Zero));
        });
        await RunSeconds(5);
        Assert.That(Damage(_demon), Is.InRange(FixedPoint2.New(5), FixedPoint2.New(15)));
    }

    [Test]
    public async Task LivesInBusyNetwork()
    {
        await Setup();
        EntityUid hungry = default;
        await Server.WaitAssertion(() =>
        {
            hungry = SSpawnAtPosition("MobPulseDemon", Tile(5));
            SComp<PowerConsumerComponent>(hungry).DrawRate = 1_000_000f;
            Hurt(_demon, 40);
        });
        await RunSeconds(5);
        await Server.WaitAssertion(() =>
        {
            var consumer = SComp<PowerConsumerComponent>(_demon);
            Assert.That(consumer.ReceivedPower, Is.LessThan(consumer.DrawRate / 2f));
            Assert.That(Damage(_demon), Is.LessThan(FixedPoint2.New(40)), "There is enough power, even though others want more of it");
        });
    }

    [Test]
    public async Task DiesWhenItsCableIsCut()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Assert.That(Comp.Cable, Is.Not.Null);
            SEntMan.DeleteEntity(Comp.Cable);
        });
        await RunSeconds(2.5f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.Deleted(_demon), Is.True);

            var pacemakers = SEntMan.EntityQueryEnumerator<PulsePacemakerComponent>();
            Assert.That(pacemakers.MoveNext(out _, out _), Is.True, "It leaves its heart");
        });
    }

    [Test]
    public async Task DiesFromEmpWithAnother()
    {
        await Setup();
        EntityUid battery = default;
        await Server.WaitAssertion(() =>
        {
            battery = SSpawnAtPosition("PowerCellMedium", Tile(2));
            Assert.That(GetCharge(battery), Is.GreaterThan(0f));
            Hurt(_demon, 40);
            SEntMan.System<SharedEmpSystem>().EmpPulse(Tile(1), 0.4f, 1000f, TimeSpan.FromSeconds(1));
        });
        await RunTicksSync(3);
        Assert.That(SEntMan.Deleted(_demon), Is.True);
        Assert.That(GetCharge(battery), Is.EqualTo(0f), "The EMP it died with should reach further than the one that killed it");
    }

    [Test]
    public async Task DropsHeartOutsideOfWalls()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            SSpawnAtPosition("WallSolid", Tile(ApcTile));
            Hurt(_demon, 40);
            MoveTo(_demon, ApcTile);
        });
        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Comp.Hidden, Is.True);
            SEntMan.System<SharedEmpSystem>().EmpPulse(Tile(ApcTile), 0.4f, 1000f, TimeSpan.FromSeconds(1));

            var pacemakers = SEntMan.EntityQueryEnumerator<PulsePacemakerComponent>();
            Assert.That(pacemakers.MoveNext(out var heart, out _), Is.True);
            Assert.That((int) X(heart), Is.AnyOf((int) ApcTile - 1, (int) ApcTile + 1));
        });
    }

    [Test]
    public async Task StopsWatchingWithoutPlayer()
    {
        await Setup();
        await Server.WaitAssertion(() => SSpawnAtPosition("SurveillanceCameraEngineering", Tile(5)));
        await RunSeconds(1);
        await Hijack();
        await Server.WaitAssertion(() =>
        {
            Assert.That(Use(_demon, "ActionPulseDemonCamera"), Is.True);
            Assert.That(Comp.Camera, Is.Not.Null);

            var session = SComp<ActorComponent>(_demon).PlayerSession;
            var camera = Comp.Camera!.Value;
            Assert.That(session.ViewSubscriptions, Does.Contain(camera));
            Server.PlayerMan.SetAttachedEntity(session, null);
            Assert.That(session.ViewSubscriptions, Does.Not.Contain(camera));
            Assert.That(Comp.Camera, Is.Null);
            Assert.That(SComp<EyeComponent>(_demon).Target, Is.Null);
        });
    }

    [Test]
    public async Task EventEndsWithoutPoweredCables()
    {
        await SetupRow(3, 1);
        EntityUid rule = default;
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.System<ServerGameTicker>().StartGameRule(Rule, out var started), Is.True);
            rule = started!.Value;
        });
        await RunTicksSync(2);
        Assert.That(SEntMan.HasComponent<GameRuleComponent>(rule), Is.False);
    }

    [Test]
    public async Task HidesFromEverythingButEmp()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<VisibilityComponent>(_demon).Layer, Is.EqualTo((ushort) VisibilityFlags.Normal));
            Comp.HijackTime = TimeSpan.FromMinutes(5);
            MoveTo(_demon, ApcTile);
        });
        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<VisibilityComponent>(_demon).Layer, Is.EqualTo((ushort) VisibilityFlags.PulseDemon));
            Hurt(_demon, 40);
            Assert.That(Damage(_demon), Is.EqualTo(FixedPoint2.Zero));

            SEntMan.System<SharedEmpSystem>().EmpPulse(Tile(ApcTile), 1f, 1000f, TimeSpan.FromSeconds(1));
            Assert.That(Damage(_demon), Is.EqualTo(FixedPoint2.New(17)));
        });
        await RunSeconds(4);
        Assert.That(Damage(_demon), Is.EqualTo(FixedPoint2.New(17)), "An EMP stops it from healing");
    }

    [Test]
    public async Task HijacksAndControls()
    {
        await Setup();
        EntityUid door = default;
        EntityUid camera = default;
        await Server.WaitAssertion(() =>
        {
            door = SSpawnAtPosition("AirlockSecurity", Tile(6));
            camera = SSpawnAtPosition("SurveillanceCameraEngineering", Tile(5));
        });
        await RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<ApcPowerReceiverComponent>(door).Powered, Is.True);
            Assert.That(System.IsControlled(Demon, door), Is.False);
        });

        var capacity = System.GetMaxCharge(Demon);
        await Hijack();
        await Server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(SComp<PulseDemonHijackedApcComponent>(_apc).Demon, Is.EqualTo(_demon));
                Assert.That(System.GetMaxCharge(Demon), Is.EqualTo(capacity + Comp.MaxChargePerApc));
                Assert.That(SComp<StoreComponent>(_demon).Balance[Comp.Currency], Is.EqualTo(FixedPoint2.New(1)));
                Assert.That(System.IsControlled(Demon, door), Is.True);
            });

            // By hand from afar, without any access card.
            SEntMan.System<SharedInteractionSystem>().UserInteraction(_demon, Tile(6), door);
            Assert.That(SComp<DoorComponent>(door).State, Is.EqualTo(DoorState.Opening));

            var verbs = SEntMan.System<SharedVerbSystem>().GetLocalVerbs(door, _demon, typeof(AlternativeVerb));
            var bolt = verbs.Single(verb => verb.Text == Loc("pulse-demon-verb-bolt"));
            bolt.Act!();
            Assert.That(SComp<DoorBoltComponent>(door).BoltsDown, Is.True);

            Assert.That(Use(_demon, "ActionPulseDemonCamera"), Is.True);
            Assert.That(SComp<EyeComponent>(_demon).Target, Is.EqualTo(camera));
            MoveTo(_demon, 1);
        });

        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(System.IsControlled(Demon, door), Is.False);
            Assert.That(SComp<EyeComponent>(_demon).Target, Is.Null, "It can't watch cameras from outside of the APC");
            Assert.That(Use(_demon, "ActionPulseDemonCamera"), Is.False);

            // The objective remembers the APC even when it is gone.
            SEntMan.DeleteEntity(_apc);
            Assert.That(Comp.HijackedApcs, Is.Empty);
            Assert.That(System.GetMaxCharge(Demon), Is.EqualTo(capacity));
            Assert.That(SComp<PulseDemonRoleComponent>(Role()).HijackedApcs, Is.EqualTo(1));
        });
    }

    private string Loc(string key)
    {
        return Server.ResolveDependency<Robust.Shared.Localization.ILocalizationManager>().GetString(key);
    }

    [Test]
    public async Task HijackNeedsItToStay()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Comp.HijackTime = TimeSpan.FromSeconds(1);
            MoveTo(_demon, ApcTile);
        });
        await RunSeconds(0.5f);
        await Server.WaitAssertion(() => MoveTo(_demon, 1));
        await RunSeconds(1.5f);
        Assert.That(Comp.HijackedApcs, Is.Empty);
    }

    [Test]
    public async Task HopsOnlyToCables()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            GiveApcs(10);
            Buy("PulseDemonCableHop");
            Assert.That(UseAt("ActionPulseDemonCableHop", Tile(6)), Is.False, "It has too little charge");

            Learn("PulseDemonCableHop");
            Assert.That(UseAt("ActionPulseDemonCableHop", Tile(LastCable + 2)), Is.False, "There is no cable");
            Assert.That(UseAt("ActionPulseDemonCableHop", Tile(6)), Is.True);
            Assert.That(X(_demon), Is.EqualTo(6.5f).Within(0.01f));
            Assert.That(Comp.Charge, Is.EqualTo(800_000f));
            Assert.That(Comp.RevealedUntil, Is.GreaterThan(SGameTiming.CurTime));
        });
    }

    [Test]
    public async Task TampersWithMachines()
    {
        await Setup();
        EntityUid door = default;
        EntityUid far = default;
        await Server.WaitAssertion(() =>
        {
            door = SSpawnAtPosition("AirlockSecurity", Tile(6));
            far = SSpawnAtPosition("AirlockSecurity", Tile(12));
        });
        await RunSeconds(1);
        await Hijack();
        await Server.WaitAssertion(() =>
        {
            Learn("PulseDemonEmag");
            Assert.That(Use(_demon, "ActionPulseDemonEmag", far), Is.False, "Another network");
            Assert.That(Use(_demon, "ActionPulseDemonEmag", door), Is.True);
            Assert.That(Comp.Hidden, Is.False, "Using it gives the demon away even in a machine");

            Learn("PulseDemonOverload");
            Assert.That(Use(_demon, "ActionPulseDemonOverload", door), Is.True);
            Assert.That(Comp.Charge, Is.EqualTo(500_000f));
        });

        await RunSeconds(4);
        Assert.That(SEntMan.Deleted(door), Is.False, "There is time to react");
        await RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.Deleted(door), Is.True);
            Assert.That(SEntMan.Deleted(_demon), Is.False);
        });
    }

    [Test]
    public async Task OverloadStopsWithoutPower()
    {
        await Setup();
        EntityUid door = default;
        EntityUid core = default;
        await Server.WaitAssertion(() =>
        {
            door = SSpawnAtPosition("AirlockSecurity", Tile(6));
            core = SSpawnAtPosition("PlayerStationAiEmpty", Tile(5));
        });
        await RunSeconds(1);
        await Hijack();
        await Server.WaitAssertion(() =>
        {
            Learn("PulseDemonOverload");
            Assert.That(System.IsPoweredByHijackedApc(Demon, core), Is.True);
            Assert.That(Use(_demon, "ActionPulseDemonOverload", core), Is.False, "It would kill the station AI for good");
            Assert.That(Use(_demon, "ActionPulseDemonOverload", door), Is.True);
            SComp<ApcPowerReceiverComponent>(door).PowerDisabled = true;
        });
        await RunSeconds(6);
        Assert.That(SEntMan.Deleted(door), Is.False);
        Assert.That(SEntMan.HasComponent<PulseDemonOverloadComponent>(door), Is.False);
    }

    [Test]
    public async Task ReachesFarSources()
    {
        await Setup();
        EntityUid smes = default;
        await Server.WaitAssertion(() => smes = SSpawnAtPosition("SMESBasic", Tile(9)));
        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Learn("PulseDemonRemoteDrain");
            var before = GetCharge(smes);
            Assert.That(before, Is.GreaterThan(1_000_000f));
            Assert.That(Use(_demon, "ActionPulseDemonRemoteDrain", smes), Is.True);
            Assert.That(before - GetCharge(smes), Is.EqualTo(500_000f).Within(100f));
            Assert.That(Comp.Charge, Is.EqualTo(1_450_000f).Within(100f));

            Learn("PulseDemonRemoteHijack");
            Comp.HijackTime = TimeSpan.FromSeconds(0.5);
            Assert.That(Use(_demon, "ActionPulseDemonRemoteHijack", _apc), Is.True);
        });
        await RunSeconds(1);
        Assert.That(Comp.HijackedApcs, Does.Contain(_apc));
    }

    [Test]
    public async Task BuysEveryUpgrade()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var listings = SProtoMan.EnumeratePrototypes<ListingPrototype>()
                .Where(listing => listing.Cost.ContainsKey(Comp.Currency))
                .OrderBy(listing => listing.ProductEvent != null)
                .ToList();
            Assert.That(listings, Is.Not.Empty);
            GiveApcs(1000);

            foreach (var listing in listings)
            {
                var stock = 0;
                while (stock < 20)
                {
                    var balance = SComp<StoreComponent>(_demon).Balance[Comp.Currency];
                    Buy(listing.ID);
                    if (SComp<StoreComponent>(_demon).Balance[Comp.Currency] == balance)
                        break;

                    stock++;
                }

                Assert.That(stock, Is.InRange(1, 5), listing.ID);
            }

            Assert.Multiple(() =>
            {
                Assert.That(Comp.HijackTime, Is.EqualTo(Comp.MinHijackTime));
                Assert.That(Comp.DrainPerCycle, Is.EqualTo(50_000f));
                Assert.That(Comp.HealthRegen, Is.EqualTo(10f));
                Assert.That(Comp.HealthLoss, Is.EqualTo(0f));
                Assert.That(Comp.CableChargePerCycle, Is.EqualTo(6_000f));
                Assert.That(Comp.BaseMaxCharge, Is.EqualTo(600_000f));
                Assert.That(Comp.OffCableSpeed, Is.EqualTo(3.6f).Within(0.01f));
                Assert.That(SEntMan.System<MobThresholdSystem>().TryGetDeadThreshold(_demon, out var health), Is.True);
                Assert.That(health!.Value.Float(), Is.EqualTo(168.75f).Within(0.1f));

                var overload = Action("ActionPulseDemonOverload");
                Assert.That(SComp<PulseDemonActionComponent>(overload).Level, Is.EqualTo(Comp.OverloadBreachLevel));
                Assert.That(SComp<ActionComponent>(overload).UseDelay!.Value.TotalSeconds, Is.EqualTo(60 / Math.Pow(1.5, 4)).Within(0.1));
            });
        });
    }

    [Test]
    public async Task ShocksThoseWhoTouchIt()
    {
        await Setup();
        EntityUid person = default;
        await Server.WaitAssertion(() => person = Human(2, "Person Personowski", null));
        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Comp.NextShock = TimeSpan.Zero;
            SEntMan.EventBus.RaiseLocalEvent(_demon, new InteractHandEvent(person, _demon));
            Assert.That(Damage(person), Is.GreaterThan(FixedPoint2.Zero));
        });

        await Server.WaitAssertion(() =>
        {
            var before = Damage(person);
            var gloves = SSpawnAtPosition("ClothingHandsGlovesColorYellow", Tile(2));
            Assert.That(SEntMan.System<InventorySystem>().TryEquip(person, gloves, "gloves", true, true), Is.True);
            Comp.NextShock = TimeSpan.Zero;
            SEntMan.EventBus.RaiseLocalEvent(_demon, new InteractHandEvent(person, _demon));
            Assert.That(Damage(person), Is.EqualTo(before), "Insulation protects");

            Learn("PulseDemonToggleStrongShocks");
            Assert.That(Use(_demon, "ActionPulseDemonToggleStrongShocks"), Is.True);
            Comp.NextShock = TimeSpan.Zero;
            SEntMan.EventBus.RaiseLocalEvent(_demon, new InteractHandEvent(person, _demon));
            Assert.That(Damage(person), Is.GreaterThan(before));
            Assert.That(Comp.Charge, Is.EqualTo(1_000_000f - Comp.StrongShockCost));
        });
    }

    [Test]
    public async Task SpeaksOnlyThroughIntercoms()
    {
        await Setup();
        EntityUid intercom = default;
        await Server.WaitAssertion(() => intercom = SSpawnAtPosition("Intercom", Tile(5)));
        await RunSeconds(1);
        await Server.WaitAssertion(() =>
        {
            var own = Listen(_demon);
            var machine = Listen(intercom);
            Say(_demon, "Hello");
            Assert.That(own(), Is.Empty);
            Assert.That(machine(), Is.Empty);
        });

        await Hijack();
        await Server.WaitAssertion(() =>
        {
            var own = Listen(_demon);
            var machine = Listen(intercom);
            Say(_demon, "Hello");
            Assert.That(own(), Is.Empty);
            Assert.That(machine(), Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task PacemakerProtectsAndCharges()
    {
        await Setup();
        EntityUid person = default;
        EntityUid pacemaker = default;
        EntityUid battery = default;
        await Server.WaitAssertion(() =>
        {
            person = Human(9, "Person Personowski", null);
            var heart = SComp<BodyComponent>(person).Organs!.ContainedEntities.First(organ => SComp<MetaDataComponent>(organ).EntityPrototype?.ID == "OrganHumanHeart");
            var containers = SEntMan.System<SharedContainerSystem>();
            var organs = SComp<BodyComponent>(person).Organs!;
            Assert.That(containers.Remove(heart, organs), Is.True);
            pacemaker = SSpawnAtPosition("OrganPulsePacemaker", Tile(9));
            Assert.That(containers.Insert(pacemaker, organs), Is.True);

            battery = SSpawnAtPosition("PowerCellMedium", Tile(9));
            SetCharge(battery, 0f);
            Assert.That(SEntMan.System<SharedHandsSystem>().TryPickupAnyHand(person, battery), Is.True);
        });
        await RunSeconds(3);
        await Server.WaitAssertion(() =>
        {
            Assert.That(GetCharge(battery), Is.GreaterThan(0f));
            var electrocution = SEntMan.System<SharedElectrocutionSystem>();
            Assert.That(electrocution.TryDoElectrocution(person, null, 10, TimeSpan.FromSeconds(1), true), Is.False);

            var containers = SEntMan.System<SharedContainerSystem>();
            containers.Remove(pacemaker, SComp<BodyComponent>(person).Organs!);
        });
        await RunTicksSync(3);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.System<SharedElectrocutionSystem>().TryDoElectrocution(person, null, 10, TimeSpan.FromSeconds(1), true), Is.True);
        });
    }
}
