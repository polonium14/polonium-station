using System.Linq;
using Content.Shared._Polonium.Chat;
using Content.Shared.Chat.TypingIndicator;
using Content.Shared.GameTicking;
using Robust.Client.GameObjects;
using Robust.Shared.Player;

namespace Content.Client._Polonium.Chat;

/// <summary>
/// Changes the typing indicators only the local player sees. People whose words are held back from them seem to be
/// still typing, and someone they have an eye on keeps a coloured indicator.
/// </summary>
public sealed partial class TypingMaskSystem : EntitySystem
{
    [Dependency] private AppearanceSystem _appearance = default!;

    private readonly HashSet<EntityUid> _masked = new();
    private readonly Dictionary<EntityUid, Color> _marked = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeNetworkEvent<TypingMaskEvent>(OnMask);
        SubscribeNetworkEvent<RoundRestartCleanupEvent>(OnRestart);
        SubscribeLocalEvent<LocalPlayerDetachedEvent>(OnDetached);
    }

    public bool IsMasked(EntityUid uid)
    {
        return _masked.Contains(uid);
    }

    /// <summary>
    /// Shows someone's indicator all the time and in this colour, null to stop.
    /// </summary>
    public void Mark(EntityUid uid, Color? color)
    {
        if (color is { } mark)
            _marked[uid] = mark;
        else
            _marked.Remove(uid);

        Refresh(uid);
    }

    /// <summary>
    /// Puts what the local player should see in place of the real state and returns the colour of the indicator.
    /// </summary>
    public Color Apply(EntityUid uid, ref TypingIndicatorState state)
    {
        if (_masked.Contains(uid))
            state = TypingIndicatorState.Typing;

        if (!_marked.TryGetValue(uid, out var color))
            return Color.White;

        if (state == TypingIndicatorState.None)
            state = TypingIndicatorState.Idle;

        return color;
    }

    private void OnMask(TypingMaskEvent args)
    {
        if (!TryGetEntity(args.Speaker, out var speaker))
            return;

        if (args.Typing ? _masked.Add(speaker.Value) : _masked.Remove(speaker.Value))
            Refresh(speaker.Value);
    }

    private void OnRestart(RoundRestartCleanupEvent args)
    {
        _masked.Clear();
        _marked.Clear();
    }

    private void OnDetached(LocalPlayerDetachedEvent args)
    {
        var changed = _masked.Concat(_marked.Keys).ToArray();
        _masked.Clear();
        _marked.Clear();
        foreach (var uid in changed)
        {
            Refresh(uid);
        }
    }

    private void Refresh(EntityUid uid)
    {
        if (TryComp<AppearanceComponent>(uid, out var appearance))
            _appearance.QueueUpdate(uid, appearance);
    }
}
