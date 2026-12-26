using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._Polonium.Restaurant;
using Content.Shared._Polonium.Restaurant;
using Content.Shared.Buckle.Components;
using Content.Shared.Cargo.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.GameTicking;
using Content.Shared.Gravity;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Stacks;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.UnitTesting.Pool;

namespace Content.IntegrationTests.Tests._Polonium.Restaurant;

/// <summary>
/// Plays through visits of robot tourists.
/// </summary>
[TestFixture]
[TestOf(typeof(RestaurantSystem))]
public sealed class RestaurantTest : GameTest
{
    private const string Guest = "RestaurantTestGuest";
    private const string Drinker = "RestaurantTestDrinker";
    private const string ClothesEater = "RestaurantTestClothesEater";
    private const string Portal = "RestaurantTestPortal";
    private const string Terminal = "RestaurantTestTerminal";
    private const string Dish = "FoodBurgerPlain";
    private const string WrongDish = "FoodBurgerCheese";
    private const string Hat = "ClothingHeadHatChef";
    private const string Person = "MobHuman";
    private const int DishPrice = 21;
    private const int DrinkPrice = 9;
    private const int ClothesPrice = 60;

    /// <summary>
    /// Long enough to cross the test room, sit down and order.
    /// </summary>
    private const float SitDownTime = 12f;

    private static readonly ProtoId<DamageTypePrototype> Blunt = "Blunt";
    private static readonly Vector2i Table = new(3, 1);
    private static readonly Vector2i Chair = new(2, 1);

    // The venue invites nobody on its own, so only the guests a test brings come.
    [TestPrototypes]
    private const string Prototypes = @"
- type: restaurantVenue
  id: RestaurantTestVenue
  name: restaurant-venue-restaurant
  customers: {}

- type: restaurantOrder
  id: RestaurantTestDish
  price: 21
  item: FoodBurgerPlain

- type: restaurantOrder
  id: RestaurantTestDrink
  price: 9
  reagent: Beer

- type: restaurantOrder
  id: RestaurantTestClothes
  price: 60
  openerSlots:
    head: 1

- type: entity
  parent: TouristPortalRestaurant
  id: RestaurantTestPortal
  components:
  - type: RestaurantPortal
    venue: RestaurantTestVenue

- type: entity
  parent: TouristTerminalRestaurant
  id: RestaurantTestTerminal
  components:
  - type: RestaurantTerminal
    venue: RestaurantTestVenue

- type: restaurantCustomer
  id: RestaurantTestGuest
  entity: MobTouristAmerican
  unique: false
  names: TouristAmericanNames
  foundSeatLines: TouristAmericanFoundSeat
  noSeatLines: TouristAmericanNoSeat
  waitingLines: TouristAmericanWaiting
  happyLines: TouristAmericanHappy
  madLines: TouristAmericanMad
  wrongItemLine: tourist-american-wrong
  friendlyPullLine: tourist-american-pull
  firstWarningLine: tourist-american-first
  secondWarningLine: tourist-american-second
  selfDefenseLine: tourist-american-defense
  orders:
    RestaurantTestVenue:
      RestaurantTestDish: 1

- type: restaurantCustomer
  id: RestaurantTestDrinker
  entity: MobTouristAmerican
  unique: false
  names: TouristAmericanNames
  foundSeatLines: TouristAmericanFoundSeat
  noSeatLines: TouristAmericanNoSeat
  waitingLines: TouristAmericanWaiting
  happyLines: TouristAmericanHappy
  madLines: TouristAmericanMad
  wrongItemLine: tourist-american-wrong
  friendlyPullLine: tourist-american-pull
  firstWarningLine: tourist-american-first
  secondWarningLine: tourist-american-second
  selfDefenseLine: tourist-american-defense
  orders:
    RestaurantTestVenue:
      RestaurantTestDrink: 1

- type: restaurantCustomer
  id: RestaurantTestClothesEater
  entity: MobTouristAmerican
  unique: true
  names: TouristAmericanNames
  foundSeatLines: TouristAmericanFoundSeat
  noSeatLines: TouristAmericanNoSeat
  waitingLines: TouristAmericanWaiting
  happyLines: TouristAmericanHappy
  madLines: TouristAmericanMad
  wrongItemLine: tourist-american-wrong
  friendlyPullLine: tourist-american-pull
  firstWarningLine: tourist-american-first
  secondWarningLine: tourist-american-second
  selfDefenseLine: tourist-american-defense
  orders:
    RestaurantTestVenue:
      RestaurantTestClothes: 1
";

