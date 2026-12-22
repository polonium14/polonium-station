using System.Linq;
using Content.Server.Administration.Logs;
using Content.Server.Chat.Managers;
using Content.Server.Communications;
using Content.Server.Power.EntitySystems;
using Content.Server.Popups;
using Content.Shared._Polonium.Objectives.Traitor;
using Content.Shared.Body.Systems;
using Content.Shared.Chat;
using Content.Shared.Chemistry.Components;
using Content.Shared.Communications;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Forensics.Components;
using Content.Shared.Hands;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Item;
using Content.Shared.Localizations;
using Content.Shared.Objectives;
using Content.Shared.Objectives.Components;
using Content.Shared.Popups;
using Content.Shared.Preferences;
using Content.Shared.Random.Helpers;
using Content.Shared.Roles.Jobs;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Station.Systems;
using Content.Shared.StationRecords;
using Content.Shared.StationRecords.Components;
using Content.Shared.StationRecords.Systems;
using Content.Shared.Whitelist;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Objectives.Traitor;

/// <summary>
/// Tools given to traitors for their objectives: data extractors, comms interceptor, record forger and poison papers.
/// </summary>
public sealed partial class TraitorToolsSystem : EntitySystem
{
    [Dependency] private BloodstreamSystem _bloodstream = default!;
    [Dependency] private CommsHackerSystem _commsHacker = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private ObjectiveItemSystem _objectiveItem = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private PowerReceiverSystem _power = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedJobSystem _jobs = default!;
    [Dependency] private StationRecordsSystem _records = default!;
    [Dependency] private StationSystem _station = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<DataExtractorComponent, AfterInteractEvent>(OnExtractorInteract);
        SubscribeLocalEvent<DataExtractorComponent, DataExtractorDoAfterEvent>(OnExtracted);

        SubscribeLocalEvent<CommsInterceptorComponent, AfterInteractEvent>(OnInterceptorInteract);
        SubscribeLocalEvent<CommsInterceptorComponent, CommsInterceptorDoAfterEvent>(OnIntercepted);
        SubscribeLocalEvent<CommsHackConditionComponent, ObjectiveGetProgressEvent>(OnCommsHackProgress);

        SubscribeLocalEvent<RecordForgerComponent, AfterInteractEvent>(OnForgerInteract);
        SubscribeLocalEvent<RecordForgerComponent, RecordForgerDoAfterEvent>(OnForged);
        SubscribeLocalEvent<ForgedRecordConditionComponent, ObjectiveAssignedEvent>(OnForgedRecordAssigned);
        SubscribeLocalEvent<ForgedRecordConditionComponent, ObjectiveAfterAssignEvent>(OnForgedRecordAfterAssign);
        SubscribeLocalEvent<ForgedRecordConditionComponent, ObjectiveGetProgressEvent>(OnForgedRecordProgress);

