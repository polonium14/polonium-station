using Content.Server.Administration.Logs;
using Content.Server.Nuke;
using Content.Server.Popups;
using Content.Server.Station.Events;
using Content.Shared._Polonium.Objectives.Traitor;
using Content.Shared.Construction;
using Content.Shared.Database;
using Content.Shared.Destructible;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Nuke;
using Content.Shared.Radio.Components;
using Content.Shared.Tools;
using Content.Shared.Tools.Systems;
using Content.Shared.Verbs;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Objectives.Traitor;

/// <summary>
/// A machine with the station's black box inside. Put on one random telecommunication server of every station.
/// </summary>
[RegisterComponent, Access(typeof(StationSecretsSystem))]
public sealed partial class BlackBoxHolderComponent : Component
{
    public const string ContainerId = "polonium_black_box";

    [DataField]
    public TimeSpan RemoveDelay = TimeSpan.FromSeconds(5);

    [ViewVariables]
    public ContainerSlot Slot = default!;
}

/// <summary>
/// A nuke whose core can be taken out with tools. Without it the nuke can't be armed. Put on nukes of every station.
/// </summary>
[RegisterComponent, Access(typeof(StationSecretsSystem))]
public sealed partial class NukeCoreComponent : Component
{
    /// <summary>
    /// Tools needed to get to the core, in order.
    /// </summary>
    [DataField]
    public List<ProtoId<ToolQualityPrototype>> Steps = ["Screwing", "Prying", "Welding", "Prying"];

    [DataField]
    public TimeSpan StepDelay = TimeSpan.FromSeconds(8);

    [DataField]
    public float WeldingFuel = 5f;

    [DataField]
    public EntProtoId Core = "PoloniumNukeCore";

    /// <summary>
    /// Number of finished steps.
    /// </summary>
    [ViewVariables]
    public int Step;

    public bool Removed => Step >= Steps.Count;
}

