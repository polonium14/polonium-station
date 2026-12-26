#nullable enable
#pragma warning disable RA0002
using System.Collections.Generic;
using System.Linq;
using Content.Client._Polonium.Chat;
using Content.Client.UserInterface.Systems.Chat;
using Content.IntegrationTests.Fixtures;
using Content.Server._Polonium.GunDeathmatch;
using Content.Server._Polonium.Voting;
using Content.Server.GameTicking;
using Content.Server.Ghost;
using Content.Server.Maps;
using Content.Server.Voting.Managers;
using Content.Shared.NPC;
using Content.Shared._Polonium.GunDeathmatch;
using Content.Shared.CCVar;
using Content.Shared.Chat;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.GameTicking;
using Content.Shared.GameTicking.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory;
using Content.Shared.Item;
using Content.Shared.Maps;
using Content.Shared.Mind;
using Content.Shared.Mobs.Systems;
using Content.Shared.Station.Systems;
using Content.Shared.Voting;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Systems;
using Content.Shared.Wieldable.Components;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests._Polonium.GunDeathmatch;

[TestFixture]
public sealed class GunDeathmatchTest : GameTest
{
    private const int Players = 4;
    private static readonly EntProtoId Rule = "GunDeathmatch";

    public override PoolSettings PoolSettings => new()
    {
        Dirty = true,
        DummyTicker = false,
        Connected = true,
        InLobby = true,
        // The default map is empty and has a single spawn point.
        Map = "dm01-entryway",
    };

    private GunDeathmatchRuleComponent _rule = default!;
    private GunDeathmatchMatchComponent _match = default!;
    private GunDeathmatchLadderPrototype _ladder = default!;
    private List<GunDeathmatchContestant> _contestants = [];

    private DamageableSystem Damage => SEntMan.System<DamageableSystem>();
    private MobStateSystem MobState => SEntMan.System<MobStateSystem>();
    private SharedGunSystem Gun => SEntMan.System<SharedGunSystem>();
    private SharedHandsSystem Hands => SEntMan.System<SharedHandsSystem>();
    private IVoteManager Votes => Server.ResolveDependency<IVoteManager>();