        SubscribeLocalEvent<PoisonItemsConditionComponent, ObjectiveAssignedEvent>(OnPoisonAssigned);
        SubscribeLocalEvent<PoisonItemsConditionComponent, ObjectiveAfterAssignEvent>(OnPoisonAfterAssign);
        SubscribeLocalEvent<PoisonItemsConditionComponent, ObjectiveGetProgressEvent>(OnPoisonProgress);
        SubscribeLocalEvent<PoisonPaperComponent, BeforeRangedInteractEvent>(OnPaperBeforeInteract);
        SubscribeLocalEvent<PoisonPaperComponent, AfterInteractEvent>(OnPaperInteract);
        SubscribeLocalEvent<PoisonPaperComponent, PoisonPaperDoAfterEvent>(OnPaperApplied);
        SubscribeLocalEvent<PoisonPaperComponent, ExaminedEvent>(OnPaperExamined);
        SubscribeLocalEvent<ContactPoisonComponent, GotEquippedHandEvent>(OnPoisonedPickedUp);
        SubscribeLocalEvent<ContactPoisonComponent, ItemCleanedEvent>(OnPoisonedCleaned);
    }

    private bool TryStartToolDoAfter(EntityUid tool, EntityUid user, EntityUid target, TimeSpan delay, DoAfterEvent ev)
    {
        return _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, user, delay, ev, tool, target: target, used: tool)
        {
            NeedHand = true,
            BreakOnHandChange = true,
            BreakOnMove = true,
            BreakOnDamage = true,
        });
    }

    /// <summary>
    /// Hacking a machine is only possible with power, and the station AI notices it.
    /// </summary>
    private bool TryStartHack(EntityUid tool, EntityUid user, EntityUid target, TimeSpan delay, DoAfterEvent ev)
    {
        if (!_power.IsPowered(target))
        {
            _popup.PopupEntity(Loc.GetString("traitor-objective-tool-no-power"), target, user);
            return false;
        }

        if (!TryStartToolDoAfter(tool, user, target, delay, ev))
            return false;

        _popup.PopupEntity(Loc.GetString("traitor-objective-tool-hacking", ("target", target)), target, user);
        AlertAi(target);
        return true;
    }

    private void AlertAi(EntityUid machine)
    {
        var message = Loc.GetString("traitor-objective-ai-alert", ("machine", machine));
        var wrapped = Loc.GetString("chat-manager-server-wrap-message", ("message", message));
        var station = _station.GetOwningStation(machine);
        var query = EntityQueryEnumerator<StationAiHeldComponent, ActorComponent>();
        while (query.MoveNext(out var uid, out _, out var actor))
        {
            if (_station.GetOwningStation(uid) == station)
                _chat.ChatMessageToOne(ChatChannel.Notifications, message, wrapped, machine, false, actor.PlayerSession.Channel, Color.Red);
        }
    }

    #region Data extractor

    private void OnExtractorInteract(Entity<DataExtractorComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target || !_whitelist.IsValid(ent.Comp.Whitelist, target))
            return;

        args.Handled = true;
        TryStartHack(ent, args.User, target, ent.Comp.Delay, new DataExtractorDoAfterEvent());
    }

    private void OnExtracted(Entity<DataExtractorComponent> ent, ref DataExtractorDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Target is not { } target || !_power.IsPowered(target))
            return;

        args.Handled = true;
        var result = SpawnAtPosition(ent.Comp.Result, Transform(args.User).Coordinates);
        if (TryComp<ObjectiveItemComponent>(ent, out var link))
            _objectiveItem.Link(result, link.Objective);

        _adminLog.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(args.User):player} copied data from {ToPrettyString(target):target} to {ToPrettyString(result):entity}");
        _popup.PopupEntity(Loc.GetString("traitor-objective-extractor-done"), target, args.User);
        Del(ent);
        _hands.PickupOrDrop(args.User, result);
    }

    #endregion

    #region Comms interceptor

    private void OnInterceptorInteract(Entity<CommsInterceptorComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || !HasComp<CommunicationsConsoleComponent>(args.Target))
            return;

        args.Handled = true;
        TryStartHack(ent, args.User, args.Target.Value, ent.Comp.Delay, new CommsInterceptorDoAfterEvent());
    }

    private void OnIntercepted(Entity<CommsInterceptorComponent> ent, ref CommsInterceptorDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || TerminatingOrDeleted(ent) || args.Target is not { } target || !_power.IsPowered(target))
            return;

        args.Handled = true;
        var threat = ProtoMan.Index(ent.Comp.Threats).Pick(_random);
        _commsHacker.CallInThreat(ProtoMan.Index<NinjaHackingThreatPrototype>(threat));

        if (_objectiveItem.TryGetObjective<CommsHackConditionComponent>(ent, out var objective))
            objective.Value.Comp.Completed = true;

        _adminLog.Add(LogType.Action, LogImpact.Extreme, $"{ToPrettyString(args.User):player} hacked {ToPrettyString(target):target} and called in {threat}");
        QueueDel(ent);
    }

    private void OnCommsHackProgress(Entity<CommsHackConditionComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        args.Progress = ent.Comp.Completed ? 1f : 0f;
    }

    #endregion

    #region Record forger

    private void OnForgedRecordAssigned(Entity<ForgedRecordConditionComponent> ent, ref ObjectiveAssignedEvent args)
    {
        ent.Comp.Profile = HumanoidCharacterProfile.Random();
        ent.Comp.Job = _random.Pick(ent.Comp.Jobs);

        // the person must not exist
        var query = EntityQueryEnumerator<StationRecordsComponent>();
        while (query.MoveNext(out var uid, out var records))
        {
            if (_records.GetRecordByName((uid, records), ent.Comp.Profile.Name) != null)
                args.Cancelled = true;
        }
    }

    private void OnForgedRecordAfterAssign(Entity<ForgedRecordConditionComponent> ent, ref ObjectiveAfterAssignEvent args)
    {
        if (ent.Comp.Profile is not { } profile)
            return;

        _metaData.SetEntityName(ent,
            Loc.GetString(ent.Comp.Title, ("name", profile.Name), ("job", ProtoMan.Index(ent.Comp.Job).LocalizedName)),
            args.Meta);
    }

    private void OnForgerInteract(Entity<RecordForgerComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || !HasComp<GeneralStationRecordConsoleComponent>(args.Target))
            return;

        args.Handled = true;
        if (!_power.IsPowered(args.Target.Value))
        {
            _popup.PopupEntity(Loc.GetString("traitor-objective-tool-no-power"), args.Target.Value, args.User);
            return;
        }

        if (TryStartToolDoAfter(ent, args.User, args.Target.Value, ent.Comp.Delay, new RecordForgerDoAfterEvent()))
            _popup.PopupEntity(Loc.GetString("traitor-objective-forger-start"), args.Target.Value, args.User);
    }

    private void OnForged(Entity<RecordForgerComponent> ent, ref RecordForgerDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Target is not { } console || !_power.IsPowered(console))
            return;

        args.Handled = true;
        if (_station.GetOwningStation(console) is not { } station
            || !TryComp<StationRecordsComponent>(station, out var records)
            || !_objectiveItem.TryGetObjective<ForgedRecordConditionComponent>(ent, out var objective)
            || objective.Value.Comp.Profile is not { } profile)
        {
            _popup.PopupEntity(Loc.GetString("traitor-objective-forger-failed"), console, args.User);
            return;
        }

        // no second record would be made for the same name
        if (_records.GetRecordByName((station, records), profile.Name) != null)
        {
            _popup.PopupEntity(Loc.GetString("traitor-objective-forger-exists", ("name", profile.Name)), console, args.User);
            return;
        }

        _records.CreateGeneralRecord((station, records),
            null,
            profile.Name,
            profile.Age,
            profile.Species,
            profile.Gender,
            objective.Value.Comp.Job,
            null,
            null,
            profile);
        if (_records.GetRecordByName((station, records), profile.Name) is { } id)
            objective.Value.Comp.Record = new StationRecordKey(id, station);

        _popup.PopupEntity(Loc.GetString("traitor-objective-forger-done", ("name", profile.Name)), console, args.User);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(args.User):player} forged a station record of {profile.Name}");
    }

    private void OnForgedRecordProgress(Entity<ForgedRecordConditionComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        args.Progress = ent.Comp.Record is { } record && _records.TryGetRecord<GeneralStationRecord>(record, out _) ? 1f : 0f;
    }

    #endregion

    #region Contact poison

    private void OnPoisonAssigned(Entity<PoisonItemsConditionComponent> ent, ref ObjectiveAssignedEvent args)
    {
        _jobs.MindTryGetJob(args.MindId, out var job);

        var candidates = new List<ProtoId<StealTargetGroupPrototype>>();
        foreach (var candidate in ent.Comp.Candidates)
        {
            if (candidate.Owner is { } owner && owner.Id == job?.ID || !StealTargetExists(candidate.Group))
                continue;

            candidates.Add(candidate.Group);
        }

        if (candidates.Count < ent.Comp.MinItems)
        {
            args.Cancelled = true;
            return;
        }

        _random.Shuffle(candidates);
        var count = Math.Min(candidates.Count, _random.Next(ent.Comp.MinItems, ent.Comp.MaxItems + 1));
        ent.Comp.Targets = candidates.GetRange(0, count);
    }

    private bool StealTargetExists(ProtoId<StealTargetGroupPrototype> group)
    {
        var query = AllEntityQuery<StealTargetComponent>();
        while (query.MoveNext(out var target))
        {
            if (target.StealGroup.Contains(group))
                return true;
        }

        return false;
    }

    private void OnPoisonAfterAssign(Entity<PoisonItemsConditionComponent> ent, ref ObjectiveAfterAssignEvent args)
    {
        var names = new List<string>();
        foreach (var target in ent.Comp.Targets)
        {
            names.Add(Loc.GetString(ProtoMan.Index(target).Name));
            if (args.Mind.OwnedEntity is { } body)
                _objectiveItem.GiveItem(body, ent.Comp.Paper, ent);
        }

        _metaData.SetEntityName(ent, Loc.GetString(ent.Comp.Title, ("items", ContentLocalizationManager.FormatList(names))), args.Meta);
    }

    private void OnPoisonProgress(Entity<PoisonItemsConditionComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        args.Progress = ent.Comp.Poisoned.Count / (float) Math.Max(1, ent.Comp.Targets.Count);
    }

    /// <summary>
    /// A belt or a bag would take the paper before <see cref="OnPaperInteract"/>, so items from the objective go first.
    /// </summary>
    private void OnPaperBeforeInteract(Entity<PoisonPaperComponent> ent, ref BeforeRangedInteractEvent args)
    {
        if (args.Handled
            || !args.CanReach
            || args.Target is not { } target
            || !TryComp<StealTargetComponent>(target, out var steal)
            || !_objectiveItem.TryGetObjective<PoisonItemsConditionComponent>(ent, out var objective)
            || !steal.StealGroup.Any(objective.Value.Comp.Targets.Contains))
            return;

        args.Handled = TryUsePaper(ent, args.User, target);
    }

    private void OnPaperInteract(Entity<PoisonPaperComponent> ent, ref AfterInteractEvent args)
    {
        if (!args.Handled && args.CanReach && args.Target is { } target)
            args.Handled = TryUsePaper(ent, args.User, target);
    }

    private bool TryUsePaper(Entity<PoisonPaperComponent> ent, EntityUid user, EntityUid target)
    {
        if (target == ent.Owner || !HasComp<ItemComponent>(target))
            return false;

        if (ent.Comp.Used)
        {
            _popup.PopupEntity(Loc.GetString("traitor-objective-poison-paper-empty"), ent, user);
            return true;
        }

        if (TryStartToolDoAfter(ent, user, target, ent.Comp.Delay, new PoisonPaperDoAfterEvent()))
            _popup.PopupEntity(Loc.GetString("traitor-objective-poison-paper-start", ("target", target)), target, user);

        return true;
    }

    private void OnPaperApplied(Entity<PoisonPaperComponent> ent, ref PoisonPaperDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || ent.Comp.Used || args.Target is not { } target)
            return;

        args.Handled = true;
        ent.Comp.Used = true;
        _appearance.SetData(ent, PoisonPaperVisuals.Used, true);

        var poison = EnsureComp<ContactPoisonComponent>(target);
        foreach (var (reagent, amount) in ent.Comp.Reagents)
        {
            poison.Reagents[reagent] = poison.Reagents.GetValueOrDefault(reagent) + amount;
        }

        // soap only works on items with evidence, so the paper has to leave some
        var forensics = EnsureComp<ForensicsComponent>(target);
        forensics.Fibers.Add(Loc.GetString("forensic-fibers", ("material", ent.Comp.FiberMaterial.Id)));
        Dirty(target, forensics);

        _popup.PopupEntity(Loc.GetString("traitor-objective-poison-paper-done", ("target", target)), target, args.User);
        _adminLog.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(args.User):player} put contact poison on {ToPrettyString(target):target}");

        if (!_objectiveItem.TryGetObjective<PoisonItemsConditionComponent>(ent, out var objective)
            || !TryComp<StealTargetComponent>(target, out var steal))
            return;

        foreach (var group in steal.StealGroup)
        {
            if (objective.Value.Comp.Targets.Contains(group) && objective.Value.Comp.Poisoned.Add(group))
                _popup.PopupEntity(Loc.GetString("traitor-objective-poison-paper-counted"), args.User, args.User, PopupType.Medium);
        }
    }

    private void OnPaperExamined(Entity<PoisonPaperComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.Used)
            args.PushMarkup(Loc.GetString("traitor-objective-poison-paper-empty"));
    }

    private void OnPoisonedPickedUp(Entity<ContactPoisonComponent> ent, ref GotEquippedHandEvent args)
    {
        if (_inventory.TryGetSlotEntity(args.User, "gloves", out _))
            return;

        var solution = new Solution();
        foreach (var (reagent, amount) in ent.Comp.Reagents)
        {
            solution.AddReagent(reagent, amount);
        }

        if (!_bloodstream.TryAddToBloodstream(args.User, solution))
            return;

        _popup.PopupEntity(Loc.GetString("traitor-objective-contact-poison-touched"), args.User, args.User, PopupType.MediumCaution);
        _adminLog.Add(LogType.ForceFeed, LogImpact.High, $"{ToPrettyString(args.User):player} got poisoned by touching {ToPrettyString(ent):entity}");
        RemCompDeferred(ent, ent.Comp);
    }

    private void OnPoisonedCleaned(Entity<ContactPoisonComponent> ent, ref ItemCleanedEvent args)
    {
        RemCompDeferred(ent, ent.Comp);
    }

    #endregion
}
