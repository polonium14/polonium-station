using Content.Shared._Polonium.PulseDemon;
using Content.Shared.Alert.Components;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Player;

namespace Content.Client._Polonium.PulseDemon;

public sealed partial class PulseDemonSystem : SharedPulseDemonSystem
{
    [Dependency] private IOverlayManager _overlay = default!;
    [Dependency] private IPlayerManager _player = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PulseDemonComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<PulseDemonComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<PulseDemonComponent, LocalPlayerAttachedEvent>(OnAttached);
        SubscribeLocalEvent<PulseDemonComponent, LocalPlayerDetachedEvent>(OnDetached);
        SubscribeLocalEvent<PulseDemonComponent, GetGenericAlertCounterAmountEvent>(OnGetCounterAmount);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _overlay.RemoveOverlay<PulseDemonCableOverlay>();
    }

    private void OnStartup(Entity<PulseDemonComponent> ent, ref ComponentStartup args)
    {
        if (ent.Owner == _player.LocalEntity)
            AddOverlay();
    }

    private void OnShutdown(Entity<PulseDemonComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Owner == _player.LocalEntity)
            _overlay.RemoveOverlay<PulseDemonCableOverlay>();
    }

    private void OnAttached(Entity<PulseDemonComponent> ent, ref LocalPlayerAttachedEvent args)
    {
        AddOverlay();
    }

    private void OnDetached(Entity<PulseDemonComponent> ent, ref LocalPlayerDetachedEvent args)
    {
        _overlay.RemoveOverlay<PulseDemonCableOverlay>();
    }

    private void AddOverlay()
    {
        if (!_overlay.HasOverlay<PulseDemonCableOverlay>())
            _overlay.AddOverlay(new PulseDemonCableOverlay());
    }

    private void OnGetCounterAmount(Entity<PulseDemonComponent> ent, ref GetGenericAlertCounterAmountEvent args)
    {
        if (!args.Handled && args.Alert.ID == ent.Comp.ChargeAlert)
            args.Amount = (int) (ent.Comp.Charge / 1000f);
    }
}
