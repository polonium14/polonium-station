using Content.Shared._Polonium.Meme;
using Content.Shared.CCVar;
using Content.Shared.StatusEffectNew;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client._Polonium.Meme;

public sealed partial class MemeNightmareOverlay : Overlay
{
    private static readonly ProtoId<ShaderPrototype> ShaderProto = "PoloniumMemeNightmare";

    private const float FadeInSpeed = 0.9f;
    private const float PainFadeInSpeed = 8f;
    private const float FadeOutSpeed = 0.45f;
    private const float BeatsPerSecond = 0.8f;
    private const float PainBeatsPerSecond = 1.4f;

    /// <summary>
    /// When the two sounds of a heartbeat are heard in its recording, in seconds.
    /// </summary>
    private const float FirstSwell = 0.02f;
    private const float SecondSwell = 0.34f;

    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IEntityManager _entity = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    private readonly ShaderInstance _shader;
    private bool _punished;
    private float _level;
    private float _darkness;
    private float _pain;
    private float _sinceBeat;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;
    public override bool RequestScreenTexture => false;

    public MemeNightmareOverlay()
    {
        IoCManager.InjectDependencies(this);
        _shader = _proto.Index(ShaderProto).InstanceUnique();
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        var punishment = GetPunishment();
        var captive = _entity.HasComponent<MemeCaptiveComponent>(_player.LocalEntity);
        if (punishment == null && !captive)
        {
            _punished = false;
            _level = Math.Max(0f, _level - args.DeltaSeconds * FadeOutSpeed);
        }
        else
        {
            var change = _level > 0f ? args.DeltaSeconds : 1f;
            _darkness = Approach(_darkness, captive ? 1f : punishment!.Darkness, change);
            _pain = Approach(_pain, punishment == null ? 0f : 1f, change);
            _level = Math.Min(1f, _level + args.DeltaSeconds * (punishment == null ? FadeInSpeed : PainFadeInSpeed));
        }

        if (_level <= 0f)
            return;

        var period = 1f / MathHelper.Lerp(BeatsPerSecond, PainBeatsPerSecond, _pain);
        _sinceBeat += args.DeltaSeconds;
        if (punishment != null && !_punished)
        {
            _punished = true;
            _sinceBeat = period;
        }

        if (_sinceBeat < period)
            return;

        // The sound and the picture start from the same moment, so they can't drift apart.
        _sinceBeat = 0f;
        _entity.System<SharedAudioSystem>().PlayGlobal(punishment?.BeatSound, Filter.Local(), false);
    }

    private MemeNightmareStatusEffectComponent? GetPunishment()
    {
        var status = _entity.System<StatusEffectsSystem>();
        if (!status.HasEffectComp<MemeNightmareStatusEffectComponent>(_player.LocalEntity)
            || !status.TryEffectsWithComp<MemeNightmareStatusEffectComponent>(_player.LocalEntity, out var effects))
            return null;

        MemeNightmareStatusEffectComponent? darkest = null;
        foreach (var effect in effects)
        {
            if (darkest == null || effect.Comp1.Darkness > darkest.Darkness)
                darkest = effect.Comp1;
        }

        return darkest;
    }

    private static float Approach(float value, float target, float change)
    {
        return value < target ? Math.Min(target, value + change) : Math.Max(target, value - change);
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        return _level > 0f && args.Viewport.Eye == _entity.GetComponentOrNull<EyeComponent>(_player.LocalEntity)?.Eye;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var beat = _cfg.GetCVar(CCVars.ReducedMotion)
            ? 0.5f
            : MathF.Min(1f, Swell(_sinceBeat - FirstSwell) + 0.7f * Swell(_sinceBeat - SecondSwell));

        _shader.SetParameter("level", _level * _level * (3f - 2f * _level));
        _shader.SetParameter("beat", beat);
        _shader.SetParameter("darkness", _darkness);
        _shader.SetParameter("pain", _pain);

        var handle = args.WorldHandle;
        handle.UseShader(_shader);
        handle.DrawRect(args.WorldBounds, Color.White);
        handle.UseShader(null);
    }

    private static float Swell(float time)
    {
        const float fill = 0.06f;
        if (time <= 0f)
            return 0f;

        if (time >= fill)
            return MathF.Exp((fill - time) / 0.17f);

        var way = time / fill;
        return way * way * (3f - 2f * way);
    }
}
