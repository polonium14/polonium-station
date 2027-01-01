using System.Numerics;
using Content.Server.Chat.Systems;
using Content.Server.NPC;
using Content.Server.NPC.HTN;
using Content.Server.NPC.Systems;
using Content.Shared._Polonium.Xenobiology;
using Content.Shared.Administration.Logs;
using Content.Shared.Chat;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Pointing;
using Content.Shared.Speech;
using Content.Shared.Stunnable;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Xenobiology;

/// <summary>
/// Whom a slime fights and whose orders it follows.
/// </summary>
public sealed partial class XenoSlimeBehaviorSystem : EntitySystem
{
    /// <summary>
    /// How long slimes wait for whoever told them to attack to point at someone.
    /// </summary>
    private static readonly TimeSpan OrderDuration = TimeSpan.FromSeconds(10);

    private const float FollowRange = 25f;

    /// <summary>
    /// How many slimes answer the same sentence aloud.
    /// </summary>
    private const int MaxReplies = 3;

    private static readonly char[] WordSeparators = " ,.!?;:-\"'()".ToCharArray();

    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MovementSpeedModifierSystem _speed = default!;
    [Dependency] private NPCSystem _npc = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private XenoSlimeLatchSystem _latch = default!;
    [Dependency] private XenoSlimeSystem _slime = default!;

    private readonly Dictionary<string, SlimeCommandType> _words = new();
    private (EntityUid Speaker, GameTick Tick, int Count) _replies;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PrototypesReloadedEventArgs>(OnPrototypesReloaded);
        SubscribeLocalEvent<XenoSlimeComponent, DamageDealtEvent>(OnDamaged);
        SubscribeLocalEvent<XenoSlimeComponent, MeleeHitEvent>(OnMeleeHit);
        SubscribeLocalEvent<XenoSlimeComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
        SubscribeLocalEvent<XenoSlimeComponent, ListenEvent>(OnListen);
        SubscribeLocalEvent<XenoSlimeOrderComponent, AfterPointedAtEvent>(OnPointed);

