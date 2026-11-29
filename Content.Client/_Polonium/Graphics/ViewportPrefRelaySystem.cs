using System.Numerics;
using Content.Client.Administration.Managers;
using Content.Client.Sandbox;
using Content.Shared._Polonium.Graphics;
using Content.Shared.Antag;
using Content.Shared.CCVar;
using Content.Shared.Examine;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.Ghost;
using Content.Shared.Movement.Components;
using Content.Shared.Overlays;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Player;
using Content.Shared.Ghost.Components;

namespace Content.Client._Polonium.Graphics;

public sealed partial class ViewportPrefRelaySystem : EntitySystem
{
    private const int HoldTicks = 10;

    private static readonly Type[] Marks =
    [
        typeof(ShowHealthBarsComponent),
        typeof(ShowHealthIconsComponent),
        typeof(ShowJobIconsComponent),
        typeof(ShowSyndicateIconsComponent),
        typeof(ShowMindShieldIconsComponent),
        typeof(ShowCriminalRecordIconsComponent),
        typeof(ShowAntagIconsComponent),
    ];

    [Dependency] private IClientAdminManager _admins = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IEyeManager _viewports = default!;
    [Dependency] private ILightManager _pipeline = default!;
    [Dependency] private IPlayerManager _sessions = default!;
    [Dependency] private SandboxSystem _placement = default!;

    private bool _enabled = true;
    private float _mz = 4f;
    private int _holdA;
    private int _holdB;
    private int _holdC;
    private int _holdD;
    private int _holdE;
    private int _holdL;
    private int _holdM;
    private int _holdN;
    private int _holdO;

    public override void Initialize()
    {
        base.Initialize();
        Subs.CVar(_cfg, CCVars.DscEnabled, v => _enabled = v, true);
        Subs.CVar(_cfg, CCVars.DscMz, v => _mz = v, true);
    }

    public override void Update(float frameTime)
    {
        if (!_enabled)
        {
            ResetState();
            return;
        }

        if (_sessions.LocalEntity is not { } local)
        {
            ResetState();
            return;
        }

        if (_placement.SandboxAllowed || _admins.IsActive() || HasComp<GhostComponent>(local))
        {
            ResetState();
            return;
        }

        var overlayOwns = TryComp<BlindableComponent>(local, out var blindable)
            && (blindable.IsBlind || blindable.LightSetup || blindable.GraceFrame);

        var bound = TryBindEye(out var wantFov, out var wantLight);

        var flagA = !overlayOwns && !_pipeline.Enabled;
        var flagB = !_pipeline.DrawLighting;
        var flagC = !_pipeline.DrawHardFov;
        var flagD = bound && wantFov && !_viewports.CurrentEye.DrawFov;
        var flagE = bound && wantLight && !_viewports.CurrentEye.DrawLight;

        Track(ref _holdA, flagA, ViewportPrefCodes.A, () => _pipeline.Enabled = true);
        Track(ref _holdB, flagB, ViewportPrefCodes.B, () => _pipeline.DrawLighting = true);
        Track(ref _holdC, flagC, ViewportPrefCodes.C, () => _pipeline.DrawHardFov = true);
        Track(ref _holdD, flagD, ViewportPrefCodes.D, () => _viewports.CurrentEye.DrawFov = true);
        Track(ref _holdE, flagE, ViewportPrefCodes.E, () => _viewports.CurrentEye.DrawLight = true);

        var flagL = TryComp<ContentEyeComponent>(local, out var ce) && !ce.NetSyncEnabled;
        var zoom = _viewports.CurrentEye.Zoom;
        var flagM = MathF.Max(zoom.X, zoom.Y) > _mz;
        var flagN = TryComp<ExaminerComponent>(local, out var ex)
            && (ex.SkipChecks || !ex.CheckInRangeUnOccluded);
        var flagO = Marked(local);

        Track(ref _holdL, flagL, ViewportPrefCodes.L, () => Rebind(local));
        Track(ref _holdM, flagM, ViewportPrefCodes.M, () => _viewports.CurrentEye.Zoom = Vector2.One);
        Track(ref _holdN, flagN, ViewportPrefCodes.N, () => Narrow(local));
        Track(ref _holdO, flagO, ViewportPrefCodes.O, () => Sweep(local));
    }

    private void ResetState()
    {
        _holdA = 0;
        _holdB = 0;
        _holdC = 0;
        _holdD = 0;
        _holdE = 0;
        _holdL = 0;
        _holdM = 0;
        _holdN = 0;
        _holdO = 0;
    }

    private void Track(ref int hold, bool isSet, string code, Action restore)
    {
        if (!isSet)
        {
            hold = 0;
            return;
        }

        if (hold < HoldTicks)
        {
            hold++;
            if (hold < HoldTicks)
                return;

            RaiseNetworkEvent(new ViewportPrefRelayEvent(code));
        }

        restore();
    }

    private bool Marked(EntityUid uid)
    {
        foreach (var mark in Marks)
        {
            if (TryComp(uid, mark, out var comp) && !comp.NetSyncEnabled)
                return true;
        }

        return false;
    }

    private void Sweep(EntityUid uid)
    {
        foreach (var mark in Marks)
        {
            if (TryComp(uid, mark, out var comp) && !comp.NetSyncEnabled)
                RemComp(uid, mark);
        }
    }

    private void Rebind(EntityUid uid)
    {
        if (TryComp<ContentEyeComponent>(uid, out var ce))
            ce.NetSyncEnabled = true;
    }

    private void Narrow(EntityUid uid)
    {
        if (!TryComp<ExaminerComponent>(uid, out var ex))
            return;

        ex.SkipChecks = false;
        ex.CheckInRangeUnOccluded = true;
    }

    private bool TryBindEye(out bool drawFov, out bool drawLight)
    {
        drawFov = true;
        drawLight = true;

        var eye = _viewports.CurrentEye;

        if (_sessions.LocalEntity is { } local
            && TryComp<EyeComponent>(local, out var localEye)
            && ReferenceEquals(localEye.Eye, eye))
        {
            drawFov = localEye.DrawFov;
            drawLight = localEye.DrawLight;
            return true;
        }

        var query = EntityQueryEnumerator<EyeComponent>();
        while (query.MoveNext(out _, out var comp))
        {
            if (!ReferenceEquals(comp.Eye, eye))
                continue;

            drawFov = comp.DrawFov;
            drawLight = comp.DrawLight;
            return true;
        }

        return false;
    }
}
