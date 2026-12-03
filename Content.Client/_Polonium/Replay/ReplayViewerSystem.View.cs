using Content.Client.Ghost;
using Content.Client.Replay.Spectator;
using Content.Client.UserInterface.Systems.Chat;
using Content.Shared.CCVar;
using Content.Shared.Chat;
using Content.Shared.Ghost.Components;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Roles;
using Robust.Client.GameObjects;
using Robust.Client.ResourceManagement;
using Robust.Shared.Map;

namespace Content.Client._Polonium.Replay;

public sealed partial class ReplayViewerSystem
{
    [Dependency] private IResourceCache _resourceCache = default!;

    private readonly HashSet<EntityUid> _labelled = new();

    private bool _showOtherGhosts;
    private bool _showOwnGhost;
    private bool _bubblesEverywhere;
    private bool _nearbyChatOnly;
    private bool _nameOverlayEnabled;

    private bool _lightingBefore = true;
    private bool _hardFovBefore = true;
    private bool _lightingWanted = true;

    private ReplayNameOverlay? _nameOverlay;

    private void InitializeView()
    {
        Subs.CVar(_cfg, CCVars.ReplayShowOtherGhosts, value => _showOtherGhosts = value, true);
        Subs.CVar(_cfg, CCVars.ReplayShowOwnGhost, value => _showOwnGhost = value, true);
        Subs.CVar(_cfg, CCVars.ReplayNearbyChatOnly, value => _nearbyChatOnly = value, true);
        Subs.CVar(_cfg, CCVars.ReplayBubblesEverywhere, OnBubblesEverywhereChanged, true);
        Subs.CVar(_cfg, CCVars.ReplayNameOverlay, OnNameOverlayChanged, true);
    }

    private void ShutdownView()
    {
        if (_nameOverlay != null)
            _overlays.RemoveOverlay(_nameOverlay);
    }

    private void StartView()
    {
        _lightingBefore = _light.Enabled;
        _hardFovBefore = _light.DrawHardFov;
        _lightingWanted = _lightingBefore;
        UpdateSpeechBubbles();
        UpdateNameOverlay();
    }

    private void StopView()
    {
        _light.Enabled = _lightingBefore;
        _light.DrawHardFov = _hardFovBefore;
        UpdateSpeechBubbles();
        UpdateNameOverlay();
    }

    public bool IsLightingEnabled()
    {
        return _lightingWanted;
    }

    public void SetLighting(bool enabled)
    {
        if (!Active)
            return;

        _lightingWanted = enabled;
        _light.Enabled = enabled;
    }

    // The blinding system turns lighting back on whenever the camera leaves a body.
    private void KeepLightingOff()
    {
        if (!_lightingWanted && _light.Enabled)
            _light.Enabled = false;
    }

    public bool IsFovEnabled()
    {
        return _light.DrawHardFov;
    }

    public void SetFov(bool enabled)
    {
        if (Active)
            _light.DrawHardFov = enabled;
    }

    private void OnBubblesEverywhereChanged(bool value)
    {
        _bubblesEverywhere = value;
        UpdateSpeechBubbles();
    }

    private void UpdateSpeechBubbles()
    {
        _ui.GetUIController<ChatUIController>().ShowAllSpeechBubbles = Active && _bubblesEverywhere;
    }

    private void OnNameOverlayChanged(bool value)
    {
        _nameOverlayEnabled = value;
        UpdateNameOverlay();
    }

    private void UpdateNameOverlay()
    {
        var show = Active && _nameOverlayEnabled;
        if (show)
        {
            _nameOverlay ??= new ReplayNameOverlay(this, _eye, _ui, _resourceCache);
            if (!_overlays.HasOverlay<ReplayNameOverlay>())
                _overlays.AddOverlay(_nameOverlay);
        }
        else if (_nameOverlay != null)
        {
            _overlays.RemoveOverlay(_nameOverlay);
        }
    }

