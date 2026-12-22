using System.Numerics;
using Content.Server._Polonium.Photography;
using Content.Shared._Polonium.Forensics;
using Content.Shared._Polonium.Photography;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Paper;
using Content.Shared.Popups;
using Content.Shared.Tools.Systems;
using Robust.Server.Containers;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;

namespace Content.Server._Polonium.Forensics;

public sealed partial class DetectiveBoardSystem : EntitySystem
{
    [Dependency] private AppearanceSystem _appearance = default!;
    [Dependency] private ContainerSystem _container = default!;
    [Dependency] private PoloniumPhotographySystem _photos = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedToolSystem _tool = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private const int MaxNotices = 5;

    // New evidence goes next to the previous one, so that it does not cover it.
    private const int CardsPerRow = 5;
    private static readonly Vector2 CardSpacing = new(230, 250);

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<DetectiveBoardComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<DetectiveBoardComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<DetectiveBoardComponent, DetectiveBoardRemoveDoAfterEvent>(OnTakenDown);
        SubscribeLocalEvent<DetectiveBoardComponent, EntityTerminatingEvent>(OnTerminating);
        SubscribeLocalEvent<DetectiveBoardComponent, EntRemovedFromContainerMessage>(OnItemRemoved);

        Subs.BuiEvents<DetectiveBoardComponent>(DetectiveBoardUiKey.Key,
            subs =>
            {
                subs.Event<BoundUIOpenedEvent>(OnOpened);
                subs.Event<DetectiveBoardAddCaseMessage>(OnAddCase);
                subs.Event<DetectiveBoardSelectCaseMessage>(OnSelectCase);
                subs.Event<DetectiveBoardRenameCaseMessage>(OnRenameCase);
                subs.Event<DetectiveBoardRemoveCaseMessage>(OnRemoveCase);
                subs.Event<DetectiveBoardMoveMessage>(OnMove);
                subs.Event<DetectiveBoardDescribeMessage>(OnDescribe);
                subs.Event<DetectiveBoardUnpinMessage>(OnUnpin);
                subs.Event<DetectiveBoardStringMessage>(OnString);
                subs.Event<DetectiveBoardRequestContentMessage>(OnRequestContent);
            });
    }

    private void OnInit(Entity<DetectiveBoardComponent> ent, ref ComponentInit args)
    {
        ent.Comp.Pinned = _container.EnsureContainer<Container>(ent, DetectiveBoardComponent.ContainerId);
    }

    private void OnOpened(Entity<DetectiveBoardComponent> ent, ref BoundUIOpenedEvent args)
    {
        UpdateUi(ent);
    }

    private void OnTerminating(Entity<DetectiveBoardComponent> ent, ref EntityTerminatingEvent args)
    {
        // A map being deleted takes everything with it.
        if (!TerminatingOrDeleted(Transform(ent).ParentUid))
            _container.EmptyContainer(ent.Comp.Pinned, true);
    }

    private void OnInteractUsing(Entity<DetectiveBoardComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        if (_tool.HasQuality(args.Used, ent.Comp.RemoveTool))
        {
            args.Handled = _tool.UseTool(args.Used,
                args.User,
                ent,
                (float) ent.Comp.RemoveDelay.TotalSeconds,
                ent.Comp.RemoveTool,
                new DetectiveBoardRemoveDoAfterEvent());
            return;
        }

        if (!HasComp<PoloniumPhotographComponent>(args.Used) && !HasComp<PaperComponent>(args.Used))
            return;

        args.Handled = true;
        if (GetCurrentCase(ent.Comp) is not { } current)
        {
            _popup.PopupEntity(Loc.GetString("detective-board-no-case"), ent, args.User);
            return;
        }

        LocId message = TryPin(ent, current, args.Used) ? "detective-board-pinned" : "detective-board-full";
        _popup.PopupEntity(Loc.GetString(message, ("item", args.Used)), ent, args.User);
    }

    private bool TryPin(Entity<DetectiveBoardComponent> ent, DetectiveCase current, EntityUid item)
    {
        if (current.Evidence.Count >= ent.Comp.MaxEvidence || !_container.Insert(item, ent.Comp.Pinned))
            return false;

        var index = current.Evidence.Count;
        current.Evidence.Add(new DetectiveEvidence
        {
            Id = ++ent.Comp.LastId,
            Item = GetNetEntity(item),
            Name = Truncate(Name(item), DetectiveBoardComponent.MaxNameLength),
            Position = new Vector2(index % CardsPerRow, index / CardsPerRow) * CardSpacing,
            IsPhoto = HasComp<PoloniumPhotographComponent>(item),
        });
        UpdateBoard(ent);
        return true;
    }

    private void OnTakenDown(Entity<DetectiveBoardComponent> ent, ref DetectiveBoardRemoveDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled)
            return;

        args.Handled = true;
        // On the floor by the user, the board itself hangs inside the wall.
        var coords = Transform(args.User).Coordinates;
        _container.EmptyContainer(ent.Comp.Pinned, true, coords);
        _hands.PickupOrDrop(args.User, Spawn(ent.Comp.Frame, coords));
        QueueDel(ent);
    }

    private static DetectiveCase? GetCurrentCase(DetectiveBoardComponent board)
    {
        return board.CurrentCase < board.Cases.Count ? board.Cases[board.CurrentCase] : null;
    }

    private static DetectiveCase? FindCase(DetectiveBoardComponent board, int id)
    {
        return board.Cases.Find(c => c.Id == id);
    }

    private static (DetectiveCase Case, DetectiveEvidence Evidence)? FindEvidence(DetectiveBoardComponent board, int id)
    {
        foreach (var boardCase in board.Cases)
        {
            if (boardCase.Evidence.Find(e => e.Id == id) is { } evidence)
                return (boardCase, evidence);
        }

        return null;
    }

    /// <summary>
    /// Texts come from the client, which can send anything, null included.
    /// </summary>
    private static string Truncate(string? text, int length)
    {
        text = (text ?? string.Empty).Trim();
        return text.Length <= length ? text : text[..length];
    }

    private void OnAddCase(Entity<DetectiveBoardComponent> ent, ref DetectiveBoardAddCaseMessage args)
    {
        var name = Truncate(args.Name, DetectiveBoardComponent.MaxNameLength);
        if (name.Length == 0 || ent.Comp.Cases.Count >= ent.Comp.MaxCases || !Enum.IsDefined(args.Color))
            return;

        ent.Comp.Cases.Add(new DetectiveCase { Id = ++ent.Comp.LastId, Name = name, Color = args.Color });
        ent.Comp.CurrentCase = ent.Comp.Cases.Count - 1;
        UpdateBoard(ent);
    }

    private void OnSelectCase(Entity<DetectiveBoardComponent> ent, ref DetectiveBoardSelectCaseMessage args)
    {
        if (FindCase(ent.Comp, args.CaseId) is not { } selected)
            return;

        ent.Comp.CurrentCase = ent.Comp.Cases.IndexOf(selected);
        UpdateBoard(ent);
    }

    private void OnRenameCase(Entity<DetectiveBoardComponent> ent, ref DetectiveBoardRenameCaseMessage args)
    {
        var name = Truncate(args.Name, DetectiveBoardComponent.MaxNameLength);
        if (name.Length == 0 || FindCase(ent.Comp, args.CaseId) is not { } renamed)
            return;

        renamed.Name = name;
        UpdateBoard(ent);
    }

    private void OnRemoveCase(Entity<DetectiveBoardComponent> ent, ref DetectiveBoardRemoveCaseMessage args)
    {
        if (FindCase(ent.Comp, args.CaseId) is not { } removed)
            return;

        var coords = Transform(args.Actor).Coordinates;
        foreach (var evidence in removed.Evidence.ToArray())
        {
            if (TryGetEntity(evidence.Item, out var item))
                _container.Remove(item.Value, ent.Comp.Pinned, destination: coords);
        }

        ent.Comp.Cases.Remove(removed);
        ent.Comp.CurrentCase = Math.Clamp(ent.Comp.CurrentCase, 0, Math.Max(ent.Comp.Cases.Count - 1, 0));
        UpdateBoard(ent);
    }

    private void OnMove(Entity<DetectiveBoardComponent> ent, ref DetectiveBoardMoveMessage args)
    {
        if (FindEvidence(ent.Comp, args.EvidenceId) is not { } found
            || !float.IsFinite(args.Position.X)
            || !float.IsFinite(args.Position.Y))
            return;

        found.Evidence.Position = Vector2.Clamp(args.Position, Vector2.Zero, DetectiveBoardComponent.Size);
        UpdateUi(ent);
    }

    private void OnDescribe(Entity<DetectiveBoardComponent> ent, ref DetectiveBoardDescribeMessage args)
    {
        if (FindEvidence(ent.Comp, args.EvidenceId) is not { } found)
            return;

        var name = Truncate(args.Name, DetectiveBoardComponent.MaxNameLength);
        if (name.Length > 0)
            found.Evidence.Name = name;

        found.Evidence.Description = Truncate(args.Description, DetectiveBoardComponent.MaxDescriptionLength);
        UpdateUi(ent);
    }

    private void OnUnpin(Entity<DetectiveBoardComponent> ent, ref DetectiveBoardUnpinMessage args)
    {
        if (FindEvidence(ent.Comp, args.EvidenceId) is not { } found
            || !TryGetEntity(found.Evidence.Item, out var item)
            || !_container.Remove(item.Value, ent.Comp.Pinned))
            return;

        _hands.PickupOrDrop(args.Actor, item.Value);
    }

    /// <summary>
    /// However the item left, by hand or deleted, its card and strings go with it.
    /// </summary>
    private void OnItemRemoved(Entity<DetectiveBoardComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID != DetectiveBoardComponent.ContainerId || TerminatingOrDeleted(ent))
            return;

        var item = GetNetEntity(args.Entity);
        foreach (var boardCase in ent.Comp.Cases)
        {
            if (boardCase.Evidence.Find(e => e.Item == item) is not { } evidence)
                continue;

            boardCase.Evidence.Remove(evidence);
            boardCase.Strings.RemoveWhere(s => s.First == evidence.Id || s.Second == evidence.Id);
            break;
        }

        UpdateBoard(ent);
    }

    private void OnString(Entity<DetectiveBoardComponent> ent, ref DetectiveBoardStringMessage args)
    {
        if (args.First == args.Second
            || FindEvidence(ent.Comp, args.First) is not { } first
            || FindEvidence(ent.Comp, args.Second) is not { } second
            || first.Case != second.Case)
            return;

        var pair = (Math.Min(args.First, args.Second), Math.Max(args.First, args.Second));
        if (!first.Case.Strings.Remove(pair))
            first.Case.Strings.Add(pair);

        UpdateUi(ent);
    }

    private void OnRequestContent(Entity<DetectiveBoardComponent> ent, ref DetectiveBoardRequestContentMessage args)
    {
        if (FindEvidence(ent.Comp, args.EvidenceId) is not { } found || !TryGetEntity(found.Evidence.Item, out var item))
            return;

        var photo = TryComp<PoloniumPhotographComponent>(item, out var photograph)
            ? _photos.GetStoredPhoto(photograph.PhotoId)
            : null;
        var text = CompOrNull<PaperComponent>(item)?.Content;
        _ui.ServerSendUiMessage(ent.Owner,
            DetectiveBoardUiKey.Key,
            new DetectiveBoardContentMessage(args.EvidenceId, text, photo),
            args.Actor);
    }

    private void UpdateBoard(Entity<DetectiveBoardComponent> ent)
    {
        var notices = Math.Min(GetCurrentCase(ent.Comp)?.Evidence.Count ?? 0, MaxNotices);
        _appearance.SetData(ent, DetectiveBoardVisuals.Notices, notices);
        UpdateUi(ent);
    }

    private void UpdateUi(Entity<DetectiveBoardComponent> ent)
    {
        _ui.SetUiState(ent.Owner,
            DetectiveBoardUiKey.Key,
            new DetectiveBoardState(ent.Comp.Cases, ent.Comp.CurrentCase, ent.Comp.MaxCases));
    }
}