    private TestMapData _map = default!;
    private Entity<RestaurantPortalComponent> _portal;
    private EntityUid _terminal;
    private EntityUid _user;
    private RestaurantSystem _restaurant = default!;

    /// <summary>
    /// Lays out a small room: the portal in a corner and a table with a chair on each side.
    /// </summary>
    private async Task SetUpRoom(bool chairs = true, bool table = true)
    {
        _map = await Pair.CreateTestMap();
        await Server.WaitPost(() =>
        {
            _restaurant = Server.System<RestaurantSystem>();
            var maps = Server.System<SharedMapSystem>();
            for (var x = 0; x <= 5; x++)
            {
                for (var y = 0; y <= 3; y++)
                {
                    maps.SetTile(_map.Grid, new Vector2i(x, y), _map.Tile.Tile);
                }
            }

            // Without gravity the guests would drift off the small grid.
            var gravity = SEntMan.EnsureComponent<GravityComponent>(_map.Grid);
            gravity.Enabled = true;
            gravity.Inherent = true;
            SEntMan.Dirty(_map.Grid, gravity);

            var portal = SpawnMachine(Portal, new Vector2i(0, 0));
            _portal = (portal, SEntMan.GetComponent<RestaurantPortalComponent>(portal));
            _terminal = SpawnMachine(Terminal, new Vector2i(0, 3));
            _user = SEntMan.SpawnAtPosition(Person, At(new Vector2i(1, 3)));

            if (table)
                SEntMan.SpawnAtPosition("Table", At(Table));

            if (!chairs)
                return;

            SpawnChair(Chair, Direction.East);
            SpawnChair(new Vector2i(4, 1), Direction.West);
        });
        await RunTicksSync(5);
    }

    private EntityCoordinates At(Vector2i tile)
    {
        return Server.System<SharedMapSystem>().GridTileToLocal(_map.Grid, _map.Grid, tile);
    }

    private EntityUid SpawnMachine(string id, Vector2i tile)
    {
        var machine = SEntMan.SpawnAtPosition(id, At(tile));
        Server.System<SharedPowerReceiverSystem>().SetNeedsPower(machine, false);
        return machine;
    }

    private void SpawnChair(Vector2i tile, Direction direction)
    {
        var chair = SEntMan.SpawnAtPosition("Chair", At(tile));
        Server.System<SharedTransformSystem>().SetLocalRotation(chair, direction.ToAngle());
    }

    private async Task Open()
    {
        await Server.WaitAssertion(() =>
        {
            Assert.That(_restaurant.TryOpen(_portal, _user, out var error), Is.True, $"The venue didn't open: {error}");
        });
    }

    private async Task<Entity<RestaurantVisitComponent>> BringGuest(string kind, float wait = SitDownTime)
    {
        Entity<RestaurantVisitComponent> guest = default;
        await Server.WaitPost(() =>
        {
            var uid = _restaurant.SpawnGuest(_portal, kind);
            guest = (uid, SEntMan.GetComponent<RestaurantVisitComponent>(uid));
        });
        await RunSeconds(wait);
        return guest;
    }

    private async Task<EntityUid> Put(string id, Vector2i tile)
    {
        EntityUid item = default;
        await Server.WaitPost(() => item = SEntMan.SpawnAtPosition(id, At(tile)));
        return item;
    }

    private void Fill(EntityUid glass, string reagent, int amount)
    {
        var solutions = Server.System<SharedSolutionContainerSystem>();
        Assert.That(solutions.TryGetSolution(glass, "drink", out var solution), Is.True);
        Assert.That(solutions.TryAddReagent(solution.Value, reagent, amount), Is.True);
    }

    private void Hit(EntityUid guest)
    {
        var damage = new DamageSpecifier(SProtoMan.Index(Blunt), 5);
        Server.System<DamageableSystem>().TryChangeDamage(guest, damage, origin: _user);
    }

    private int CashOnMap()
    {
        var total = 0;
        var query = SEntMan.EntityQueryEnumerator<CashComponent, StackComponent>();
        while (query.MoveNext(out _, out _, out var stack))
        {
            total += stack.Count;
        }

        return total;
    }

