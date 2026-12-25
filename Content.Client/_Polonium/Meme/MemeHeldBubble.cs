using System.Linq;
using System.Numerics;
using Content.Client.Chat.UI;
using Content.Client.UserInterface.Systems.Chat;
using Content.Shared._Polonium.Meme;
using Content.Shared.CCVar;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Client._Polonium.Meme;

public sealed partial class MemeHeldBubble : BaseBubble
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IUserInterfaceManager _ui = default!;

    public event Action<int>? OnEdit;
    public event Action<int, string, bool>? OnChange;

    private readonly string[] _drafts;
    private readonly BoxContainer _content;
    private readonly RichTextLabel _name;
    private readonly BoxContainer _rows;
    private readonly BoxContainer _prepared;
    private readonly RichTextLabel _price;
    private readonly Dictionary<int, MemeHeldRow> _rowsById = new();

    private MemeHeldState? _state;
    private int? _preparedFor;
    private bool _affordable;
    private string? _priceText;

    public MemeHeldBubble(EntityUid speaker, string[] drafts) : base(speaker)
    {
        IoCManager.InjectDependencies(this);
        _drafts = drafts;

        _name = CreateText();
        _rows = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 2 };
        _prepared = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 2, Margin = new Thickness(0, 3, 0, 0) };
        _price = CreateText();
        _content = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            // A click that misses the words must not pick someone standing behind the bubble.
            MouseFilter = MouseFilterMode.Stop,
            Children = { _name, _rows, _prepared, _price },
        };
        AddChild(_content);
        Visible = false;
    }

    public static RichTextLabel CreateText()
    {
        return new RichTextLabel
        {
            MaxWidth = SpeechBubble.SpeechMaxWidth,
            HorizontalAlignment = HAlignment.Center,
            OutlineColorOverride = TextOutline.Default.Color,
        };
    }

    public void UpdateState(MemeHeldState state)
    {
        if (_state?.SpeakerName != state.SpeakerName)
        {
            var chat = _ui.GetUIController<ChatUIController>();
            var color = chat.ChatNameColorsEnabled ? chat.GetNameColor(state.SpeakerName) : "white";
            _name.SetMessage(FormattedMessage.FromMarkupOrThrow($"[bold][color={color}]{FormattedMessage.EscapeText(state.SpeakerName)}[/color][/bold]"));
        }

        _state = state;
        Visible = state.Lines.Count > 0;
        foreach (var (id, row) in _rowsById.ToArray())
        {
            if (state.Lines.Any(line => line.Id == id))
                continue;

            row.Orphan();
            _rowsById.Remove(id);
        }

        var affordable = state.Attention >= state.Cost;
        foreach (var line in state.Lines)
        {
            if (!_rowsById.TryGetValue(line.Id, out var row))
            {
                row = new MemeHeldRow(line, ConfigManager.GetCVar(CCVars.SpeechBubbleBackgroundOpacity));
                row.OnEdit += () => OnEdit?.Invoke(line.Id);
                row.OnChange += text => OnChange?.Invoke(line.Id, text, false);
                _rowsById.Add(line.Id, row);
                _rows.AddChild(row);
            }

            row.Update(line, affordable, _timing.CurTime);
        }

        RebuildPrepared(state, affordable);
        UpdatePrice(state, affordable);
    }

    private void RebuildPrepared(MemeHeldState state, bool affordable)
    {
        var next = state.Lines.Find(line => !line.Changed);
        if (next?.Id == _preparedFor && affordable == _affordable)
            return;

        _preparedFor = next?.Id;
        _affordable = affordable;
        _prepared.RemoveAllChildren();
        if (next == null || !affordable)
            return;

        foreach (var draft in _drafts)
        {
            if (string.IsNullOrWhiteSpace(draft))
                continue;

            var text = CreateText();
            text.SetMessage(FormattedMessage.FromUnformatted(draft.Trim()), defaultColor: MemeSystem.Turquoise);
            var use = new MemeBubbleButton(text, ConfigManager.GetCVar(CCVars.SpeechBubbleBackgroundOpacity) / 2f);
            use.OnPressed += _ => OnChange?.Invoke(next.Id, draft, true);
            _prepared.AddChild(use);
        }
    }

    private void UpdatePrice(MemeHeldState state, bool affordable)
    {
        var text = Loc.GetString(!affordable ? "meme-needs-attention"
                : _rowsById.Values.Any(row => row.Editing) ? "meme-mishear-bubble-enter"
                : "meme-mishear-bubble-price",
            ("amount", state.Cost));
        if (text == _priceText)
            return;

        _priceText = text;
        _price.SetMessage(FormattedMessage.FromMarkupOrThrow($"[font size=10]{text}[/font]"), defaultColor: MemeSystem.Turquoise);
    }

    /// <summary>
    /// The height it is given comes from the last frame, so the words must be measured without it.
    /// </summary>
    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        _content.Measure(Vector2Helpers.Infinity);
        ContentSize = _content.DesiredSize;
        return ContentSize;
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        if (_state == null)
            return;

        var now = _timing.CurTime;
        foreach (var row in _rowsById.Values)
        {
            row.UpdateTime(now);
        }

        UpdatePrice(_state, _affordable);
        VerticalOffsetAchieved = VerticalOffset;
        UpdateBubblePosition(args);

        // The words have to stay within reach when the speaker stands at the top of the screen.
        if (this.GetValue<float>(LayoutContainer.MarginTopProperty) < 0f)
            LayoutContainer.SetPosition(this, new Vector2(this.GetValue<float>(LayoutContainer.MarginLeftProperty), 0f));
    }
}