    private void UpdateGhosts()
    {
        // The ghost system decides whether dead chat gets speech bubbles, so keep its mode in step with ours.
        var mode = _showOtherGhosts
            ? GhostVisibilityMode.ShowAllGhosts
            : _showOwnGhost
                ? GhostVisibilityMode.HideOtherGhosts
                : GhostVisibilityMode.HideOtherGhostsAndSelf;

        for (var i = 0; i < 3 && _ghost.GhostVisibility != mode; i++)
        {
            _ghost.ToggleGhostVisibility();
        }

        // While following, the viewer's own ghost would sit on top of the followed entity.
        var local = _player.LocalEntity;
        var showOwn = _showOwnGhost && GetFollowTarget() == null;
        var query = EntityQueryEnumerator<GhostComponent, SpriteComponent>();
        while (query.MoveNext(out var uid, out _, out var sprite))
        {
            var visible = uid == local ? showOwn : _showOtherGhosts;
            if (sprite.Visible != visible)
                _sprite.SetVisible((uid, sprite), visible);
        }
    }

    public void GetNameLabels(MapId map, Box2 bounds, List<ReplayNameLabel> labels)
    {
        labels.Clear();
        _labelled.Clear();

        foreach (var session in _player.SessionsDict.Values)
        {
            if (session.UserId != ReplaySpectatorSystem.DefaultUser && session.AttachedEntity is { } attached)
                TryAddNameLabel(attached, session.Name, map, bounds, labels);
        }

        var minds = EntityQueryEnumerator<MindComponent>();
        while (minds.MoveNext(out var mind))
        {
            if (mind.UserId is not { } user || mind.OwnedEntity is not { } body)
                continue;

            var ckey = _player.TryGetPlayerData(user, out var data) ? data.UserName : null;
            TryAddNameLabel(body, ckey, map, bounds, labels);
        }
    }

    private void TryAddNameLabel(EntityUid uid, string? ckey, MapId map, Box2 bounds, List<ReplayNameLabel> labels)
    {
        if (!_labelled.Add(uid) || uid == _player.LocalEntity || !TryComp(uid, out TransformComponent? xform) || xform.MapID != map)
            return;

        var ghost = HasComp<GhostComponent>(uid);
        if (ghost && !_showOtherGhosts)
            return;

        var position = _transform.GetWorldPosition(xform);
        if (!bounds.Contains(position))
            return;

        var color = RoleTypePrototype.FallbackColor;
        if (TryComp<MindContainerComponent>(uid, out var container)
            && TryComp<MindComponent>(container.Mind, out var mind)
            && _proto.TryIndex(mind.RoleType, out var roleType))
        {
            color = roleType.Color;
        }

        var dead = TryComp<MobStateComponent>(uid, out var mobState) && mobState.CurrentState == MobState.Dead;
        labels.Add(new ReplayNameLabel(position, Name(uid), ckey, color, ghost || dead));
    }

    /// <summary>
    /// Returns the message the chat box should get, hiding local talk that the camera could not hear.
    /// </summary>
    public ChatMessage FilterChatMessage(ChatMessage message)
    {
        if (!_nearbyChatOnly || message.HideChat || CanCameraHear(message))
            return message;

        return new ChatMessage(message.Channel,
            message.Message,
            message.WrappedMessage,
            message.SenderEntity,
            message.SenderKey,
            hideChat: true,
            message.MessageColorOverride,
            message.AudioPath,
            message.AudioVolume,
            message.AllowHyperlinks);
    }

    private bool CanCameraHear(ChatMessage message)
    {
        float range = message.Channel switch
        {
            ChatChannel.Local or ChatChannel.Emotes or ChatChannel.LOOC => SharedChatSystem.VoiceRange,
            ChatChannel.Whisper => SharedChatSystem.WhisperMuffledRange,
            _ => -1f,
        };

        if (range < 0f)
            return true;

        if (!TryGetEntity(message.SenderEntity, out var sender) || !Exists(sender))
            return true;

        var position = _transform.GetMapCoordinates(sender.Value);
        if (position.MapId == MapId.Nullspace || position.MapId != _cameraPosition.MapId)
            return false;

        return (position.Position - _cameraPosition.Position).LengthSquared() <= range * range;
    }
}
