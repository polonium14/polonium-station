// SPDX-FileCopyrightText: 2026 Nikita (Nick) <174215049+nikitosych@users.noreply.github.com>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Server.Voting.Managers;
using Content.Shared.CCVar;
using Content.Shared.GameTicking;
using Content.Shared.Voting;
using Robust.Shared.Configuration;

namespace Content.Server.Voting;

/// <summary>
/// Handles creating votes on certain events.
/// </summary>
public sealed partial class VotingOnEventsSystem : EntitySystem
{
    [Dependency] private IVoteManager _voteManager = default!;
    [Dependency] private IConfigurationManager _cfg = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RoundRestartingEvent>(OnRoundRestartEvent);
    }

    public void OnRoundRestartEvent(ref RoundRestartingEvent ev)
    {
        TryCreateVoteOnRestart(CCVars.VoteAutoMapOnRoundEnd, StandardVoteType.Map);
        TryCreateVoteOnRestart(CCVars.VoteAutoPresetOnRoundEnd, StandardVoteType.Preset);
    }

    private void TryCreateVoteOnRestart(CVarDef<bool> enabledCVar, StandardVoteType type)
    {
        if (!_cfg.GetCVar(enabledCVar))
            return;

        // Polonium: a mode may have asked the players about the next round already
        var attempt = new Content.Server._Polonium.Voting.AutomaticVoteAttemptEvent(type);
        RaiseLocalEvent(ref attempt);
        if (attempt.Cancelled)
            return;

        if (_voteManager.ActiveVotes.All(v => !v.Type.Equals(type)))
        {
            _voteManager.CreateStandardVote(null, type);
        }
    }
}