        LoadWords();
    }

    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        if (args.WasModified<SlimeCommandPrototype>())
            LoadWords();
    }

    private void LoadWords()
    {
        _words.Clear();
        foreach (var command in _prototype.EnumeratePrototypes<SlimeCommandPrototype>())
        {
            foreach (var word in command.Words)
            {
                _words[word] = command.Command;
            }
        }
    }

    /// <summary>
    /// Ends the orders and grudges that no longer make sense. Called every time the slime is updated.
    /// </summary>
    public void UpdateOrders(Entity<XenoSlimeComponent> ent)
    {
        var now = _timing.CurTime;
        if (ent.Comp.StoppedUntil is { } stopped && now >= stopped)
            Resume(ent);

        if (ent.Comp.Following is { } leader && !IsReachable(ent, leader, FollowRange))
            StopFollowing(ent);

        if (ent.Comp.Enemy is { } enemy
            && (now >= ent.Comp.EnemyUntil || !IsReachable(ent, enemy, ent.Comp.RetaliateRange)))
        {
            SetEnemy(ent, null, TimeSpan.Zero);
        }
    }

    private bool IsReachable(EntityUid slime, EntityUid target, float range)
    {
        return !TerminatingOrDeleted(target)
            && !_mobState.IsDead(target)
            && _transform.InRange(slime, target, range);
    }

    private void SetEnemy(Entity<XenoSlimeComponent> ent, EntityUid? enemy, TimeSpan duration)
    {
        var changed = ent.Comp.Enemy != enemy;
        ent.Comp.Enemy = enemy;
        ent.Comp.EnemyUntil = _timing.CurTime + duration;
        if (!changed)
            return;

        _speed.RefreshMovementSpeedModifiers(ent.Owner);
        if (enemy != null && TryComp<HTNComponent>(ent, out var htn))
            htn.PlanAccumulator = 0f;
    }

    private void OnRefreshSpeed(Entity<XenoSlimeComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (ent.Comp.Enemy != null)
            args.ModifySpeed(ent.Comp.ChaseSpeed);
    }

    private void OnDamaged(Entity<XenoSlimeComponent> ent, ref DamageDealtEvent args)
    {
        if (!args.AnyPositive
            || args.Origin is not { } attacker
            || attacker == ent.Owner
            || !HasComp<MobStateComponent>(attacker)
            || _mobState.IsDead(ent))
        {
            return;
        }

        if (_slime.IsFriend(ent, attacker))
        {
            ent.Comp.Friends.Remove(attacker);
            ent.Comp.Friendship = 0f;
            if (ent.Comp.Tamer == attacker)
                ent.Comp.Tamer = null;
        }

        if (ent.Comp.Following == attacker)
            StopFollowing(ent);

        _latch.Unlatch(ent);
        Resume(ent);
        if (!ent.Comp.Docile)
            SetEnemy(ent, attacker, ent.Comp.RetaliateDuration);
    }

    private void OnMeleeHit(Entity<XenoSlimeComponent> ent, ref MeleeHitEvent args)
    {
        if (!args.IsHit || args.User != ent.Owner || ent.Comp.Stage != XenoSlimeStage.Adult)
            return;

        foreach (var hit in args.HitEntities)
        {
            if (HasComp<MobStateComponent>(hit) && _random.Prob(ent.Comp.KnockdownChance))
                _stun.TryKnockdown(hit, ent.Comp.KnockdownDuration);
        }
    }

    private void OnListen(Entity<XenoSlimeComponent> ent, ref ListenEvent args)
    {
        if (args.Source == ent.Owner || _mobState.IsDead(ent) || !_slime.IsFriend(ent, args.Source))
            return;

        var called = false;
        var command = SlimeCommandType.Address;
        foreach (var word in args.Message.ToLowerInvariant().Split(WordSeparators, StringSplitOptions.RemoveEmptyEntries))
        {
            if (!_words.TryGetValue(word, out var meaning))
                continue;

            if (meaning == SlimeCommandType.Address)
                called = true;
            else if (meaning > command)
                command = meaning;
        }

        if (!called)
            return;

        switch (command)
        {
            case SlimeCommandType.Greet:
                Reply(ent, "xeno-slime-say-greet", args.Source);
                break;
            case SlimeCommandType.Follow:
                OrderFollow(ent, args.Source);
                break;
            case SlimeCommandType.Stop:
                OrderStop(ent, args.Source);
                break;
            case SlimeCommandType.Attack:
                OrderWaitForTarget(ent, args.Source);
                break;
        }
    }

    private bool TryObey(Entity<XenoSlimeComponent> ent, EntityUid speaker)
    {
        if (ent.Comp.Friendship >= ent.Comp.FriendshipToCommand)
            return true;

        ent.Comp.Friendship = MathF.Max(0f, ent.Comp.Friendship - ent.Comp.FriendshipLoss);
        Reply(ent, "xeno-slime-say-refuse", speaker);
        return false;
    }

    private void OrderFollow(Entity<XenoSlimeComponent> ent, EntityUid speaker)
    {
        if (!TryObey(ent, speaker))
            return;

        Resume(ent);
        ent.Comp.Following = speaker;
        _npc.SetBlackboard(ent, NPCBlackboard.FollowTarget, new EntityCoordinates(speaker, Vector2.Zero));
        Reply(ent, "xeno-slime-say-follow", speaker);
    }

    private void OrderStop(Entity<XenoSlimeComponent> ent, EntityUid speaker)
    {
        // Anyone the slime likes can calm it down, but it takes trust to pull it away from food.
        if (ent.Comp.Victim != null && !TryObey(ent, speaker))
            return;

        StopFollowing(ent);
        SetEnemy(ent, null, TimeSpan.Zero);
        _latch.Unlatch(ent);
        Halt(ent, ent.Comp.StopDuration);
        Reply(ent, "xeno-slime-say-stop", speaker);
    }

    private void OrderWaitForTarget(Entity<XenoSlimeComponent> ent, EntityUid speaker)
    {
        if (!TryObey(ent, speaker))
            return;

        var order = EnsureComp<XenoSlimeOrderComponent>(speaker);
        if (_timing.CurTime >= order.ExpiresAt)
            order.Slimes.Clear();

        order.Slimes.Add(ent);
        order.ExpiresAt = _timing.CurTime + OrderDuration;
        Reply(ent, "xeno-slime-say-attack-whom", speaker);
    }

    private void OnPointed(Entity<XenoSlimeOrderComponent> ent, ref AfterPointedAtEvent args)
    {
        var target = args.Pointed;
        if (_timing.CurTime < ent.Comp.ExpiresAt)
        {
            if (!HasComp<MobStateComponent>(target))
                return;

            foreach (var uid in ent.Comp.Slimes)
            {
                if (TryComp<XenoSlimeComponent>(uid, out var slime))
                    OrderAttack((uid, slime), target, ent);
            }
        }

        RemCompDeferred<XenoSlimeOrderComponent>(ent);
    }

    private void OrderAttack(Entity<XenoSlimeComponent> ent, EntityUid target, EntityUid speaker)
    {
        if (target == ent.Owner || _mobState.IsDead(ent) || !IsReachable(ent, target, ent.Comp.RetaliateRange))
            return;

        if (ent.Comp.Docile || _slime.IsFriend(ent, target))
        {
            Reply(ent, "xeno-slime-say-attack-friend", speaker);
            return;
        }

        StopFollowing(ent);
        _latch.Unlatch(ent);
        Resume(ent);
        SetEnemy(ent, target, ent.Comp.OrderedAttackDuration);
        Reply(ent, "xeno-slime-say-attack", speaker);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(speaker):user} ordered {ToPrettyString(ent):entity} to attack {ToPrettyString(target):target}");
    }

    private void StopFollowing(Entity<XenoSlimeComponent> ent)
    {
        if (ent.Comp.Following == null)
            return;

        ent.Comp.Following = null;
        if (TryComp<HTNComponent>(ent, out var htn))
            htn.Blackboard.Remove<EntityCoordinates>(NPCBlackboard.FollowTarget);
    }

    /// <summary>
    /// Makes the slime let go of everyone it is after.
    /// </summary>
    public void Calm(Entity<XenoSlimeComponent> ent)
    {
        SetEnemy(ent, null, TimeSpan.Zero);
        _latch.Unlatch(ent);
    }

    private void Halt(Entity<XenoSlimeComponent> ent, TimeSpan duration)
    {
        ent.Comp.StoppedUntil = _timing.CurTime + duration;
        _latch.SetThinking(ent, false);
    }

    private void Resume(Entity<XenoSlimeComponent> ent)
    {
        if (ent.Comp.StoppedUntil == null)
            return;

        ent.Comp.StoppedUntil = null;
        if (ent.Comp.Victim == null)
            _latch.SetThinking(ent, true, 0.5f);
    }

    /// <summary>
    /// Every slime in earshot hears the same sentence within one tick, but only a few answer.
    /// </summary>
    private void Reply(EntityUid slime, LocId message, EntityUid speaker)
    {
        if (_replies.Speaker != speaker || _replies.Tick != _timing.CurTick)
            _replies = (speaker, _timing.CurTick, 0);

        if (_replies.Count++ < MaxReplies)
            _chat.TrySendInGameICMessage(slime, Loc.GetString(message), InGameICChatType.Speak, false, true);
    }
}
