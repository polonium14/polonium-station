using System.IO;
using System.Linq;
using System.Numerics;
using Content.Client.Replay.UI;
using Content.Client.UserInterface.Systems.Actions.Widgets;
using Robust.Client.Replays.Loading;
using Robust.Client.Replays.Playback;
using Robust.Client.UserInterface.Controllers;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Replays;
using Robust.Shared.Serialization.Markdown;
using Robust.Shared.Serialization.Markdown.Mapping;

namespace Content.Client._Polonium.Replay.UI;

/// <summary>
/// Opens the replay tool window and keeps the HUD around the replay bar tidy.
/// </summary>
public sealed partial class ReplayViewerUIController : UIController, IOnStateEntered<ReplaySpectateEntityState>, IOnStateExited<ReplaySpectateEntityState>
{
    [Dependency] private IReplayPlaybackManager _playback = default!;
    [Dependency] private IReplayLoadManager _load = default!;
    [Dependency] private IEntityManager _entMan = default!;
    [Dependency] private ILogManager _logManager = default!;

    private const float BarGap = 4f;

    private ISawmill _sawmill = default!;
    private ReplayToolsWindow? _window;
    private ActionsBar? _actions;
    private Thickness _actionsMargin;
    private MappingDataNode? _finalMetadata;

    public override void Initialize()
    {
        base.Initialize();

        _sawmill = _logManager.GetSawmill("replay.viewer");
        _load.LoadOverride += OnLoadOverride;
        _playback.ReplayPlaybackStopped += OnPlaybackStopped;
    }

    // Replays are usually loaded from the main menu, before the entity systems exist, so the final metadata is read here.
    private void OnLoadOverride(IReplayFileReader reader)
    {
        _finalMetadata = null;

        try
        {
            if (!reader.Exists(ReplayConstants.FileMetaFinal))
                return;

            using var stream = reader.Open(ReplayConstants.FileMetaFinal);
            using var text = new StreamReader(stream);
            _finalMetadata = DataNodeParser.ParseYamlStream(text).FirstOrDefault()?.Root as MappingDataNode;
        }
        catch (Exception e)
        {
            _sawmill.Warning($"Could not read the final replay metadata: {e}");
        }
    }

    /// <summary>
    /// Hands over the final metadata of the replay that is being started.
    /// </summary>
    public MappingDataNode? TakeFinalMetadata()
    {
        var metadata = _finalMetadata;
        _finalMetadata = null;
        return metadata;
    }

    public void OnStateEntered(ReplaySpectateEntityState state)
    {
        if (UIManager.ActiveScreen is not { } screen
            || screen.GetWidget<ReplayControlBar>() is not { } bar
            || screen.GetWidget<ActionsBar>() is not { } actions)
            return;

        // The actions of the watched player sit in the top left corner too, so move them below the bar.
        bar.Measure(Vector2Helpers.Infinity);
        _actions = actions;
        _actionsMargin = actions.Margin;
        actions.Margin = new Thickness(_actionsMargin.Left,
            _actionsMargin.Top + bar.DesiredSize.Y + BarGap,
            _actionsMargin.Right,
            _actionsMargin.Bottom);
    }

    public void OnStateExited(ReplaySpectateEntityState state)
    {
        if (_actions == null)
            return;

        _actions.Margin = _actionsMargin;
        _actions = null;
    }

    private void OnPlaybackStopped()
    {
        // The tabs talk to the viewer system, which is created anew for every replay.
        _window?.Close();
        _window = null;
    }

    public bool IsTabOpen(ReplayToolsTab tab)
    {
        return _window is { IsOpen: true } && _window.CurrentTab == tab;
    }

    public void ToggleTab(ReplayToolsTab tab)
    {
        if (IsTabOpen(tab))
        {
            _window!.Close();
            return;
        }

        OpenTab(tab);
    }

    public void OpenTab(ReplayToolsTab tab)
    {
        if (_playback.Replay == null)
            return;

        if (_window == null)
        {
            _window = new ReplayToolsWindow();
            _window.SetRoundInfo(GetRoundInfo());
            _window.SelectTab(tab);
            OpenBelowBar(_window);
        }
        else
        {
            _window.SelectTab(tab);
            if (!_window.IsOpen)
                _window.Open();
        }

        if (tab == ReplayToolsTab.Search)
            _window.FocusSearch();
    }

    private void OpenBelowBar(ReplayToolsWindow window)
    {
        if (UIManager.ActiveScreen?.GetWidget<ReplayControlBar>() is not { Visible: true } bar)
        {
            window.OpenToLeft();
            return;
        }

        var top = bar.GlobalPosition.Y + bar.Size.Y + BarGap;
        var free = UIManager.WindowRoot.Size.Y - top - BarGap;
        window.SetHeight = Math.Max(window.MinHeight, Math.Min(window.SetHeight, free));
        window.Open(new Vector2(bar.GlobalPosition.X, top));
    }

    private string? GetRoundInfo()
    {
        var viewer = _entMan.System<ReplayViewerSystem>();
        if (viewer.RoundId == null && viewer.RoundMap == null && viewer.RoundMode == null)
            return null;

        return Loc.GetString("replay-viewer-round-info",
            ("round", viewer.RoundId ?? "?"),
            ("map", viewer.RoundMap ?? "?"),
            ("mode", viewer.RoundMode ?? "?"));
    }
}