public sealed class MemeBubbleButton : ContainerButton
{
    public MemeBubbleButton(Control text, float opacity)
    {
        var panel = CreatePanel(text, opacity);
        StyleBoxOverride = new StyleBoxEmpty();
        AddChild(panel);
        OnMouseEntered += _ => panel.ModulateSelfOverride = Color.White;
        OnMouseExited += _ => panel.ModulateSelfOverride = Color.White.WithAlpha(opacity);
    }

    public static PanelContainer CreatePanel(Control text, float opacity)
    {
        return new PanelContainer
        {
            StyleClasses = { "speechBox", "sayBox" },
            ModulateSelfOverride = Color.White.WithAlpha(opacity),
            Children = { text },
        };
    }
}

public sealed class MemeHeldRow : BoxContainer
{
    private const float InputWidth = SpeechBubble.SpeechMaxWidth;

    public event Action? OnEdit;
    public event Action<string>? OnChange;

    private readonly float _opacity;
    private readonly MemeBubbleButton _button;
    private readonly RichTextLabel _text;
    private readonly PanelContainer _time;
    private readonly PanelContainer _timeLeft;

    private Control? _field;
    private MemeHeldLine _line;
    private TimeSpan _seen;

    public bool Editing => _field != null;

    public MemeHeldRow(MemeHeldLine line, float opacity)
    {
        _line = line;
        _opacity = opacity;
        Orientation = LayoutOrientation.Vertical;

        _text = MemeHeldBubble.CreateText();
        _button = new MemeBubbleButton(_text, opacity);
        _button.OnPressed += _ =>
        {
            StartEditing();
            OnEdit?.Invoke();
        };
        _timeLeft = new PanelContainer { PanelOverride = new StyleBoxFlat(MemeSystem.Turquoise), HorizontalAlignment = HAlignment.Left };
        _time = new PanelContainer { PanelOverride = new StyleBoxFlat(MemeSystem.Dim), SetHeight = 2, Children = { _timeLeft } };

        AddChild(_button);
        AddChild(_time);
        _text.SetMessage(FormattedMessage.FromUnformatted(line.Text));
    }

    public void Update(MemeHeldLine line, bool affordable, TimeSpan now)
    {
        if (_seen == TimeSpan.Zero || line.Deadline != _line.Deadline)
            _seen = now;

        if (line.Changed && _field != null)
        {
            _field.Orphan();
            _field = null;
            _button.Visible = true;
        }

        if (line.Text != _line.Text)
            _text.SetMessage(FormattedMessage.FromUnformatted(line.Text));

        _line = line;
        _button.Disabled = line.Changed || !affordable;
    }

    private void StartEditing()
    {
        if (_field != null)
            return;

        _button.Visible = false;
        var input = new LineEdit { Text = _line.Text, MinWidth = InputWidth, StyleBoxOverride = new StyleBoxEmpty() };
        input.OnTextEntered += args => OnChange?.Invoke(args.Text);
        _field = MemeBubbleButton.CreatePanel(input, _opacity);
        AddChild(_field);
        _field.SetPositionFirst();
        input.GrabKeyboardFocus();
        input.CursorPosition = _line.Text.Length;
    }

    public void UpdateTime(TimeSpan now)
    {
        var whole = (_line.Deadline - _seen).TotalSeconds;
        var left = whole <= 0 ? 0 : Math.Clamp((_line.Deadline - now).TotalSeconds / whole, 0, 1);
        _time.Visible = !_line.Changed;
        _timeLeft.SetWidth = _time.Width * (float) left;
    }
}
