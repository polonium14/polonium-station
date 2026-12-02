using Content.Client._Polonium.Replay.UI;
using Content.Client.Ghost;
using Content.Client.Replay.Spectator;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.Player;
using Robust.Client.Replays.Playback;
using Robust.Client.Timing;
using Robust.Client.UserInterface;
using Robust.Shared.Configuration;
using Robust.Shared.ContentPack;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Serialization.Markdown.Mapping;

namespace Content.Client._Polonium.Replay;

/// <summary>
/// Playback, camera and view tools for watching replays.
/// </summary>
public sealed partial class ReplayViewerSystem : EntitySystem
{
    [Dependency] private IReplayPlaybackManager _playback = default!;
    [Dependency] private IClientGameTiming _timing = default!;
    [Dependency] private ILightManager _light = default!;
    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private IInputManager _input = default!;
    [Dependency] private IUserInterfaceManager _ui = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IResourceManager _res = default!;
    [Dependency] private ISerializationManager _serialization = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private GhostSystem _ghost = default!;
    [Dependency] private ReplaySpectatorSystem _spectator = default!;

    public static readonly float[] Speeds = [0.25f, 0.5f, 1f, 2f, 4f, 8f, 16f];
    private const int NormalSpeedIndex = 2;

    public static readonly TimeSpan ShortSkip = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan LongSkip = TimeSpan.FromSeconds(30);

    private int _speedIndex = NormalSpeedIndex;

    // The engine pauses playback while a long jump is spread over several ticks, so this remembers what to do after it.
    private bool? _playAfterScrub;

    public bool Active => _playback.Replay != null;

    /// <summary>
    /// Whether the replay plays or will play again once the current jump in time finishes.
    /// </summary>
    public bool IsPlaying => _playAfterScrub ?? _playback.Playing;
    public int SpeedIndex => _speedIndex;
    public float Speed => Speeds[_speedIndex];

    public override void Initialize()
    {
        base.Initialize();

        _playback.ReplayPlaybackStarted += OnPlaybackStarted;
        _playback.ReplayPlaybackStopped += OnPlaybackStopped;
        _playback.AfterSetTick += OnAfterSetTick;

        InitializeView();
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _playback.ReplayPlaybackStarted -= OnPlaybackStarted;
        _playback.ReplayPlaybackStopped -= OnPlaybackStopped;
        _playback.AfterSetTick -= OnAfterSetTick;

        ShutdownView();
    }

    private void OnPlaybackStarted(MappingDataNode metadata, List<object> messages)
    {
        SetSpeedIndex(NormalSpeedIndex);
        ReadRoundInfo(metadata, _ui.GetUIController<ReplayViewerUIController>().TakeFinalMetadata());
        LoadBookmarks(metadata);
        RegisterInput();
        StartView();
    }

    private void OnPlaybackStopped()
    {
        _speedIndex = NormalSpeedIndex;
        _playAfterScrub = null;
        _timing.TimeScale = 1f;

        UnregisterInput();
        StopView();
        ForgetFollow();
        ClearRoundInfo();
        ClearBookmarks();
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (!Active)
            return;

        if (!MathHelper.CloseTo(_timing.TimeScale, 1f / Speed))
            ApplySpeed();

        if (_playAfterScrub is { } play && _playback.ScrubbingTarget == null)
        {
            _playAfterScrub = null;
            _playback.Playing = play;
        }

        UpdateCamera();
        UpdateGhosts();
        KeepLightingOff();
    }

    public void SetSpeedIndex(int index)
    {
        _speedIndex = Math.Clamp(index, 0, Speeds.Length - 1);
        ApplySpeed();
    }

    public void ChangeSpeed(int steps)
    {
        SetSpeedIndex(_speedIndex + steps);
    }

    public void ResetSpeed()
    {
        SetSpeedIndex(NormalSpeedIndex);
    }

    private void ApplySpeed()
    {
        _timing.TimeScale = 1f / Speed;
    }

    public void TogglePlaying()
    {
        if (_playback.Replay is not { } replay)
            return;

        if (_playback.ScrubbingTarget != null)
        {
            _playAfterScrub = !IsPlaying;
            return;
        }

        if (!_playback.Playing && replay.CurrentIndex >= replay.Count - 1)
            _playback.SetIndex(0, pausePlayback: false);

        _playback.Playing = !_playback.Playing;
    }

    public TimeSpan GetCurrentTime()
    {
        if (_playback.Replay is not { } replay || replay.CurrentIndex < 0)
            return TimeSpan.Zero;

        var index = Math.Clamp(_playback.ScrubbingTarget ?? replay.CurrentIndex, 0, replay.Count - 1);
        return replay.ReplayTime[index];
    }

    public TimeSpan GetDuration()
    {
        return _playback.Replay is { } replay ? replay.ReplayTime[^1] : TimeSpan.Zero;
    }

    public void Skip(TimeSpan delta)
    {
        SeekTo(GetCurrentTime() + delta);
    }

    public void SeekTo(TimeSpan time)
    {
        if (_playback.Replay == null)
            return;

        var playing = IsPlaying;
        _playback.SetIndex(_playback.GetIndex(time), pausePlayback: false);
        if (_playback.ScrubbingTarget != null)
        {
            _playAfterScrub = playing;
            return;
        }

        _playAfterScrub = null;
        _playback.Playing = playing;
    }

    public void StepTicks(int ticks)
    {
        if (_playback.Replay is not { } replay)
            return;

        _playAfterScrub = null;
        _playback.SetIndex((_playback.ScrubbingTarget ?? replay.CurrentIndex) + ticks);
    }
}