    /// <summary>
    /// The guest sits on a chair at the table, turns down the wrong dish, pays for the right one and goes back.
    /// </summary>
    [Test]
    public async Task GuestSitsEatsPaysAndLeaves()
    {
        await SetUpRoom();
        await Open();
        Assert.That(_portal.Comp.Seats, Has.Count.EqualTo(2), "Each chair at the table should get a seat.");

        var guest = await BringGuest(Guest);
        Assert.That(guest.Comp.Status, Is.EqualTo(RestaurantCustomerStatus.WaitingForOrder));
        Assert.That(SEntMan.GetComponent<BuckleComponent>(guest).Buckled, Is.True, "The guest should sit on the chair.");
        Assert.That(SEntMan.GetComponent<RestaurantCustomerComponent>(guest).OrderItem?.Id, Is.EqualTo(Dish));

        var table = SEntMan.GetComponent<RestaurantSeatComponent>(guest.Comp.Seat!.Value).TableTile;
        Assert.That(table, Is.EqualTo(Table));

        var wrong = await Put(WrongDish, table);
        await RunSeconds(3);
        Assert.Multiple(() =>
        {
            Assert.That(SEntMan.Deleted(wrong), Is.False, "The wrong dish should stay.");
            Assert.That(guest.Comp.Refused, Does.Contain(wrong));
            Assert.That(_portal.Comp.Served, Is.Zero);
            Assert.That(CashOnMap(), Is.Zero);
        });

        var dish = await Put(Dish, table);
        await RunSeconds(2);
        Assert.Multiple(() =>
        {
            Assert.That(SEntMan.Deleted(dish), Is.True, "The guest should eat the dish.");
            Assert.That(_portal.Comp.Served, Is.EqualTo(1));
            Assert.That(_portal.Comp.Income, Is.EqualTo(DishPrice));
            Assert.That(CashOnMap(), Is.EqualTo(DishPrice));
        });

        await RunSeconds(15);
        Assert.Multiple(() =>
        {
            Assert.That(SEntMan.Deleted(guest), Is.True, "The guest should leave through the portal.");
            Assert.That(_portal.Comp.Guests, Is.Empty);
            Assert.That(_portal.Comp.Lost, Is.Zero);
            Assert.That(CashOnMap(), Is.EqualTo(DishPrice), "The guest pays once.");
        });
    }

    /// <summary>
    /// A drink has to be strong enough and there has to be enough of it. The glass stays.
    /// </summary>
    [Test]
    public async Task DrinkIsCheckedAndGlassStays()
    {
        await SetUpRoom();
        await Open();
        var guest = await BringGuest(Drinker);

        var small = await Put("DrinkGlass", Table);
        var diluted = await Put("DrinkGlass", Table);
        await Server.WaitAssertion(() =>
        {
            Fill(small, "Beer", 5);
            Fill(diluted, "Beer", 10);
            Fill(diluted, "Water", 20);
        });
        await RunSeconds(3);
        Assert.That(_portal.Comp.Served, Is.Zero, "Neither a sip nor a diluted beer is the order.");

        var good = await Put("DrinkGlass", Table);
        await Server.WaitAssertion(() => Fill(good, "Beer", 20));
        await RunSeconds(2);

        await Server.WaitAssertion(() =>
        {
            Assert.That(_portal.Comp.Served, Is.EqualTo(1));
            Assert.That(CashOnMap(), Is.EqualTo(DrinkPrice));
            Assert.That(SEntMan.Deleted(good), Is.False, "The glass should stay on the table.");
            Server.System<SharedSolutionContainerSystem>().TryGetSolution(good, "drink", out _, out var left);
            Assert.That(left!.Volume.Float(), Is.Zero, "The guest should drink everything.");
            Assert.That(guest.Comp.Status, Is.EqualTo(RestaurantCustomerStatus.Leaving));
        });
    }

    /// <summary>
    /// A dish can be handed over, but a mostly eaten one is refused.
    /// </summary>
    [Test]
    public async Task DishCanBeHandedOver()
    {
        await SetUpRoom();
        await Open();
        var guest = await BringGuest(Guest);

        await Server.WaitAssertion(() =>
        {
            var solutions = Server.System<SharedSolutionContainerSystem>();
            var eaten = SEntMan.SpawnAtPosition(Dish, At(new Vector2i(1, 2)));
            Assert.That(solutions.TryGetSolution(eaten, "food", out var solution, out var food), Is.True);
            solutions.SplitSolution(solution.Value, food.Volume * 0.5f);

            Give(eaten, guest);
            Assert.That(_portal.Comp.Served, Is.Zero, "Half of a dish isn't a dish.");

            Give(SEntMan.SpawnAtPosition(Dish, At(new Vector2i(1, 2))), guest);
            Assert.That(_portal.Comp.Served, Is.EqualTo(1));
            Assert.That(CashOnMap(), Is.EqualTo(DishPrice));

            // The guest already paid and is on its way out.
            Give(SEntMan.SpawnAtPosition(Dish, At(new Vector2i(1, 2))), guest);
            Assert.That(CashOnMap(), Is.EqualTo(DishPrice));
        });
    }

