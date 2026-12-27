using System.Numerics;
using Content.Client._Polonium.Replay.UI;
using Content.Client.Gameplay;
using Content.Client.UserInterface.Screens;
using Content.Shared._Polonium.GunDeathmatch;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controllers;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client._Polonium.GunDeathmatch.UI;

public sealed partial class GunDeathmatchUIController : UIController, IOnStateExited<GameplayState>
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    private static readonly Color GainColor = Color.FromHex("#FFD9A0");
    private static readonly Color LossColor = Color.FromHex("#FF7A66");

    private const float HudTop = 10f;

    // Below the middle of the screen, so that it does not cover the place of death.
    private const float CardHeight = 0.62f;

    private GunDeathmatchHud? _hud;
    private GunDeathmatchDeathCard? _card;

    /// <summary>
    /// The body the card is about. It goes away with the next one.
    /// </summary>
    private EntityUid? _cardBody;

    public void OnStateExited(GameplayState state)
    {
        _hud?.Orphan();
        _hud = null;
        CloseCard();
    }

    public override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        var query = EntityManager.EntityQueryEnumerator<GunDeathmatchMatchComponent>();
        if (UIManager.ActiveScreen is not InGameScreen screen || !query.MoveNext(out var match))
        {
            _hud?.Orphan();
            _hud = null;
            CloseCard();
            return;
        }

        UpdateHud(screen, match);

        if (_card == null)
            return;

        if (_player.LocalEntity != _cardBody)
        {
            CloseCard();
            return;
        }

        Attach(_card, screen);
        LayoutContainer.SetPosition(_card, new Vector2((screen.Width - _card.Width) / 2, screen.Height * CardHeight));
    }

    private void UpdateHud(UIScreen screen, GunDeathmatchMatchComponent match)
    {
        _hud ??= new GunDeathmatchHud();
        Attach(_hud, screen);

        // On a narrow screen the controls of a replay reach under the middle.
        var top = screen.GetWidget<ReplayControlBar>() is { Visible: true } replay ? replay.Position.Y + replay.Height + HudTop : HudTop;
        LayoutContainer.SetPosition(_hud, new Vector2((screen.Width - _hud.Width) / 2, top));

        _hud.SetTime(match.EndTime - _timing.CurTime);
        _hud.SetStanding(match.LeaderName, match.TopLevel);

        var fighting = EntityManager.TryGetComponent<GunDeathmatchFighterComponent>(_player.LocalEntity, out var fighter);
        _hud.Panel.Visible = fighting;
        var ladder = _proto.Index(match.Ladder);
        if (fighting)
            _hud.SetFighter(ladder, match, fighter!);
        _hud.SetTeams(ladder, match, fighter?.Team);
    }

    private static void Attach(Control control, UIScreen screen)
    {
        if (control.Parent == screen)
            return;

        control.Orphan();
        screen.AddChild(control);
    }

    private void CloseCard()
    {
        _card?.Orphan();
        _card = null;
        _cardBody = null;
    }

    public void OnScored(GunDeathmatchScoredEvent ev)
    {
        var text = ev.Stolen
            ? IsTeamMatch() ? "gun-deathmatch-hud-scored-knife-team" : "gun-deathmatch-hud-scored-knife"
            : ev.Killed ? "gun-deathmatch-hud-scored-kill" : "gun-deathmatch-hud-scored-assist";
        _hud?.Note(Loc.GetString(text, ("victim", ev.Victim), ("points", ev.Points)), GainColor, ev.Killed);
    }

    private bool IsTeamMatch()
    {
        var query = EntityManager.EntityQueryEnumerator<GunDeathmatchMatchComponent>();
        return query.MoveNext(out var match) && match.Teams.Count > 0;
    }

    public void OnLevelChanged(GunDeathmatchLevelChangedEvent ev)
    {
        var query = EntityManager.EntityQueryEnumerator<GunDeathmatchMatchComponent>();
        if (!query.MoveNext(out var match))
            return;

        var team = EntityManager.GetComponentOrNull<GunDeathmatchFighterComponent>(_player.LocalEntity)?.Team;
        var weapon = _proto.Index(SharedGunDeathmatchSystem.GetWeapon(match, ev.Level, team)).Name;
        _hud?.Note(
            Loc.GetString(ev.Up ? "gun-deathmatch-hud-level-up" : "gun-deathmatch-hud-level-lost", ("level", ev.Level), ("weapon", weapon)),
            ev.Up ? GainColor : LossColor,
            true);
    }

    public void OnDied(GunDeathmatchDiedEvent ev)
    {
        CloseCard();
        _card = new GunDeathmatchDeathCard(ev);
        _cardBody = _player.LocalEntity;
    }

    public void OnAnnouncement(GunDeathmatchAnnouncementEvent ev)
    {
        _hud?.Announce(ev.Text);
    }
}
