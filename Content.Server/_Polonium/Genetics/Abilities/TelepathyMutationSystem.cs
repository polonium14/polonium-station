// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server.Administration;
using Content.Server.Chat.Managers;
using Content.Shared.ActionBlocker;
using Content.Shared.Administration.Logs;
using Content.Shared.Chat;
using Content.Shared.Database;
using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Popups;
using Robust.Shared.Player;
using Robust.Shared.Utility;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class TelepathyMutationSystem : EntitySystem
{
    [Dependency] private ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private MutationSystem _mutation = default!;
    [Dependency] private MutationRelaySystem _relay = default!;
    [Dependency] private QuickDialogSystem _dialog = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    [SubscribeLocalEvent]
    private void OnAction(Entity<TelepathyMutationComponent> ent, ref MutationEntityActionEvent args)
    {
        var user = args.Performer;
        var target = args.Target;
        if (args.Handled || user == target || !TryComp<ActorComponent>(user, out var actor))
            return;

        args.Handled = true;
        _dialog.OpenDialog<string>(actor.PlayerSession,
            Loc.GetString("mutation-telepathy-title"),
            Loc.GetString("mutation-telepathy-prompt", ("max", ent.Comp.MaxLength)),
            message => Send(ent, user, target, message));
    }

    private void Send(Entity<TelepathyMutationComponent> ent, EntityUid user, EntityUid target, string message)
    {
        // a lot could have happened before the message was written
        message = message.Trim();
        if (message.Length == 0 ||
            TerminatingOrDeleted(ent) ||
            TerminatingOrDeleted(target) ||
            _mutation.GetMutationTarget(ent.Owner) != user ||
            !_actionBlocker.CanConsciouslyPerformAction(user))
            return;

        if (message.Length > ent.Comp.MaxLength)
            message = message[..ent.Comp.MaxLength];

        if (!_transform.InRange(user, target, ent.Comp.Range))
        {
            _popup.PopupEntity(Loc.GetString("mutation-telepathy-range"), user, user);
            return;
        }

        if (!TryComp<ActorComponent>(target, out var actor))
        {
            _popup.PopupEntity(Loc.GetString("mutation-telepathy-mindless"), user, user);
            return;
        }

        var attempt = new MentalMutationAttemptEvent(user);
        _relay.RelayEvent(target, ref attempt);
        if (attempt.Cancelled)
        {
            _popup.PopupEntity(Loc.GetString("mutation-telepathy-blocked"), user, user);
            return;
        }

        _adminLog.Add(LogType.Chat, LogImpact.Low, $"{user:user} sent a telepathic message to {target:target}: {message}");
        _popup.PopupEntity(Loc.GetString("mutation-telepathy-sent"), user, user);
        var wrapped = Loc.GetString("mutation-telepathy-message", ("message", FormattedMessage.EscapeText(message)));
        // no source, the target doesn't know who it was
        _chat.ChatMessageToOne(ChatChannel.Local, message, wrapped, EntityUid.Invalid, false, actor.PlayerSession.Channel, recordReplay: true);
    }
}