    private void Give(EntityUid item, EntityUid guest)
    {
        var ev = new InteractUsingEvent(_user, item, guest, SEntMan.GetComponent<TransformComponent>(guest).Coordinates);
        SEntMan.EventBus.RaiseLocalEvent(guest, ev);
    }

    /// <summary>
    /// The special guest wants what whoever opened the venue wears, and comes only once.
    /// </summary>
    [Test]
    public async Task ClothesEaterWantsTheOpenersHat()
    {
        await SetUpRoom();
        await Server.WaitAssertion(() =>
        {
            var hat = SEntMan.SpawnAtPosition(Hat, At(new Vector2i(1, 3)));
            Assert.That(Server.System<InventorySystem>().TryEquip(_user, hat, "head", force: true), Is.True);
        });
        await Open();

        var guest = await BringGuest(ClothesEater);
        Assert.That(SEntMan.GetComponent<RestaurantCustomerComponent>(guest).OrderItem?.Id, Is.EqualTo(Hat));
        Assert.That(_portal.Comp.UniqueSeen, Has.Count.EqualTo(1));

        await Put(Hat, Table);
        await RunSeconds(2);
        Assert.That(CashOnMap(), Is.EqualTo(ClothesPrice));
        Assert.That(Server.System<InventorySystem>().TryGetSlotEntity(_user, "head", out _), Is.True, "The worn hat isn't touched.");
    }

    /// <summary>
    /// With no chairs the guests stand at the table, and with nowhere to put the food the venue doesn't open.
    /// </summary>
    [Test]
    public async Task SeatsWithoutChairs()
    {
        await SetUpRoom(chairs: false);
        await Open();
        Assert.That(_portal.Comp.Seats, Has.Count.EqualTo(4), "Every free side of the table should get a seat.");

        var guest = await BringGuest(Guest);
        Assert.That(guest.Comp.Status, Is.EqualTo(RestaurantCustomerStatus.WaitingForOrder));

        await Put(Dish, Table);
        await RunSeconds(2);
        Assert.That(_portal.Comp.Served, Is.EqualTo(1));
    }

    [Test]
    public async Task EmptyRoomDoesNotOpen()
    {
        await SetUpRoom(chairs: false, table: false);
        await Server.WaitAssertion(() =>
        {
            Assert.That(_restaurant.TryOpen(_portal, _user, out var error), Is.False);
            Assert.That(error, Is.Not.Null);
            Assert.That(_portal.Comp.Open, Is.False);
        });
    }

    /// <summary>
    /// Closing sends the guests back, losing power makes them vanish, and neither leaves anything behind.
    /// </summary>
    [Test]
    public async Task ClosingAndPowerLossRemoveGuests()
    {
        await SetUpRoom();
        await Open();
        var guest = await BringGuest(Guest);

        await Server.WaitPost(() => _restaurant.Close(_portal, _user));
        Assert.That(guest.Comp.Status, Is.EqualTo(RestaurantCustomerStatus.Leaving));
        await RunSeconds(15);
        Assert.Multiple(() =>
        {
            Assert.That(SEntMan.Deleted(guest), Is.True, "The guest should walk back to the portal.");
            Assert.That(SEntMan.Count<RestaurantSeatComponent>(), Is.Zero, "The seat marks should be gone.");
            Assert.That(_portal.Comp.Lost, Is.EqualTo(1));
            Assert.That(CashOnMap(), Is.Zero);
        });

        await Open();
        guest = await BringGuest(Guest);
        await Server.WaitPost(() => Server.System<SharedPowerReceiverSystem>().SetNeedsPower(_portal, true));
        await RunTicksSync(5);
        Assert.Multiple(() =>
        {
            Assert.That(SEntMan.Deleted(guest), Is.True, "Without power the guest should vanish at once.");
            Assert.That(_portal.Comp.Open, Is.False);
            Assert.That(SEntMan.Count<RestaurantSeatComponent>(), Is.Zero);
        });
    }