/// <summary>
/// Hides valuable things in the station's machines at round start and lets people take them out.
/// </summary>
public sealed partial class StationSecretsSystem : EntitySystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedToolSystem _tool = default!;

    private static readonly EntProtoId BlackBox = "PoloniumBlackBox";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<StationPostInitEvent>(OnStationPostInit);

        SubscribeLocalEvent<BlackBoxHolderComponent, ComponentInit>(OnHolderInit);
        SubscribeLocalEvent<BlackBoxHolderComponent, ExaminedEvent>(OnHolderExamined);
        SubscribeLocalEvent<BlackBoxHolderComponent, GetVerbsEvent<AlternativeVerb>>(OnHolderVerbs);
        SubscribeLocalEvent<BlackBoxHolderComponent, BlackBoxRemoveDoAfterEvent>(OnBlackBoxRemoved);
        SubscribeLocalEvent<BlackBoxHolderComponent, DestructionEventArgs>(OnHolderDestroyed);
        SubscribeLocalEvent<BlackBoxHolderComponent, MachineDeconstructedEvent>(OnHolderDeconstructed);

        SubscribeLocalEvent<NukeCoreComponent, InteractUsingEvent>(OnNukeInteractUsing);
        SubscribeLocalEvent<NukeCoreComponent, NukeCoreStepDoAfterEvent>(OnNukeStep);
        SubscribeLocalEvent<NukeCoreComponent, ExaminedEvent>(OnNukeExamined);
    }

    private void OnStationPostInit(ref StationPostInitEvent args)
    {
        var grids = args.Station.Comp.Grids;
        var servers = new List<EntityUid>();
        var serverQuery = AllEntityQuery<TelecomServerComponent, TransformComponent>();
        while (serverQuery.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.GridUid is { } grid && grids.Contains(grid))
                servers.Add(uid);
        }

        if (servers.Count > 0)
        {
            var server = _random.Pick(servers);
            var holder = EnsureComp<BlackBoxHolderComponent>(server);
            if (holder.Slot.ContainedEntity == null)
                SpawnInContainerOrDrop(BlackBox, server, BlackBoxHolderComponent.ContainerId);
        }

        var nukeQuery = AllEntityQuery<NukeComponent, TransformComponent>();
        while (nukeQuery.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.GridUid is { } grid && grids.Contains(grid))
                EnsureComp<NukeCoreComponent>(uid);
        }
    }

    #region Black box

    private void OnHolderInit(Entity<BlackBoxHolderComponent> ent, ref ComponentInit args)
    {
        ent.Comp.Slot = _container.EnsureContainer<ContainerSlot>(ent, BlackBoxHolderComponent.ContainerId);
    }

    private void OnHolderExamined(Entity<BlackBoxHolderComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString(ent.Comp.Slot.ContainedEntity != null
            ? "traitor-objective-black-box-present"
            : "traitor-objective-black-box-missing"));
    }

    private void OnHolderVerbs(Entity<BlackBoxHolderComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess || !args.CanComplexInteract || ent.Comp.Slot.ContainedEntity == null)
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("traitor-objective-black-box-verb"),
            Act = () => _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, user, ent.Comp.RemoveDelay, new BlackBoxRemoveDoAfterEvent(), ent, target: ent)
            {
                NeedHand = true,
                BreakOnMove = true,
                BreakOnDamage = true,
            }),
        });
    }

    private void OnBlackBoxRemoved(Entity<BlackBoxHolderComponent> ent, ref BlackBoxRemoveDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || ent.Comp.Slot.ContainedEntity is not { } box)
            return;

        args.Handled = true;
        if (!_container.Remove(box, ent.Comp.Slot))
            return;

        _hands.PickupOrDrop(args.User, box);
        _popup.PopupEntity(Loc.GetString("traitor-objective-black-box-removed"), ent, args.User);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(args.User):player} took {ToPrettyString(box):entity} out of {ToPrettyString(ent):target}");
    }

    private void OnHolderDestroyed(Entity<BlackBoxHolderComponent> ent, ref DestructionEventArgs args)
    {
        _container.EmptyContainer(ent.Comp.Slot);
    }

    private void OnHolderDeconstructed(Entity<BlackBoxHolderComponent> ent, ref MachineDeconstructedEvent args)
    {
        _container.EmptyContainer(ent.Comp.Slot, force: true, Transform(ent).Coordinates);
    }

    #endregion

    #region Nuke core

    private void OnNukeInteractUsing(Entity<NukeCoreComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || ent.Comp.Removed || !_tool.HasQuality(args.Used, ent.Comp.Steps[ent.Comp.Step]))
            return;

        args.Handled = true;
        if (IsArmed(ent))
        {
            _popup.PopupEntity(Loc.GetString("traitor-objective-nuke-core-armed"), ent, args.User);
            return;
        }

        var quality = ent.Comp.Steps[ent.Comp.Step];
        _tool.UseTool(args.Used,
            args.User,
            ent,
            (float) ent.Comp.StepDelay.TotalSeconds,
            quality,
            new NukeCoreStepDoAfterEvent(),
            quality == "Welding" ? ent.Comp.WeldingFuel : 0f);
    }

    private void OnNukeStep(Entity<NukeCoreComponent> ent, ref NukeCoreStepDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || ent.Comp.Removed || IsArmed(ent)
            // two people can work on it at once, only the right tool moves it forward
            || args.Used is not { } used || !_tool.HasQuality(used, ent.Comp.Steps[ent.Comp.Step]))
            return;

        args.Handled = true;
        ent.Comp.Step++;
        if (!ent.Comp.Removed)
        {
            _popup.PopupEntity(Loc.GetString("traitor-objective-nuke-core-step"), ent, args.User);
            return;
        }

        var core = SpawnAtPosition(ent.Comp.Core, Transform(ent).Coordinates);
        _hands.PickupOrDrop(args.User, core);
        _popup.PopupEntity(Loc.GetString("traitor-objective-nuke-core-removed"), ent, args.User);
        _adminLog.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(args.User):player} took the core out of {ToPrettyString(ent):target}");
    }

    private void OnNukeExamined(Entity<NukeCoreComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.Removed)
        {
            args.PushMarkup(Loc.GetString("traitor-objective-nuke-core-examine-removed"));
            return;
        }

        if (!args.IsInDetailsRange)
            return;

        var quality = ProtoMan.Index(ent.Comp.Steps[ent.Comp.Step]);
        args.PushMarkup(Loc.GetString("traitor-objective-nuke-core-examine-step", ("tool", Loc.GetString(quality.ToolName))));
    }

    private bool IsArmed(EntityUid uid)
    {
        return TryComp<NukeComponent>(uid, out var nuke) && nuke.Status == NukeStatus.ARMED;
    }

    /// <summary>
    /// Whether the nuke still can explode.
    /// </summary>
    public bool HasCore(EntityUid nuke)
    {
        return !TryComp<NukeCoreComponent>(nuke, out var core) || !core.Removed;
    }

    #endregion
}
