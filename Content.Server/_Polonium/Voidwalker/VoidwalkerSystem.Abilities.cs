using Content.Server.GameTicking.Rules.VariationPass.Components.ReplacementMarkers;
using Content.Shared._Polonium.Voidwalker;
using Content.Shared._Polonium.Voidwalker.Components;
using Content.Shared.Chat;
using Content.Shared.Chat.Prototypes;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Humanoid;
using Content.Shared.IdentityManagement;
using Content.Shared.Popups;
using Content.Shared.Speech.EntitySystems;
using Content.Shared.Throwing;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server._Polonium.Voidwalker;

public sealed partial class VoidwalkerSystem
{
    private static readonly ProtoId<EmotePrototype> ScreamEmote = "Scream";

    private void InitializeAbilities()
    {
        SubscribeLocalEvent<VoidwalkerComponent, VoidwalkerUnsettleActionEvent>(OnUnsettle);
        SubscribeLocalEvent<VoidwalkerComponent, DoAfterAttemptEvent<VoidwalkerUnsettleDoAfterEvent>>(OnUnsettleAttempt);
        SubscribeLocalEvent<VoidwalkerComponent, VoidwalkerUnsettleDoAfterEvent>(OnUnsettleDone);
        SubscribeLocalEvent<VoidwalkerComponent, VoidwalkerDashActionEvent>(OnDash);
        SubscribeLocalEvent<VoidwalkerComponent, ThrowDoHitEvent>(OnDashHit);
        SubscribeLocalEvent<VoidwalkerComponent, VoidwalkerTelepathyActionEvent>(OnTelepathy);
        SubscribeLocalEvent<VoidwalkerComponent, VoidwalkerConvertActionEvent>(OnConvert);
        SubscribeLocalEvent<VoidwalkerComponent, VoidwalkerConvertDoAfterEvent>(OnConvertDone);
    }

    private bool CheckNotDiving(Entity<VoidwalkerComponent> ent)
    {
        if (!ent.Comp.Diving)
            return true;

        Warn(ent, "voidwalker-diving");
        return false;
    }

    #region Unsettle