    /// <summary>
    /// The end of the round and a destroyed portal clear the venue too.
    /// </summary>
    [Test]
    public async Task RoundEndAndDestroyedPortalRemoveGuests()
    {
        await SetUpRoom();
        await Open();
        var guest = await BringGuest(Guest, 2);

        await Server.WaitPost(() =>
        {
            SEntMan.EventBus.RaiseEvent(EventSource.Local, new GameRunLevelChangedEvent(GameRunLevel.InRound, GameRunLevel.PostRound));
        });
        await RunTicksSync(5);
        Assert.That(SEntMan.Deleted(guest), Is.True);
        Assert.That(_portal.Comp.Open, Is.False);

        await Open();
        guest = await BringGuest(Guest, 2);
        await Server.WaitPost(() => SEntMan.DeleteEntity(_portal));
        await RunTicksSync(5);
        Assert.That(SEntMan.Deleted(guest), Is.True);
        Assert.That(SEntMan.Count<RestaurantSeatComponent>(), Is.Zero);
    }

    /// <summary>
    /// Neither a second portal nor reopening the venue brings more guests.
    /// </summary>
    [Test]
    public async Task GuestsCannotBeMultiplied()
    {
        await SetUpRoom();
        await Open();

        Entity<RestaurantPortalComponent> second = default;
        await Server.WaitAssertion(() =>
        {
            var uid = SpawnMachine(Portal, new Vector2i(5, 3));
            second = (uid, SEntMan.GetComponent<RestaurantPortalComponent>(uid));
            Assert.That(_restaurant.TryOpen(second, _user, out _), Is.False);
        });

        // The first guest is due after 4 seconds, the next one no sooner than 80 seconds later.
        await RunSeconds(6);
        var next = _portal.Comp.NextGuest;
        Assert.That(next, Is.GreaterThan(Server.ResolveDependency<IGameTiming>().CurTime + TimeSpan.FromSeconds(60)));

        await Server.WaitPost(() => _restaurant.Close(_portal, _user));
        await Open();
        Assert.That(_portal.Comp.NextGuest, Is.EqualTo(next));

        await Server.WaitAssertion(() =>
        {
            _restaurant.Close(_portal, _user);
            Assert.That(_restaurant.TryOpen(second, _user, out _), Is.True);
            Assert.That(second.Comp.NextGuest, Is.EqualTo(next), "Another portal shouldn't bring a guest sooner either.");
        });
    }

    /// <summary>
    /// The terminal listens only to people with access.
    /// </summary>
    [Test]
    public async Task TerminalNeedsAccess()
    {
        await SetUpRoom();
        await Server.WaitAssertion(() =>
        {
            Press();
            Assert.That(_portal.Comp.Open, Is.False, "Without access nothing should happen.");

            var card = SEntMan.SpawnAtPosition("ChefIDCard", At(new Vector2i(1, 3)));
            Assert.That(Server.System<InventorySystem>().TryEquip(_user, card, "id", force: true), Is.True);

            Press();
            Assert.That(_portal.Comp.Open, Is.True);
            Assert.That(_portal.Comp.OpenedBy, Is.EqualTo(_user));
        });
    }

    private void Press()
    {
        var message = new RestaurantTerminalSetOpenMessage(true) { Actor = _user, UiKey = RestaurantTerminalUiKey.Key };
        SEntMan.EventBus.RaiseLocalEvent(_terminal, (object) message);
    }

    /// <summary>
    /// The third time someone bothers a guest, it fights back. A stranger can't drag it either.
    /// </summary>
    [Test]
    public async Task GuestDefendsItself()
    {
        await SetUpRoom();
        await Open();
        var guest = await BringGuest(Guest);

        await Server.WaitAssertion(() =>
        {
            // The guest picks either chair, and only someone within reach can pull it.
            var beside = SEntMan.GetComponent<TransformComponent>(guest).Coordinates.Offset(new Vector2(0, 1));
            Server.System<SharedTransformSystem>().SetCoordinates(_user, beside);
            Assert.That(Server.System<PullingSystem>().TryStartPull(_user, guest), Is.False, "Only the staff may pull the guest.");
            Assert.That(_portal.Comp.Warnings.GetValueOrDefault(_user), Is.EqualTo(1));

            // Hits right after a warning are the same offence.
            Hit(guest);
            Assert.That(_portal.Comp.Warnings.GetValueOrDefault(_user), Is.EqualTo(1));
        });

        await RunSeconds(2.5f);
        await Server.WaitPost(() => Hit(guest));
        Assert.That(guest.Comp.FightTarget, Is.Null, "The second time is only a warning.");

        await RunSeconds(2.5f);
        await Server.WaitPost(() => Hit(guest));
        Assert.That(guest.Comp.FightTarget, Is.EqualTo(_user));

        await RunSeconds(8);
        Assert.That(Server.System<DamageableSystem>().GetTotalDamage(_user).Float(), Is.Positive, "The guest should hit back.");
    }
}
