using Content.Shared.Mind;
using Content.Shared.Objectives.Components;
using Content.Shared.Roles.Jobs;
using Content.Shared.Station.Systems;
using Robust.Server.Player;

namespace Content.Server._Polonium.Objectives.Traitor;

/// <summary>
/// Decides whether an objective makes sense this round.
/// </summary>
public sealed partial class ObjectiveRequirementsSystem : EntitySystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private SharedJobSystem _jobs = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private StationSystem _station = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<JobRequirementComponent, RequirementCheckEvent>(OnJobCheck);
        SubscribeLocalEvent<JobPresentRequirementComponent, RequirementCheckEvent>(OnJobPresentCheck);
        SubscribeLocalEvent<MinPlayersRequirementComponent, RequirementCheckEvent>(OnMinPlayersCheck);
        SubscribeLocalEvent<StationHasRequirementComponent, RequirementCheckEvent>(OnStationHasCheck);
    }

    private void OnJobCheck(Entity<JobRequirementComponent> ent, ref RequirementCheckEvent args)
    {
        if (!_jobs.MindTryGetJob(args.MindId, out var job) || !ent.Comp.Jobs.Contains(job.ID))
            args.Cancelled = true;
    }

    private void OnJobPresentCheck(Entity<JobPresentRequirementComponent> ent, ref RequirementCheckEvent args)
    {
        if (args.Cancelled)
            return;

        var query = EntityQueryEnumerator<MindComponent>();
        while (query.MoveNext(out var mindId, out var mind))
        {
            if (mindId == args.MindId || _mind.IsCharacterDeadIc(mind))
                continue;

            if (_jobs.MindTryGetJob(mindId, out var job) && ent.Comp.Jobs.Contains(job.ID))
                return;
        }

        args.Cancelled = true;
    }

    private void OnMinPlayersCheck(Entity<MinPlayersRequirementComponent> ent, ref RequirementCheckEvent args)
    {
        if (_player.PlayerCount < ent.Comp.Players)
            args.Cancelled = true;
    }

    private void OnStationHasCheck(Entity<StationHasRequirementComponent> ent, ref RequirementCheckEvent args)
    {
        if (args.Cancelled)
            return;

        var type = Factory.GetRegistration(ent.Comp.Component).Type;
        var query = EntityManager.AllEntityQueryEnumerator(type);
        while (query.MoveNext(out var uid, out _))
        {
            if (_station.GetOwningStation(uid) == null)
                continue;

            if (!ent.Comp.RequireMind || _mind.TryGetMind(uid, out _, out var mind) && !_mind.IsCharacterDeadIc(mind))
                return;
        }

        args.Cancelled = true;
    }
}