    private async Task StartMatch(bool bots = false)
    {
        await Server.AddDummySessions(Players - 1);
        await Pair.RunTicksSync(10);

        var ticker = SEntMan.System<ServerGameTicker>();
        ticker.ToggleReadyAll(true);
        await Pair.WaitCommand("forcepreset GunDeathmatch");
        await Pair.RunTicksSync(10);
        Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.InRound));

        await Server.WaitPost(() =>
        {
            var query = SEntMan.EntityQueryEnumerator<GunDeathmatchRuleComponent, GunDeathmatchMatchComponent>();
            Assert.That(query.MoveNext(out _rule!, out _match!));
            _ladder = SProtoMan.Index(_match.Ladder);
            _contestants = _rule.Contestants.Values.Where(contestant => contestant.Bot == null).ToList();
            if (bots)
                return;

            _rule.Places = 0;
            _rule.NextUpkeep = TimeSpan.Zero;
        });
        await Pair.RunTicksSync(2);

        Assert.That(_contestants, Has.Count.EqualTo(Players));
    }

    private async Task SetLevel(GunDeathmatchContestant contestant, int level)
    {
        await Server.WaitPost(() =>
        {
            contestant.Level = level;
            contestant.Points = 0;
            SEntMan.GetComponent<GunDeathmatchBodyComponent>(contestant.Body!.Value).NeedsWeapon = true;
        });
        await Pair.RunTicksSync(2);
    }

    private void Hurt(GunDeathmatchContestant victim, GunDeathmatchContestant? attacker, int amount)
    {
        SEntMan.GetComponent<GunDeathmatchFighterComponent>(victim.Body!.Value).ProtectedUntil = TimeSpan.Zero;
        Damage.TryChangeDamage(victim.Body.Value, new DamageSpecifier { DamageDict = { ["Slash"] = amount } }, true, origin: attacker?.Body);
    }

    private void Stab(GunDeathmatchContestant victim, GunDeathmatchContestant attacker, int amount)
    {
        var weapon = Hands.GetActiveItem(attacker.Body!.Value)!.Value;
        SEntMan.EventBus.RaiseLocalEvent(victim.Body!.Value,
            new AttackedEvent(weapon, attacker.Body.Value, SEntMan.GetComponent<TransformComponent>(victim.Body.Value).Coordinates));
        Hurt(victim, attacker, amount);
    }

    private int GetRounds(EntityUid weapon)
    {
        return SEntMan.TryGetComponent<RevolverAmmoProviderComponent>(weapon, out var revolver)
            ? revolver.Chambers.Count(loaded => loaded == true)
            : Gun.GetAmmoCount(weapon);
    }

    private async Task Respawn()
    {
        await Pair.RunSeconds((float) _rule.RespawnDelay.TotalSeconds + 0.5f);
    }

    [Test]
    public async Task EveryoneStartsEqualAndReadyToShoot()
    {
        await StartMatch();
        // A weapon cannot shoot the moment it is taken into the hand.
        await Pair.RunTicksSync(15);
        await Server.WaitAssertion(() =>
        {
            var inventory = SEntMan.System<InventorySystem>();
            Assert.That(_match.Weapons, Has.Count.EqualTo(_ladder.LastLevel));
            for (var level = 1; level <= _ladder.LastLevel; level++)
                Assert.That(_ladder.GetStep(level).Weapons, Does.Contain(_match.Weapons[level - 1]));

            foreach (var contestant in _contestants)
            {
                var body = contestant.Body!.Value;
                Assert.That(MobState.IsAlive(body));
                Assert.That(SEntMan.System<MobThresholdSystem>().TryGetDeadThreshold(body, out var threshold));
                Assert.That(threshold!.Value.Float(), Is.EqualTo(100f));

                var fighter = SEntMan.GetComponent<GunDeathmatchFighterComponent>(body);
                Assert.That(fighter.Level, Is.EqualTo(1));

                Assert.That(inventory.TryGetSlotEntity(body, "id", out _) && inventory.TryGetSlotEntity(body, "belt", out _));
                Assert.That(inventory.TryUnequip(body, "id"), Is.False, "The PDA stays on");

                var before = Damage.GetTotalDamage(body);
                Damage.TryChangeDamage(body, new DamageSpecifier { DamageDict = { ["Slash"] = 10 } }, true);
                Assert.That(Damage.GetTotalDamage(body), Is.EqualTo(before), "A fresh body is protected");

                var weapon = Hands.GetActiveItem(body)!.Value;
                Assert.That(Gun.AttemptShoot(body, (weapon, SEntMan.GetComponent<GunComponent>(weapon)),
                    SEntMan.GetComponent<TransformComponent>(body).Coordinates.Offset(new System.Numerics.Vector2(0, 2))));
                Assert.That(fighter.ProtectedUntil, Is.EqualTo(TimeSpan.Zero), "Shooting ends the protection");
            }
        });
    }

    [TestCase(1, 3)]
    [TestCase(4, 6)]
    [TestCase(7, 15)]
    public async Task EveryWeaponOfTheLadderWorks(int first, int last)
    {
        await StartMatch();
        var contestant = _contestants[0];

        for (var level = first; level <= Math.Min(last, _ladder.LastLevel); level++)
        foreach (var drawn in _ladder.GetStep(level).Weapons)
        {
            await Server.WaitPost(() => _match.Weapons[level - 1] = drawn);
            await SetLevel(contestant, level);
            var step = _ladder.GetStep(level);
            var body = contestant.Body!.Value;
            var weapon = EntityUid.Invalid;
            var ammo = 0;

            await Server.WaitAssertion(() =>
            {
                Assert.That(Hands.TryGetActiveItem(body, out var held), $"Level {level} has nothing in hand");
                weapon = held!.Value;
                Assert.That(SEntMan.GetComponent<MetaDataComponent>(weapon).EntityPrototype?.ID, Is.EqualTo(drawn.Id));
                Assert.That(SEntMan.GetComponent<GunDeathmatchWeaponComponent>(weapon).Knife, Is.EqualTo(level != _ladder.LastLevel));

                if (SEntMan.TryGetComponent<WieldableComponent>(weapon, out var wieldable))
                    Assert.That(wieldable.Wielded, $"{drawn} is not wielded");
            });

            if (!SEntMan.TryGetComponent<GunComponent>(weapon, out var gun))
                continue;

            await Server.WaitPost(() => ammo = GetRounds(weapon));
            Assert.That(ammo, Is.GreaterThan(0), $"{drawn} comes empty");

            for (var i = 0; i < ammo * 3 && GetRounds(weapon) > 0; i++)
            {
                await Server.WaitPost(() =>
                {
                    // Next to a wall the blasts of a whole magazine add up, a single one must not kill.
                    Damage.SetAllDamage(body, 0);
                    Gun.AttemptShoot(body, (weapon, gun),
                        SEntMan.GetComponent<TransformComponent>(body).Coordinates.Offset(new System.Numerics.Vector2(0, 5)));
                });
                await Pair.RunTicksSync((int) MathF.Ceiling(Server.Timing.TickRate / gun.FireRateModified) + 1);
            }

            await Server.WaitAssertion(() => Assert.That(GetRounds(weapon), Is.Zero, $"{drawn} does not shoot"));
            Assert.That(MobState.IsAlive(body), $"One shot of {drawn} kills the shooter");

            await Pair.RunSeconds((float) step.ReloadTime.TotalSeconds + 0.5f);
            await Server.WaitAssertion(() =>
            {
                Assert.That(Hands.TryGetActiveItem(body, out var held));
                // A new gun may have a round in the chamber on top of a full magazine.
                Assert.That(GetRounds(held!.Value), Is.InRange(ammo - 1, ammo), $"{drawn} does not reload");
            });
        }
    }

    [Test]
    public async Task KillsAssistsAndKnivesMoveTheLadder()
    {
        await StartMatch();
        var (killer, victim, helper) = (_contestants[0], _contestants[1], _contestants[2]);
        var step = _ladder.GetStep(1);

        await Server.WaitAssertion(() =>
        {
            Hurt(victim, helper, 50);
            Hurt(victim, killer, 50);
            Assert.That(MobState.IsDead(victim.Body!.Value));
            Assert.That(killer.Points, Is.EqualTo(_rule.KillPoints));
            Assert.That(helper.Points, Is.EqualTo(_rule.AssistPoints[50]));
            Assert.That(killer.Kills, Is.EqualTo(1));
            Assert.That(helper.Assists, Is.EqualTo(1));
        });

        var corpse = victim.Body!.Value;
        await Respawn();
        await Server.WaitAssertion(() =>
        {
            Assert.That(victim.Body, Is.Not.EqualTo(corpse));
            Assert.That(MobState.IsAlive(victim.Body!.Value));
            Assert.That(SEntMan.EntityExists(corpse), "The old body should stay for a while");

            for (var points = killer.Points; points < step.Cost; points += _rule.KillPoints)
                Assert.That(killer.Level, Is.EqualTo(1));

            // Nobody else has done anything here, so bleeding out goes to the last enemy.
            Hurt(victim, killer, 40);
            Hurt(victim, null, 60);
            Assert.That(killer.Level, Is.EqualTo(2));
            Assert.That(killer.Points, Is.EqualTo(2 * _rule.KillPoints - step.Cost));
        });

        await SetLevel(victim, 3);
        await Respawn();
        await Server.WaitAssertion(() =>
        {
            Stab(victim, killer, 60);
            Hurt(victim, killer, 40);
            Assert.That(killer.Level, Is.EqualTo(3), "The knife steals a level");
            Assert.That(victim.Level, Is.EqualTo(2));
            Assert.That(killer.KnifeKills, Is.EqualTo(1));
        });

        await Respawn();
        await Server.WaitAssertion(() =>
        {
            victim.Points = 3;
            Hurt(victim, victim, 100);
            Assert.That(victim.Level, Is.EqualTo(2), "A suicide does not take the level away");
            Assert.That(victim.Points, Is.EqualTo(3 - _rule.SuicidePenalty));
        });
    }

    [Test]
    public async Task ExplosionsBelongToTheShooter()
    {
        await StartMatch();
        var (killer, victim) = (_contestants[0], _contestants[1]);
        await SetLevel(killer, 9);

        await Server.WaitAssertion(() =>
        {
            var transform = SEntMan.System<SharedTransformSystem>();
            var here = SEntMan.GetComponent<TransformComponent>(killer.Body!.Value).Coordinates;
            transform.SetCoordinates(victim.Body!.Value, here);
            SEntMan.GetComponent<GunDeathmatchFighterComponent>(victim.Body.Value).ProtectedUntil = TimeSpan.Zero;
            SEntMan.GetComponent<GunDeathmatchFighterComponent>(killer.Body.Value).ProtectedUntil = TimeSpan.Zero;

            var rocket = SEntMan.SpawnEntity("BulletRocketGunDeathmatch", transform.ToMapCoordinates(here));
            SEntMan.GetComponent<Content.Shared.Projectiles.ProjectileComponent>(rocket).Shooter = killer.Body;
            SEntMan.System<Content.Shared.Explosion.EntitySystems.SharedExplosionSystem>().TriggerExplosive(rocket);
        });

        await Pair.RunTicksSync(10);
        await Server.WaitAssertion(() =>
        {
            Assert.That(killer.Kills, Is.EqualTo(1));
            Assert.That(victim.Deaths, Is.EqualTo(1));
            Assert.That(MobState.IsAlive(killer.Body!.Value), "One's own rocket does not kill at once");
        });
    }

    [Test]
    public async Task BotsTakeTheEmptyPlaces()
    {
        await StartMatch(bots: true);
        Assert.That(_rule.Places, Is.GreaterThan(Players));
        Assert.That(CountBots(), Is.EqualTo(_rule.Places - Players));

        await Server.WaitAssertion(() =>
        {
            foreach (var bot in _rule.Contestants.Values.Where(contestant => contestant.Bot != null))
            {
                Assert.That(SEntMan.HasComponent<ActiveNPCComponent>(bot.Body), "The bot does not think");
                Assert.That(Hands.GetActiveItem(bot.Body!.Value), Is.Not.Null);
            }
        });

        var leaver = _contestants.First(contestant => contestant.Id != Client.User);
        await Server.RemoveDummySession(Server.PlayerMan.GetSessionById(leaver.Id));
        await Pair.RunSeconds(1.5f);
        Assert.That(CountBots(), Is.EqualTo(_rule.Places - Players + 1), "A bot takes the place of whoever leaves");

        var late = await Server.AddDummySession();
        await Pair.RunTicksSync(5);
        await Server.WaitPost(() => SEntMan.System<ServerGameTicker>().MakeJoinGame(late, SEntMan.System<StationSystem>().GetStations().First()));
        await Pair.RunSeconds(1.5f);
        Assert.That(_rule.Contestants, Does.ContainKey(late.UserId));
        Assert.That(CountBots(), Is.EqualTo(_rule.Places - Players), "A bot makes room for whoever joins");

        await Server.RemoveAllDummySessions();
        await Pair.Disconnect("Nobody is left");
        await Pair.RunSeconds(1.5f);
        Assert.That(CountBots(), Is.Zero, "Bots do not play among themselves");
    }

    private int CountBots()
    {
        return _rule.Contestants.Values.Count(contestant => contestant.Bot != null);
    }

    [Test]
    public async Task LeavingAFightIsStillAKill()
    {
        await StartMatch();
        var killer = _contestants.First(contestant => contestant.Id == Client.User);
        var others = _contestants.Where(contestant => contestant != killer).ToList();
        var (ghost, leaver, bored) = (others[0], others[1], others[2]);

        await Server.WaitAssertion(() =>
        {
            Hurt(ghost, killer, 60);
            LeaveBody(ghost);
            Assert.That(ghost.Deaths, Is.EqualTo(1));
            Assert.That(killer.Kills, Is.EqualTo(1));

            Assert.That(killer.Place, Is.EqualTo(1));
            Assert.That(SEntMan.GetComponent<GunDeathmatchFighterComponent>(killer.Body!.Value).Place, Is.EqualTo(1));
            Assert.That(ghost.Place, Is.Zero, "No medals without kills");

            LeaveBody(bored);
            Assert.That(bored.Deaths, Is.EqualTo(1));
            Assert.That(killer.Kills, Is.EqualTo(1), "Nobody has hurt them");

            leaver.Level = 12;
            Hurt(leaver, killer, 60);
        });

        await Server.RemoveDummySession(Server.PlayerMan.GetSessionById(leaver.Id));
        await Pair.RunSeconds(2);
        Assert.That(killer.Kills, Is.EqualTo(2));

        await Server.WaitPost(() => _match.EndTime = TimeSpan.Zero);
        await Pair.RunSeconds(2);
        Assert.That(_rule.Winner, Is.Not.Null.And.Not.EqualTo(leaver), "Whoever left cannot win");
    }

    private void LeaveBody(GunDeathmatchContestant contestant)
    {
        var mind = SEntMan.System<SharedMindSystem>().GetMind(contestant.Body!.Value)!.Value;
        SEntMan.EventBus.RaiseEvent(EventSource.Local, new GhostAttemptHandleEvent(SEntMan.GetComponent<MindComponent>(mind), false));
    }

    [Test]
    public async Task DaggerKillEndsTheMatch()
    {
        await StartMatch();
        var (killer, victim) = (_contestants[0], _contestants[1]);
        await SetLevel(killer, _ladder.LastLevel);

        await Server.WaitAssertion(() =>
        {
            Hurt(victim, killer, 100);
            Assert.That(_rule.Winner, Is.Null, "Anything but the dagger does not win");
            var hits = SEntMan.GetComponent<GunDeathmatchBodyComponent>(victim.Body!.Value).Hits;
            Assert.That(hits[^1].Weapon, Is.EqualTo(_ladder.GetStep(_ladder.LastLevel).Thrown!.Weapon), "The kill feed would show the dagger");
            Assert.That(killer.Level, Is.EqualTo(_ladder.LastLevel));
        });

        await Respawn();
        await Server.WaitAssertion(() =>
        {
            CancelVotes();
            _rule.RestartDelay = TimeSpan.FromSeconds(6);
            Stab(victim, killer, 100);
            Assert.That(_rule.Winner, Is.EqualTo(killer));
            Assert.That(SEntMan.System<ServerGameTicker>().RunLevel, Is.EqualTo(GameRunLevel.PostRound));

            Votes.ActiveVotes.Single(vote => !vote.Cancelled).CastVote(ServerSession!, 0);
        });

        await WaitForVotes();
        await Server.WaitAssertion(() =>
        {
            Assert.That(SkipsPresetVote(), "Players have chosen the next mode already");
            Assert.That(SkipsPresetVote(), Is.False, "Later rounds get their vote back");
        });
    }

    // Every new lobby starts with votes of its own.
    private void CancelVotes()
    {
        foreach (var vote in Votes.ActiveVotes.ToList())
        {
            vote.Cancel();
        }
    }

    // Votes go by the clock on the wall and not by the time of the game.
    private async Task WaitForVotes()
    {
        for (var i = 0; i < 100 && Votes.ActiveVotes.Any(); i++)
        {
            await Task.Delay(50);
            await Pair.RunTicksSync(1);
        }

        Assert.That(Votes.ActiveVotes, Is.Empty);
    }

    private bool SkipsPresetVote()
    {
        var attempt = new AutomaticVoteAttemptEvent(StandardVoteType.Preset);
        SEntMan.EventBus.RaiseEvent(EventSource.Local, ref attempt);
        return attempt.Cancelled;
    }

    [TestCase("Extended", false)]
    [TestCase("GunDeathmatch", true)]
    public async Task MapVoteCannotTakeTheArenaAway(string preset, bool arena)
    {
        var maps = Server.ResolveDependency<IGameMapManager>();
        var ticker = SEntMan.System<ServerGameTicker>();
        GameMapPrototype voted = default!;

        await Server.WaitPost(() =>
        {
            Server.CfgMan.SetCVar(CCVars.GameMap, "");
            Server.CfgMan.SetCVar(CCVars.VoteTimerMap, 1);
            ticker.SetGamePreset("Extended");
            voted = maps.CurrentlyEligibleMaps().First();
            CancelVotes();
            Votes.CreateStandardVote(null, StandardVoteType.Map);
            Votes.ActiveVotes.Single(vote => !vote.Cancelled).CastVote(ServerSession!, 0);
            ticker.SetGamePreset(preset);
        });

        await WaitForVotes();
        await Server.WaitAssertion(() =>
        {
            var played = maps.EnsureMapAndQueue().ID;
            Assert.That(played, arena ? Is.EqualTo("dm01-entryway") : Is.EqualTo(voted.ID));
        });
    }

    [Test]
    public async Task RuleLeavesAnOrdinaryRoundAlone()
    {
        var ticker = SEntMan.System<ServerGameTicker>();
        Server.CfgMan.SetCVar(CCVars.GameMap, "Empty");
        await Pair.WaitCommand("forcepreset Extended");
        await Pair.RunTicksSync(10);
        Assert.That(ticker.RunLevel, Is.EqualTo(GameRunLevel.InRound));

        await Server.WaitPost(() => ticker.StartGameRule(Rule));
        await Pair.RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityQuery<GunDeathmatchRuleComponent, ActiveGameRuleComponent>(), Is.Empty);
            Assert.That(SEntMan.EntityQuery<GunDeathmatchMatchComponent>(), Is.Empty);
        });
    }

    [Test]
    public async Task ItemsOfTheModeStayInTheMode()
    {
        await Server.WaitAssertion(() =>
        {
            // Christmas presents and chameleon clothes choose from everything that is not hidden.
            foreach (var proto in SProtoMan.EnumeratePrototypes<EntityPrototype>())
            {
                if (proto.ID.Contains("GunDeathmatch") && proto.TryComp<ItemComponent>(out _, SEntMan.ComponentFactory))
                    Assert.That(proto.HideSpawnMenu, proto.ID);
            }
        });
    }

    [Test]
    public async Task KillFeedHasItsOwnChannelAndFilter()
    {
        await StartMatch();
        var mine = _contestants.First(contestant => contestant.Id == Client.User);
        var victim = _contestants.First(contestant => contestant != mine);
        var chat = Client.ResolveDependency<IUserInterfaceManager>().GetUIController<ChatUIController>();
        var before = chat.History.Count(entry => entry.Item2.Channel == ChatChannel.Kills);
        await Server.WaitPost(() => Hurt(victim, mine, 100));
        await Pair.RunTicksSync(10);

        await Client.WaitAssertion(() =>
        {
            Assert.That(chat.FilterableChannels.HasFlag(ChatChannel.Kills));

            // The client keeps the chat of earlier rounds.
            var line = chat.History.Select(entry => entry.Item2).Where(message => message.Channel == ChatChannel.Kills).Skip(before).Single();
            Assert.That(line.WrappedMessage, Does.Contain(KillFeedMarkup.Weapon(_match.Weapons[0], KillFeedTone.Own)));
            Assert.That(line.WrappedMessage, Does.Contain(victim.Name));

            // The same kill twice is two lines, unlike other repeated messages.
            var stacker = new ChatRepeatStacker(Client.CfgMan);
            var lines = new OutputPanel();
            for (var i = 0; i < 2; i++)
            {
                var text = FormattedMessage.FromUnformatted(line.Message);
                Assert.That(stacker.TryStack(lines, text, line, Color.White, false), Is.False);
                lines.AddMessage(text);
            }

            var weapon = CProtoMan.Index<EntityPrototype>(_match.Weapons[0]);
            var crop = CEntMan.System<Content.Client._Polonium.GunDeathmatch.GunDeathmatchSystem>().GetSilhouette(weapon).Crop;
            Assert.That(crop.Width, Is.GreaterThan(0));
            Assert.That(crop.Height, Is.GreaterThan(0));
        });
    }

    [Test]
    public async Task RemainsDisappearAndWeaponsStayWithTheirOwner()
    {
        await StartMatch();
        var (killer, victim) = (_contestants[0], _contestants[1]);
        var corpse = victim.Body!.Value;
        var weapon = EntityUid.Invalid;

        await Server.WaitAssertion(() =>
        {
            weapon = Hands.GetActiveItem(corpse)!.Value;
            Assert.That(Hands.TryDrop(corpse, weapon), Is.False);

            var loose = SEntMan.SpawnEntity("CombatKnife", SEntMan.GetComponent<TransformComponent>(killer.Body!.Value).Coordinates);
            Assert.That(Hands.CanPickupAnyHand(killer.Body.Value, loose), Is.False);
            Hurt(victim, killer, 100);
        });

        await Pair.RunSeconds((float) _rule.BodyTime.TotalSeconds + 2f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(corpse), Is.False);
            Assert.That(SEntMan.EntityExists(weapon), Is.False);

            var items = SEntMan.EntityQueryEnumerator<ItemComponent, TransformComponent, MetaDataComponent>();
            while (items.MoveNext(out _, out var xform, out var meta))
            {
                if (xform.MapID == _rule.Arena && xform.ParentUid == xform.GridUid && !xform.Anchored)
                    Assert.That(meta.EntityPrototype?.ID, Is.Not.EqualTo("CombatKnife"));
            }
        });
    }
}
