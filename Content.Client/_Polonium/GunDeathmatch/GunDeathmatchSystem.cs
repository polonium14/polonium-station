using Content.Client._Polonium.GunDeathmatch.UI;
using Content.Client.UserInterface.Systems.Chat;
using Content.Shared._Polonium.GunDeathmatch;
using Content.Shared.Mobs.Systems;
using Content.Shared.StatusIcon;
using Content.Shared.StatusIcon.Components;
using Robust.Client.GameObjects;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client._Polonium.GunDeathmatch;

/// <summary>
/// Shows the level or the mark of the team over every fighter in sight, lets the remains fade out and passes the news on to <see cref="GunDeathmatchUIController"/>.
/// </summary>
public sealed partial class GunDeathmatchSystem : SharedGunDeathmatchSystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IUserInterfaceManager _ui = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    private static readonly ResPath Icons = new("/Textures/_Polonium/Interface/Misc/gun_deathmatch.rsi");

    /// <summary>
    /// Signs that stand next to the names in the kill feed.
    /// </summary>
    public static readonly ResPath FeedIcons = new("/Textures/_Polonium/Interface/Misc/kill_feed.rsi");

    // The number stands right on the head and the mark right on the number.
    private const int IconLeft = 8;
    private const int MarkOffset = -8;

    private static readonly StatusIconData LeaderIcon = CreateIcon("leader", MarkOffset);
    private static readonly StatusIconData ProtectedIcon = CreateIcon("protected", MarkOffset);

    private static readonly string[] Medals = ["", "-gold", "-silver", "-bronze"];

    private readonly Dictionary<(int Level, int Place), StatusIconData> _levels = [];
    private readonly Dictionary<ProtoId<GunDeathmatchTeamPrototype>, StatusIconData> _teams = [];

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GunDeathmatchFighterComponent, GetStatusIconsEvent>(OnGetStatusIcons);
        SubscribeLocalEvent<GunDeathmatchMatchComponent, ComponentStartup>((_, _, _) => SetKillFeed(true));
        SubscribeLocalEvent<GunDeathmatchMatchComponent, ComponentShutdown>((_, _, _) => SetKillFeed(false));
        SubscribeNetworkEvent<GunDeathmatchScoredEvent>(ev => Controller.OnScored(ev));
        SubscribeNetworkEvent<GunDeathmatchLevelChangedEvent>(ev => Controller.OnLevelChanged(ev));
        SubscribeNetworkEvent<GunDeathmatchDiedEvent>(ev => Controller.OnDied(ev));
        SubscribeNetworkEvent<GunDeathmatchAnnouncementEvent>(ev => Controller.OnAnnouncement(ev));
    }

    private GunDeathmatchUIController Controller => _ui.GetUIController<GunDeathmatchUIController>();

    private void SetKillFeed(bool offered)
    {
        _ui.GetUIController<ChatUIController>().SetKillFeed(offered);
    }

    private static StatusIconData CreateIcon(string state, int offset)
    {
        return new StatusIconData
        {
            Icon = new SpriteSpecifier.Rsi(Icons, state),
            LocationPreference = StatusIconLocationPreference.Fixed,
            Offset = offset,
            OffsetHorizontal = IconLeft,
        };
    }

    private void OnGetStatusIcons(Entity<GunDeathmatchFighterComponent> ent, ref GetStatusIconsEvent args)
    {
        if (_mobState.IsDead(ent))
            return;

        // The player reads the level of their own and of their team at the top of the screen.
        if (ent.Comp.Team is { } team && AreTeammates(ent, _player.LocalEntity))
        {
            if (!_teams.TryGetValue(team, out var mark))
                _teams[team] = mark = CreateIcon(_proto.Index(team).Mark, 0);

            args.StatusIcons.Add(mark);
        }
        else if (ent.Owner != _player.LocalEntity)
        {
            var shown = (ent.Comp.Level, ent.Comp.Place);
            if (!_levels.TryGetValue(shown, out var level))
                _levels[shown] = level = CreateIcon($"level-{ent.Comp.Level}{Medals[ent.Comp.Place]}", 0);

            args.StatusIcons.Add(level);
        }

        if (IsProtected(ent.Comp))
            args.StatusIcons.Add(ProtectedIcon);
        else if (ent.Comp.Leader)
            args.StatusIcons.Add(LeaderIcon);
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var fadeFrom = Timing.CurTime + GunDeathmatchLitterComponent.FadeTime;
        var query = EntityQueryEnumerator<GunDeathmatchLitterComponent, SpriteComponent>();
        while (query.MoveNext(out var uid, out var litter, out var sprite))
        {
            if (litter.RemoveAt > fadeFrom)
                continue;

            var left = Math.Max((litter.RemoveAt - Timing.CurTime) / GunDeathmatchLitterComponent.FadeTime, 0);
            _sprite.SetColor((uid, sprite), sprite.Color.WithAlpha(MathF.Min(sprite.Color.A, (float) left)));
        }
    }
}
