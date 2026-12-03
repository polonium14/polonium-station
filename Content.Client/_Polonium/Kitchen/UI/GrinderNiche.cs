using System.Numerics;
using Content.Client._Polonium.UserInterface.PixelUi;
using Content.Client._Polonium.UserInterface.PixelUi.Controls;
using Content.Client._Polonium.UserInterface.PixelUi.Sprites;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Input;
using Robust.Shared.Random;

namespace Content.Client._Polonium.Kitchen.UI;

/// <summary>
/// The niche under the spout: the vessel on the tray and the stream that runs into it.
/// </summary>
// TODO: BarDispenserBay keeps a vessel the same way: it drops in, the held one is shown as a ghost, the taken one
// rises and fades, and the same three tooltips are told apart. Move that into a control of the kit
// when a third device takes a vessel.
public sealed partial class GrinderNiche : Control
{
    [Dependency] private IEntityManager _entMan = default!;
    [Dependency] private IRobustRandom _random = default!;

    private const int Left = 70;
    private const int Top = 206;

    public static readonly UIBox2i Area = UIBox2i.FromDimensions(Left, Top, 76, 80);

    private const int Axis = GrinderArt.SpoutX - Left;
    private const int Spout = GrinderArt.SpoutBottom - Top;
    private const int Tray = GrinderArt.TrayTop - Top;
    private const int StreamEnd = Tray - 12;
    private const int Scale = GrinderArt.SpriteScale;
    private const int DropIn = 10;
    private const int LeaveRise = 8;
    private const float DropTime = 0.16f;
    private const float LeaveTime = 0.2f;
    private const float StreamSpeed = 24f;
    private const float SplashRate = 30f;
    private const float GhostAlpha = 0.45f;

    private static readonly UIBox2i Stand = UIBox2i.FromDimensions(72 - Left, 232 - Top, 72, 52);
    private static readonly Color Outline = Color.White.WithAlpha(0.22f);
    private static readonly Vector3 White = new(255f);
    private static readonly LocId TakeTip = "polonium-grinder-vessel-take";
    private static readonly LocId PutTip = "polonium-grinder-vessel-put";
    private static readonly LocId NoHandTip = "polonium-grinder-hand-empty";

    private readonly PixelSpriteMeasurer _sprites;
    private readonly GrinderMassPainter _massPainter;
    private readonly PixelEntityPainter _vesselPainter;
    private readonly PixelParticles _splash;
    private readonly string _takeTip;
    private readonly string _noHandTip;
    private EntityUid? _vessel;
    private EntityUid? _leaving;
    private EntityUid? _hand;
    private GrinderStream _stream;
    private string _putTip = string.Empty;
    private string _putName = string.Empty;
    private float _settled = 1f;
    private float _leave;
    private float _clock;
    private bool _busy;
    private bool _reduced;
    private bool _opened;
    private bool _hovered;
    private bool _clickable;

    /// <summary>
    /// Raised by a click. It carries true when the niche is empty and the held vessel should go in.
    /// </summary>
    public event Action<bool>? OnPressed;

    /// <param name="massPainter">Tells the stream which colours the grains of a dry mass have.</param>
    public GrinderNiche(PixelSpriteMeasurer sprites, PixelEntityPainter vesselPainter, GrinderMassPainter massPainter)
    {
        IoCManager.InjectDependencies(this);

        _sprites = sprites;
        _vesselPainter = vesselPainter;
        _massPainter = massPainter;
        _takeTip = Loc.GetString(TakeTip);
        _noHandTip = Loc.GetString(NoHandTip);

        MouseFilter = MouseFilterMode.Pass;

        _splash = new PixelParticles();
        AddChild(_splash);
    }

    /// <summary>
    /// Brings the niche up to date with the grinder and moves everything in it on by one frame.
    /// </summary>
    /// <param name="stream">The mass that leaves the jug.</param>
    public void Advance(GrinderDeviceModel model, GrinderStream stream, float delta, bool reduced)
    {
        _clock += delta;
        _reduced = reduced;
        _stream = stream;
        _busy = model.Busy;
        _hand = model.HandVessel;

        if (model.Vessel != _vessel)
        {
            var shown = _opened && !reduced;
            if (_vessel != null && shown)
            {
                _leaving = _vessel;
                _leave = 0f;
            }

            _vessel = model.Vessel;
            _settled = _vessel != null && shown ? 0f : 1f;
        }

        _opened = true;
        _settled = MathF.Min(1f, _settled + delta / DropTime);
        if (_leaving != null)
        {
            _leave += delta / LeaveTime;
            if (_leave >= 1f || reduced)
                _leaving = null;
        }

        if (!reduced && stream.Pour > 0.1f && stream.Pour < 0.9f && _random.Prob(MathF.Min(1f, delta * SplashRate)))
        {
            _splash.Add(
                new Vector2(Axis + _random.NextFloat(-3f, 3f), StreamEnd - 2f),
                new Vector2(_random.NextFloat(-15f, 15f), -20f - _random.NextFloat(25f)),
                0.25f,
                1,
                GrinderArt.ToColor(Vector3.Lerp(stream.Color, White, 0.3f)),
                gravity: 200f);
        }

        UpdateHint();
    }

