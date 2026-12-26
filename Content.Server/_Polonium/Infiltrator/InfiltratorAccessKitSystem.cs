using Content.Server.Administration.Logs;
using Content.Server.Popups;
using Content.Shared._Polonium.Infiltrator;
using Content.Shared.Access;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.Database;
using Content.Shared.Roles;
using Content.Shared.Verbs;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Infiltrator;

/// <summary>
/// Writes the access and the title of a job on an ID card.
/// </summary>
public sealed partial class InfiltratorAccessKitSystem : EntitySystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private SharedAccessSystem _access = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedIdCardSystem _idCard = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<InfiltratorAccessKitComponent, GetVerbsEvent<UtilityVerb>>(OnGetVerbs);
    }

    private void OnGetVerbs(Entity<InfiltratorAccessKitComponent> ent, ref GetVerbsEvent<UtilityVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || !_idCard.TryGetIdCard(args.Target, out var card) || !HasComp<AccessComponent>(card))
            return;

        var user = args.User;
        var target = card.Value;
        foreach (var id in ent.Comp.Jobs)
        {
            var job = ProtoMan.Index(id);
            args.Verbs.Add(new UtilityVerb
            {
                Text = Loc.GetString("infiltrator-access-kit-verb", ("job", job.LocalizedName)),
                Act = () => Apply(ent, target, job, user),
            });
        }
    }

    private void Apply(Entity<InfiltratorAccessKitComponent> kit, Entity<IdCardComponent> card, JobPrototype job, EntityUid user)
    {
        if (TerminatingOrDeleted(kit) || EntityManager.IsQueuedForDeletion(kit) || TerminatingOrDeleted(card))
            return;

        // The kit adds to what the card already opens, an agent would not want to lose their Syndicate access.
        var tags = new HashSet<ProtoId<AccessLevelPrototype>>(_access.TryGetTags(card) ?? []);
        tags.UnionWith(job.Access);
        _access.TrySetTags(card, tags);
        _access.TryAddGroups(card, job.AccessGroups);

        _idCard.TryChangeJobTitle(card, job.LocalizedName, card.Comp, user);
        _idCard.TryChangeJobIcon(card, ProtoMan.Index(job.Icon), card.Comp, user);
        _idCard.TryChangeJobDepartment(card, job, card.Comp);
        card.Comp.JobPrototype = job.ID;
        Dirty(card);

        _audio.PlayPvs(kit.Comp.Sound, user);
        _popup.PopupEntity(Loc.GetString("infiltrator-access-kit-applied", ("job", job.LocalizedName)), user, user);
        _adminLog.Add(LogType.Identity, LogImpact.Medium, $"{ToPrettyString(user):player} wrote the access of {job.ID} on {ToPrettyString(card):card}");
        QueueDel(kit);
    }
}
