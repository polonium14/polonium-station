using Content.Shared.FixedPoint;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Timing;

namespace Content.Client._ES.PainFlash;

// Polonium: blood at the edges of the view, it used to paint the whole of it red
public sealed class ESPainFlashOverlay(ShaderInstance shader) : Overlay
{
    public override OverlaySpace Space => OverlaySpace.WorldSpace;
    public override bool RequestScreenTexture => false;

    /// <summary>
    /// The more it hurts already, the less a hit adds, so that a burst does not close the view.
    /// </summary>
    private const float PainScale = 45f;

    private const float MaxPain = 120f;
    private const float FadeRate = 3f;
    private const float RiseRate = 18f;

    private float _painAccumulator;
    private float _shown;

    public void ResetPainAccumulator()
    {
        _painAccumulator = 0;
        _shown = 0;
    }

    public void AddPain(FixedPoint2 inPain)
    {
        _painAccumulator = Math.Clamp(_painAccumulator + inPain.Float(), 5f, MaxPain);
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        _painAccumulator *= MathF.Exp(-args.DeltaSeconds * FadeRate);

        var target = 1f - MathF.Exp(-_painAccumulator / PainScale);
        _shown = target < _shown ? target : target + (_shown - target) * MathF.Exp(-args.DeltaSeconds * RiseRate);
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (_shown < 0.02f)
            return;

        var handle = args.WorldHandle;
        shader.SetParameter("strength", _shown);
        shader.SetParameter("pixel", args.Viewport.RenderScale.X);
        handle.UseShader(shader);
        handle.DrawRect(args.WorldBounds, Color.White);
        handle.UseShader(null);
    }
}
