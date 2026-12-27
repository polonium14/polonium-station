using Content.Client._Polonium.Alerts;
using Content.Shared._Polonium.Meme;
using Content.Shared.Alert.Components;
using Content.Shared.GameTicking;
using Robust.Client.Graphics;

namespace Content.Client._Polonium.Meme;

public sealed partial class MemeSystem : SharedMemeSystem
{
    /// <summary>
    /// The colour of everything that belongs to the anomaly. Its lines in the chat and its icons have it too.
    /// </summary>
    public static readonly Color Turquoise = Color.FromHex("#4fd1c5");

    /// <summary>
    /// The same colour used up or not filled yet.
    /// </summary>
    public static readonly Color Dim = Color.FromHex("#56696b");

    [Dependency] private IOverlayManager _overlay = default!;

    public readonly string[] Drafts = { string.Empty, string.Empty, string.Empty };

    private MemeNightmareOverlay? _nightmare;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MemeComponent, GetGenericAlertCounterAmountEvent>(OnGetCounterAmount);
        SubscribeLocalEvent<AlertTooltipEvent>(OnAlertTooltip);
        SubscribeNetworkEvent<RoundRestartCleanupEvent>(_ => Array.Fill(Drafts, string.Empty));

        _nightmare = new MemeNightmareOverlay();
        _overlay.AddOverlay(_nightmare);
    }

    public override void Shutdown()
    {
        base.Shutdown();

        if (_nightmare != null)
            _overlay.RemoveOverlay(_nightmare);
    }

    private void OnGetCounterAmount(Entity<MemeComponent> ent, ref GetGenericAlertCounterAmountEvent args)
    {
        if (args.Handled)
            return;

        if (args.Alert.ID == ent.Comp.AttentionAlert)
            args.Amount = (int) ent.Comp.Attention;
        else if (args.Alert.ID == ent.Comp.TraceAlert)
            args.Amount = (int) ent.Comp.HostGrowth;
    }
}
