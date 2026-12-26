using Content.Shared.Antag;
using Content.Shared.Mind;
using Content.Shared.Objectives.Components;
using Content.Shared.Objectives.Systems;
using Content.Shared.Roles;
using Content.Shared.Whitelist;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Objectives.Traitor;

/// <summary>
/// Requires getting the documents of another traitor, who gets the same objective in return.
/// </summary>
[RegisterComponent, Access(typeof(DocumentExchangeSystem))]
public sealed partial class DocumentExchangeConditionComponent : Component
{
    /// <summary>
    /// Documents the owner of this objective starts with.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId Document;

    /// <summary>
    /// Objective given to the other side. Null on the objective that is given this way.
    /// </summary>
    [DataField]
    public EntProtoId? PartnerObjective;

    /// <summary>
    /// Roles of the people that can be the other side.
    /// </summary>
    [DataField]
    public EntityWhitelist? PartnerRole;

    /// <summary>
    /// Gets "name".
    /// </summary>
    [DataField(required: true)]
    public LocId Title;

    /// <summary>
    /// Mind of the other side.
    /// </summary>
    [ViewVariables]
    public EntityUid? Partner;

    /// <summary>
    /// The documents to get.
    /// </summary>
    [ViewVariables]
    public EntityUid? Wanted;
}

/// <summary>
/// Pairs up two traitors that want each other's documents.
/// </summary>
public sealed partial class DocumentExchangeSystem : EntitySystem
{
    [Dependency] private AntagSelectionSystem _antag = default!;
    [Dependency] private HoldItemsConditionSystem _holdItems = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private ObjectiveItemSystem _objectiveItem = default!;
    [Dependency] private SharedRoleSystem _role = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedObjectivesSystem _objectives = default!;

    private readonly HashSet<EntityUid> _held = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<DocumentExchangeConditionComponent, ObjectiveAssignedEvent>(OnAssigned);
        SubscribeLocalEvent<DocumentExchangeConditionComponent, ObjectiveAfterAssignEvent>(OnAfterAssign);
        SubscribeLocalEvent<DocumentExchangeConditionComponent, ObjectiveGetProgressEvent>(OnGetProgress);
    }

    private void OnAssigned(Entity<DocumentExchangeConditionComponent> ent, ref ObjectiveAssignedEvent args)
    {
        // the other half is set up by the first one
        if (ent.Comp.PartnerObjective == null)
            return;

        if (args.Mind.OwnedEntity == null || ent.Comp.PartnerRole is not { } role || ent.Comp.PartnerObjective is not { } partnerObjective)
        {
            args.Cancelled = true;
            return;
        }

        var partners = new List<EntityUid>();
        var query = EntityQueryEnumerator<MindComponent>();
        while (query.MoveNext(out var uid, out var mind))
        {
            if (uid != args.MindId
                && mind.OwnedEntity != null
                && !_mind.IsCharacterDeadIc(mind)
                && _role.MindHasRole((uid, mind), role)
                // can only trade with one person
                && !_mind.TryFindObjective((uid, mind), partnerObjective, out _))
                partners.Add(uid);
        }

        if (partners.Count == 0)
        {
            args.Cancelled = true;
            return;
        }

        ent.Comp.Partner = _random.Pick(partners);
    }

    private void OnAfterAssign(Entity<DocumentExchangeConditionComponent> ent, ref ObjectiveAfterAssignEvent args)
    {
        if (ent.Comp.PartnerObjective is not { } partnerObjective
            || args.Mind.OwnedEntity is not { } body
            || !TryComp<MindComponent>(ent.Comp.Partner, out var partnerMind)
            || partnerMind.OwnedEntity is not { } partnerBody
            || !_objectives.TryCreateObjective((ent.Comp.Partner.Value, partnerMind), partnerObjective, out var other)
            || !TryComp<DocumentExchangeConditionComponent>(other, out var otherComp))
            return;

        otherComp.Partner = args.MindId;
        ent.Comp.Wanted = _objectiveItem.GiveItem(partnerBody, otherComp.Document, other);
        otherComp.Wanted = _objectiveItem.GiveItem(body, ent.Comp.Document, ent);

        SetTitle(ent, partnerMind);
        SetTitle((other.Value, otherComp), args.Mind);
        _mind.AddObjective(ent.Comp.Partner.Value, partnerMind, other.Value);
        _antag.SendBriefing(partnerBody, Loc.GetString("traitor-objective-exchange-briefing"), Color.Crimson, null);
    }

    private void SetTitle(Entity<DocumentExchangeConditionComponent> ent, MindComponent partner)
    {
        _metaData.SetEntityName(ent, Loc.GetString(ent.Comp.Title, ("name", partner.CharacterName ?? string.Empty)));
    }

    private void OnGetProgress(Entity<DocumentExchangeConditionComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        args.Progress = 0f;
        if (args.Mind.OwnedEntity is not { } body || ent.Comp.Wanted is not { } wanted)
            return;

        _held.Clear();
        _holdItems.GetHeldEntities(body, _held);
        if (_held.Contains(wanted))
            args.Progress = 1f;
    }
}
