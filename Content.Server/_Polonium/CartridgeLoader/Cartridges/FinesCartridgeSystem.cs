using System.Linq;
using Content.Server._Polonium.Economy;
using Content.Shared._Polonium.CartridgeLoader.Cartridges;
using Content.Shared._Polonium.Economy;
using Content.Shared.Access.Systems;
using Content.Shared.CartridgeLoader;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.PDA;
using Content.Shared.Popups;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.CartridgeLoader.Cartridges;

/// <summary>
/// Handles the Fines PDA program. The checks are in <see cref="FineSystem"/>; this system only finds
/// the ID card in the PDA, checks its access, reports the result and prints the ticket.
/// </summary>
public sealed partial class FinesCartridgeSystem : EntitySystem
{
    [Dependency] private AccessReaderSystem _accessReader = default!;
    [Dependency] private CartridgeLoaderSystem _cartridgeLoader = default!;
    [Dependency] private FineSystem _fines = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private PersonalBankSystem _bank = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<FinesCartridgeComponent, CartridgeUiReadyEvent>(OnUiReady);
        SubscribeLocalEvent<FinesCartridgeComponent, CartridgeMessageEvent>(OnUiMessage);
        SubscribeLocalEvent<FinesChangedEvent>(OnFinesChanged);
    }

    private void OnUiReady(Entity<FinesCartridgeComponent> ent, ref CartridgeUiReadyEvent args)
    {
        UpdateUiState(ent, args.Loader);
    }

    private void OnUiMessage(EntityUid uid, FinesCartridgeComponent component, CartridgeMessageEvent args)
    {
        Entity<FinesCartridgeComponent> ent = (uid, component);
        var loader = GetEntity(args.LoaderUid);
        var user = args.Actor;

        if (args is not (FinesLookupMessage or FinesIssueMessage or FinesCancelMessage))
            return;

        component.Error = null;
        if (!TryGetAuthorizedCard(ent, loader, out var card))
        {
            component.Error = "fines-error-access";
            UpdateUiState(ent, loader);
            return;
        }

        switch (args)
        {
            case FinesLookupMessage lookup:
                component.LookupNumber = lookup.AccountNumber;
                break;

            case FinesIssueMessage issue:
                // Strings from the network can be null.
                component.Error = _fines.TryIssue(card, issue.AccountNumber, issue.Amount, issue.Reason ?? string.Empty, user, out var fine);
                if (fine != null)
                {
                    PrintTicket(ent, fine, loader, user);
                    _popup.PopupEntity(Loc.GetString("fines-popup-issued", ("amount", issue.Amount)), loader, user);
                }
                break;

            case FinesCancelMessage cancel:
                component.Error = _fines.TryCancel(card, cancel.FineId, user);
                break;
        }

        UpdateUiState(ent, loader);
    }

    private void OnFinesChanged(ref FinesChangedEvent args)
    {
        var query = EntityQueryEnumerator<FinesCartridgeComponent, CartridgeComponent>();
        while (query.MoveNext(out var uid, out var app, out var cartridge))
        {
            if (cartridge.LoaderUid is not { } loader
                || !TryComp<CartridgeLoaderComponent>(loader, out var loaderComp)
                || loaderComp.ActiveProgram != uid
                || !_ui.IsUiOpen(loader, loaderComp.UiKey))
                continue;

            UpdateUiState((uid, app), loader);
        }
    }

    /// <summary>
    /// Prints the ticket of a fine just issued into the issuer's hands, or at their feet if their hands are full.
    /// </summary>
    private void PrintTicket(Entity<FinesCartridgeComponent> ent, Fine fine, EntityUid loader, EntityUid user)
    {
        var ticket = SpawnNextToOrDrop(ent.Comp.TicketPrototype, user);
        var comp = EnsureComp<FineTicketComponent>(ticket);
        comp.FineId = fine.Id;
        comp.AccountNumber = fine.AccountNumber;
        comp.Name = _bank.TryGetAccount(fine.AccountNumber, out _, out var account) ? account.OwnerName : string.Empty;
        comp.Amount = fine.Amount;
        comp.Reason = fine.Reason;
        comp.IssuedBy = fine.IssuedBy;
        comp.Time = fine.Time;
        comp.Deadline = fine.Deadline;
        Dirty(ticket, comp);

        _hands.PickupOrDrop(user, ticket);
        _audio.PlayPvs(ent.Comp.PrintSound, loader);
    }

    /// <summary>
    /// The ID card in the PDA, if it passes the program's access reader.
    /// </summary>
    private bool TryGetAuthorizedCard(EntityUid program, EntityUid loader, out EntityUid card)
    {
        card = default;
        if (!TryComp<PdaComponent>(loader, out var pda) || pda.ContainedId is not { } id || !_accessReader.IsAllowed(id, program))
            return false;

        card = id;
        return true;
    }

    private string GetJobName(PersonalBankAccount account)
    {
        return _bank.GetJob(account) is { } job && _proto.TryIndex(job, out var proto)
            ? proto.LocalizedName
            : string.Empty;
    }

    private void UpdateUiState(Entity<FinesCartridgeComponent> ent, EntityUid loader)
    {
        var authorized = TryGetAuthorizedCard(ent, loader, out var card);
        var state = new FinesUiState(authorized) { Error = ent.Comp.Error };

        if (authorized)
        {
            state.Fines = _fines.GetFines(card);
            state.ExpiredFines = _fines.GetExpiredFines();
            state.IssuerName = _fines.GetCardName(card);
            state.LookupNumber = ent.Comp.LookupNumber;
            if (ent.Comp.LookupNumber is { } number && _bank.TryGetAccount(number, out _, out var account))
            {
                state.LookupName = account.OwnerName;
                state.LookupMaxAmount = _bank.GetSalary(account).Amount;
            }

            state.Accounts = _bank.GetAllAccounts()
                .Select(a => new FinesAccountEntry(a.Account.Number, a.Account.OwnerName, GetJobName(a.Account)))
                .OrderBy(entry => entry.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        _cartridgeLoader.UpdateCartridgeUiState(loader, state);
    }
}
