using System.Linq;
using Content.Shared._Polonium.Xenobiology;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.Verbs;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Xenobiology.Crossbreeds;

/// <summary>
/// Extracts that are easier to use than the usual ones.
/// </summary>
public sealed partial class SlimeReusableExtractSystem : EntitySystem
{
    private static readonly VerbCategory ReactionCategory = new("slime-self-sustaining-verb", null);

    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private SlimeExtractSystem _extract = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SlimeRecurringExtractComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<SlimeSelfSustainingExtractComponent, GetVerbsEvent<Verb>>(OnGetVerbs);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<SlimeRecurringExtractComponent, SlimeExtractComponent>();
        while (query.MoveNext(out var uid, out var recurring, out var extract))
        {
            if (_timing.CurTime < recurring.NextUse)
                continue;

            recurring.NextUse = _timing.CurTime + recurring.Interval;
            if (extract.Uses > 0 && extract.Uses < recurring.MaxUses)
                _extract.AddUses((uid, extract), 1);
        }
    }

    private void OnMapInit(Entity<SlimeRecurringExtractComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.NextUse = _timing.CurTime + ent.Comp.Interval;
    }

    private void OnGetVerbs(Entity<SlimeSelfSustainingExtractComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanInteract
            || !args.CanComplexInteract
            || !args.CanAccess
            || !TryComp<SlimeExtractComponent>(ent, out var extract)
            || extract.Uses <= 0)
        {
            return;
        }

        var user = args.User;
        foreach (var id in extract.Reactions)
        {
            var reaction = _prototype.Index(id);
            args.Verbs.Add(new Verb
            {
                Category = ReactionCategory,
                Text = string.Join(", ", reaction.Reagents.Keys.Select(reagent => _prototype.Index(reagent).LocalizedName)),
                Message = Loc.GetString(reaction.Description),
                Act = () => Activate((ent, extract), id, user),
            });
        }
    }

    private void Activate(Entity<SlimeExtractComponent> ent, ProtoId<SlimeReactionPrototype> reaction, EntityUid user)
    {
        if (_extract.TryActivate(ent, reaction))
            _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(user):user} made {ToPrettyString(ent):entity} react with {reaction}");
    }
}
