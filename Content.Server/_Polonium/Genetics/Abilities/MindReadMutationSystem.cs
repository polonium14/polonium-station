// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server.Chat.Managers;
using Content.Shared.Administration.Logs;
using Content.Shared.Chat;
using Content.Shared.CombatMode;
using Content.Shared.Database;
using Content.Shared.GameTicking;
using Content.Shared.IdentityManagement;
using Content.Shared.Mind;
using Content.Shared.Mobs.Systems;
using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Popups;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Robust.Shared.Utility;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class MindReadMutationSystem : EntitySystem
{
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private MobStateSystem _mob = default!;
    [Dependency] private MutationRelaySystem _relay = default!;
    [Dependency] private SharedCombatModeSystem _combatMode = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    private const int MaxMessages = 3;

    /// <summary>
    /// The last few things said by each mind.
    /// </summary>
    private readonly Dictionary<EntityUid, Queue<string>> _messages = new();

    [SubscribeLocalEvent]
    private void OnRoundRestart(RoundRestartCleanupEvent args)
    {
        _messages.Clear();
    }

    [SubscribeLocalEvent]
    private void OnSpoke(EntitySpokeEvent args)
    {
        if (!_mind.TryGetMind(args.Source, out var mind, out _))
            return;

        var messages = _messages.GetOrNew(mind);
        messages.Enqueue(args.Message);
        while (messages.Count > MaxMessages)
        {
            messages.Dequeue();
        }
    }

    [SubscribeLocalEvent]
    private void OnAction(Entity<MindReadMutationComponent> ent, ref MutationEntityActionEvent args)
    {
        var user = args.Performer;
        var target = args.Target;
        if (args.Handled || !TryComp<ActorComponent>(user, out var actor))
            return;

        args.Handled = true;
        var identity = Identity.Entity(target, EntityManager);
        if (user == target)
        {
            _popup.PopupEntity(Loc.GetString("mutation-mind-reader-self"), user, user);
            return;
        }

        if (!_mind.TryGetMind(target, out var mindId, out var mind))
        {
            _popup.PopupEntity(Loc.GetString("mutation-mind-reader-mindless", ("target", identity)), user, user);
            return;
        }

        if (_mob.IsDead(target))
        {
            _popup.PopupEntity(Loc.GetString("mutation-mind-reader-dead", ("target", identity)), user, user);
            return;
        }

        var attempt = new MentalMutationAttemptEvent(user);
        _relay.RelayEvent(target, ref attempt);
        if (attempt.Cancelled)
        {
            _popup.PopupEntity(Loc.GetString("mutation-mind-reader-protected", ("target", identity)), user, user);
            return;
        }

        _adminLog.Add(LogType.Genetics, LogImpact.Low, $"{user:user} read the mind of {target:target}");
        _popup.PopupEntity(Loc.GetString("mutation-mind-reader-plunge", ("target", identity)), user, user);
        if (_random.Prob(ent.Comp.AlertChance))
            _popup.PopupEntity(Loc.GetString("mutation-mind-reader-alert"), target, target, PopupType.MediumCaution);

        if (_messages.TryGetValue(mindId, out var messages))
        {
            foreach (var message in messages)
            {
                if (_random.Prob(ent.Comp.MessageChance))
                    Tell(actor.PlayerSession, Loc.GetString("mutation-mind-reader-message", ("message", FormattedMessage.EscapeText(message))));
            }
        }

        Tell(actor.PlayerSession, Loc.GetString("mutation-mind-reader-combat-mode", ("combat", _combatMode.IsInCombatMode(target))));

        // reveals disguises, mindswaps etc.
        if (mind.CharacterName is { } name && name != Identity.Name(target, EntityManager))
            Tell(actor.PlayerSession, Loc.GetString("mutation-mind-reader-identity", ("name", FormattedMessage.EscapeText(name))));
    }

    private void Tell(ICommonSession session, string message)
    {
        _chat.ChatMessageToOne(ChatChannel.Local, message, message, EntityUid.Invalid, false, session.Channel, recordReplay: true);
    }
}