    private void OnUnsettle(Entity<VoidwalkerComponent> ent, ref VoidwalkerUnsettleActionEvent args)
    {
        if (args.Handled || !CheckNotDiving(ent))
            return;

        var target = args.Target;
        if (!HasComp<HumanoidProfileComponent>(target) || !_mobState.IsAlive(target))
        {
            Warn(ent, "voidwalker-unsettle-wrong-target");
            return;
        }

        if (!CanStareAt(ent, target))
        {
            Warn(ent, "voidwalker-unsettle-no-sight");
            return;
        }

        args.Handled = _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, ent, ent.Comp.UnsettleTime, new VoidwalkerUnsettleDoAfterEvent(), ent, target)
        {
            Hidden = true,
            BreakOnDamage = true,
            RequireCanInteract = false,
            DistanceThreshold = null, // It would not let the walker stare through glass. OnUnsettleAttempt checks the range.
            AttemptFrequency = AttemptFrequency.EveryTick,
        });
    }

    private bool CanStareAt(Entity<VoidwalkerComponent> ent, EntityUid target)
    {
        return _examine.InRangeUnOccluded(ent, target, ent.Comp.UnsettleRange);
    }

    private void OnUnsettleAttempt(Entity<VoidwalkerComponent> ent, ref DoAfterAttemptEvent<VoidwalkerUnsettleDoAfterEvent> args)
    {
        if (ent.Comp.Diving || args.DoAfter.Args.Target is not { } target || !CanStareAt(ent, target))
            args.Cancel();
    }

    private void OnUnsettleDone(Entity<VoidwalkerComponent> ent, ref VoidwalkerUnsettleDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Target is not { } target || TerminatingOrDeleted(target))
            return;

        args.Handled = true;
        Reveal(ent);
        _stun.TryUpdateParalyzeDuration(target, ent.Comp.UnsettleParalyzeTime);
        _stamina.TakeStaminaDamage(target, ent.Comp.UnsettleStamina, source: ent);
        _status.TryUpdateStatusEffectDuration(target, SlurredSystem.Stutter, ent.Comp.UnsettleSlurTime);
        _chat.TryEmoteWithChat(target, ScreamEmote.Id);
        _popup.PopupEntity(Loc.GetString("voidwalker-unsettled"), target, target, PopupType.LargeCaution);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(ent):walker} unsettled {ToPrettyString(target):target}");
    }

    #endregion

    #region Dash

    private void OnDash(Entity<VoidwalkerComponent> ent, ref VoidwalkerDashActionEvent args)
    {
        if (args.Handled || !CheckNotDiving(ent))
            return;

        if (!IsInSpace(args.Target))
        {
            Warn(ent, "voidwalker-dash-not-space");
            return;
        }

        args.Handled = true;
        _throwing.TryThrow(ent, args.Target, ent.Comp.DashSpeed, ent, pushbackRatio: 0f, compensateFriction: true, recoil: false, animated: false, playSound: false, doSpin: false);
    }

    private void OnDashHit(Entity<VoidwalkerComponent> ent, ref ThrowDoHitEvent args)
    {
        // Somebody else can throw the walker as well, and that is not a dash.
        if (args.Component.Thrower != ent.Owner || !_mobState.IsAlive(args.Target) || HasComp<VoidedComponent>(args.Target))
            return;

        _damageable.TryChangeDamage(args.Target, ent.Comp.DashDamage, origin: ent);
        _stun.TryKnockdown(args.Target, ent.Comp.DashKnockdownTime);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(ent):walker} dashed into {ToPrettyString(args.Target):target}");
    }

    #endregion

    #region Telepathy

    private void OnTelepathy(Entity<VoidwalkerComponent> ent, ref VoidwalkerTelepathyActionEvent args)
    {
        if (args.Handled || !TryComp<ActorComponent>(ent, out var actor))
            return;

        var target = args.Target;
        if (!HasComp<HumanoidProfileComponent>(target) || !_mobState.IsAlive(target))
        {
            Warn(ent, "voidwalker-telepathy-wrong-target");
            return;
        }

        args.Handled = true;
        _dialog.OpenDialog<string>(actor.PlayerSession,
            Loc.GetString("voidwalker-telepathy-title"),
            Loc.GetString("voidwalker-telepathy-prompt", ("target", Identity.Entity(target, EntityManager))),
            message => SendThought(ent, target, message));
    }

    private void SendThought(Entity<VoidwalkerComponent> ent, EntityUid target, string message)
    {
        // The window can stay open for as long as the player likes.
        if (TerminatingOrDeleted(ent) || TerminatingOrDeleted(target) || !_mobState.IsAlive(ent) || !_mobState.IsAlive(target))
            return;

        message = message.Trim();
        if (message.Length == 0)
            return;

        if (message.Length > ent.Comp.MaxTelepathyLength)
            message = message[..ent.Comp.MaxTelepathyLength];

        var escaped = FormattedMessage.EscapeText(message);
        var name = FormattedMessage.EscapeText(Identity.Name(target, EntityManager));
        _chat.SendLine(target, message, Loc.GetString("voidwalker-telepathy-heard", ("message", escaped)));

        var sent = Loc.GetString("voidwalker-telepathy-sent", ("target", name), ("message", escaped));
        _chat.SendLine(ent, message, sent);
        _chat.SendLineToGhosts(target, message, sent);
        _adminLog.Add(LogType.Chat, LogImpact.Low, $"{ToPrettyString(ent):walker} sent a thought to {ToPrettyString(target):target}: {message}");
    }

    #endregion

    #region Walls

    private void OnConvert(Entity<VoidwalkerComponent> ent, ref VoidwalkerConvertActionEvent args)
    {
        if (args.Handled || !CheckNotDiving(ent))
            return;

        // Only plain walls: reinforced ones have no marker.
        if (!HasComp<WallReplacementMarkerComponent>(args.Target))
        {
            Warn(ent, "voidwalker-convert-wrong-wall");
            return;
        }

        // The charge and the cooldown are only spent when the wall is gone, so the action isn't handled here.
        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, ent, ent.Comp.ConvertTime, new VoidwalkerConvertDoAfterEvent(), ent, args.Target)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            DuplicateCondition = DuplicateConditions.SameEvent, // One wall at a time
        });
    }

    private void OnConvertDone(Entity<VoidwalkerComponent> ent, ref VoidwalkerConvertDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || ent.Comp.Diving || args.Target is not { } wall || TerminatingOrDeleted(wall))
            return;

        var xform = Transform(wall);
        if (!TryComp<MapGridComponent>(xform.GridUid, out var grid)
            || ent.Comp.ConvertActionEntity is not { } action
            || !_charges.TryUseCharge(action))
        {
            return;
        }

        args.Handled = true;
        _actions.StartUseDelay(action);

        var gridUid = xform.GridUid.Value;
        var center = _map.TileIndicesFor(gridUid, grid, xform.Coordinates);
        for (var x = -1; x <= 1; x++)
        {
            for (var y = -1; y <= 1; y++)
            {
                ConvertTile(ent, (gridUid, grid), center + new Vector2i(x, y));
            }
        }

        _audio.PlayPvs(ent.Comp.ShatterSound, _map.GridTileToLocal(gridUid, grid, center)); // The wall itself is gone
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(ent):walker} turned the walls around {center} on {ToPrettyString(gridUid):grid} into glass");
    }

    private void ConvertTile(Entity<VoidwalkerComponent> ent, Entity<MapGridComponent> grid, Vector2i tile)
    {
        var walls = new List<EntityUid>();
        var anchored = _map.GetAnchoredEntities(grid, grid.Comp, tile);
        while (anchored.MoveNext(out var uid))
        {
            if (HasComp<WallReplacementMarkerComponent>(uid))
                walls.Add(uid.Value);
        }

        if (walls.Count == 0)
            return;

        foreach (var wall in walls)
        {
            Del(wall);
        }

        foreach (var part in ent.Comp.ConvertedWall)
        {
            SpawnAtPosition(part, _map.GridTileToLocal(grid, grid.Comp, tile));
        }
    }

    #endregion
}