    private void UpdateHint()
    {
        _clickable = _vessel != null ? !_busy : _hand != null;
        this.SetClickable(_clickable);

        if (_vessel != null)
        {
            this.SetLiveToolTip(_busy ? null : _takeTip);
            return;
        }

        if (_hand is not { } hand || !_entMan.TryGetComponent(hand, out MetaDataComponent? meta))
        {
            this.SetLiveToolTip(_noHandTip);
            return;
        }

        if (meta.EntityName != _putName)
        {
            _putName = meta.EntityName;
            _putTip = Loc.GetString(PutTip, ("name", _putName));
        }

        this.SetLiveToolTip(_putTip);
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        var canvas = new PixelCanvas(handle, UIScale);
        DrawStream(canvas);

        if (_vessel is { } vessel)
        {
            var above = 1f - _settled;
            DrawVessel(canvas, vessel, Tray - PixelMath.Round(above * above * DropIn), 0.4f + 0.6f * _settled);
        }
        else if (_leaving == null)
        {
            if (_hand is { } hand && _hovered)
                DrawVessel(canvas, hand, Tray, GhostAlpha);
            else
                DrawOutline(canvas);
        }

        if (_leaving is { } leaving)
            DrawVessel(canvas, leaving, Tray - PixelMath.Round(_leave * LeaveRise), 1f - _leave);
    }

    private void DrawStream(PixelCanvas canvas)
    {
        if (_reduced || _stream.Pour <= 0f || _stream.Pour >= 1f)
            return;

        var step = (int) MathF.Floor(_clock * StreamSpeed);
        var color = _stream.Color;
        for (var y = Spout; y < StreamEnd; y++)
        {
            switch (_stream.Kind)
            {
                case GrinderMassKind.Paste:
                    var width = ((y - step) & 7) < 5 ? 5 : 3;
                    canvas.Rect(Axis - width / 2, y, width, 1, GrinderArt.ToColor(color));
                    canvas.Rect(Axis - width / 2, y, 1, 1, GrinderArt.ToColor(Vector3.Lerp(color, White, 0.3f)));
                    break;
                case GrinderMassKind.Powder:
                    for (var grain = 0; grain < 4; grain++)
                    {
                        var pick = GrinderMassPainter.Hash(grain, y - step * 3, 41);
                        if (pick < 0.5)
                            canvas.Rect(Axis - 2 + (int) (pick * 40) % 5, y, 1, 1, GrinderArt.ToColor(_massPainter.CrumbColor(GrinderMassPainter.Hash(grain, y - step * 3, 43))));
                    }

                    break;
                default:
                    canvas.Rect(Axis - 2, y, 4, 1, GrinderArt.ToColor(color));
                    canvas.Rect(Axis - 2, y, 1, 1, GrinderArt.ToColor(Vector3.Lerp(color, White, 0.5f)));
                    canvas.Rect(Axis + 1, y, 1, 1, GrinderArt.ToColor(Vector3.Lerp(color, Vector3.Zero, 0.2f)));
                    break;
            }
        }
    }

    /// <summary>
    /// Marks the place where a vessel goes while the tray is empty.
    /// </summary>
    private static void DrawOutline(PixelCanvas canvas)
    {
        for (var i = 0; i < 5; i++)
        {
            canvas.Rect(Axis - 14 + i * 6, Tray - 30, 3, 1, Outline);
            canvas.Rect(Axis - 14 + i * 6, Tray - 3, 3, 1, Outline);
            canvas.Rect(Axis - 15, Tray - 29 + i * 6, 1, 3, Outline);
            canvas.Rect(Axis + 14, Tray - 29 + i * 6, 1, 3, Outline);
        }
    }

    /// <summary>
    /// Draws the vessel so that the visible part of its sprite stands on the given line under the spout.
    /// </summary>
    private void DrawVessel(PixelCanvas canvas, EntityUid uid, int tray, float alpha)
    {
        if (_entMan.Deleted(uid) || !_entMan.HasComponent<SpriteComponent>(uid))
            return;

        var info = _sprites.Get(uid);
        _vesselPainter.Draw(canvas, uid, Axis - info.CenterX * Scale, tray - (info.Bottom + 1) * Scale, Scale, alpha: alpha);
    }

    protected override bool HasPoint(Vector2 point)
    {
        var art = PixelLayout.PointToArt(UIScale, point);
        if (_vessel is not { } vessel)
            return Stand.Contains(art);

        var info = _sprites.Get(vessel);
        var width = info.Width * Scale;
        var height = info.Height * Scale;
        return UIBox2i.FromDimensions(Axis - width / 2 - 2, Tray - height - 2, width + 4, height + 2).Contains(art);
    }

    protected override void MouseEntered()
    {
        base.MouseEntered();

        _hovered = true;
    }

    protected override void MouseExited()
    {
        base.MouseExited();

        _hovered = false;
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);

        if (args.Function != EngineKeyFunctions.UIClick || !_clickable)
            return;

        OnPressed?.Invoke(_vessel == null);
        args.Handle();
    }
}
