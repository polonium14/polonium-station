using System.Linq;
using Content.Shared._Polonium.SlotMachine;
using Content.Shared.GameTicking;
using Content.Shared.Station.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server._Polonium.Economy;

/// <summary>
/// Counts what the crew earned and spent during the round and shows it in the round end summary,
/// together with the richest crew members.
/// </summary>
public sealed partial class EconomySummarySystem : EntitySystem
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private PersonalBankSystem _bank = default!;
    [Dependency] private StationSystem _station = default!;

    /// <summary>
    /// How many of the richest crew members the summary lists.
    /// </summary>
    private const int RichestCount = 3;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SlotMachineComponent, SlotMachineSpunEvent>(OnSlotMachineSpun);
        SubscribeLocalEvent<RoundEndTextAppendEvent>(OnRoundEndText);
    }

    /// <summary>
    /// Adds spesos to one of the station's round totals.
    /// </summary>
    public void Add(EntityUid station, EconomyTotal total, int amount)
    {
        if (amount <= 0)
            return;

        var summary = EnsureComp<EconomySummaryComponent>(station);
        summary.Totals[total] = summary.Totals.GetValueOrDefault(total) + amount;
    }

    private void OnSlotMachineSpun(Entity<SlotMachineComponent> ent, ref SlotMachineSpunEvent args)
    {
        // A machine off every station counts nowhere, like a vending machine there keeps no money.
        if (_station.GetOwningStation(ent) is not { } station)
            return;

        Add(station, EconomyTotal.SlotMachineStakes, args.Stake);
        Add(station, EconomyTotal.SlotMachinePayouts, args.Payout);
    }

    private void OnRoundEndText(ref RoundEndTextAppendEvent args)
    {
        var totals = new Dictionary<EconomyTotal, int>();
        var summaries = EntityQueryEnumerator<EconomySummaryComponent>();
        while (summaries.MoveNext(out var summary))
        {
            foreach (var (total, amount) in summary.Totals)
            {
                totals[total] = totals.GetValueOrDefault(total) + amount;
            }
        }

        // Central Command pays the Captain and its own staff the most, so they would top the list every round.
        var richest = _bank.GetAllAccounts()
            .Where(a => a.Account.Balance > 0 && _bank.GetSalary(a.Account) is not { Amount: > 0, Account: null })
            .OrderByDescending(a => a.Account.Balance)
            .Take(RichestCount)
            .ToList();

        if (totals.Count == 0 && richest.Count == 0)
            return;

        int Get(EconomyTotal total) => totals.GetValueOrDefault(total);

        args.AddLine(Loc.GetString("economy-round-end-header"));
        args.AddLine(Loc.GetString("economy-round-end-salaries", ("amount", Get(EconomyTotal.Salaries))));
        args.AddLine(Loc.GetString("economy-round-end-spending",
            ("vending", Get(EconomyTotal.Vending)),
            ("orders", Get(EconomyTotal.PrivateOrders)),
            ("terminals", Get(EconomyTotal.Terminals))));
        args.AddLine(Loc.GetString("economy-round-end-slot-machines",
            ("stakes", Get(EconomyTotal.SlotMachineStakes)),
            ("payouts", Get(EconomyTotal.SlotMachinePayouts))));
        args.AddLine(Loc.GetString("economy-round-end-tourists", ("amount", Get(EconomyTotal.Tourists))));

        if (richest.Count > 0)
            args.AddLine(Loc.GetString("economy-round-end-richest-header"));

        for (var i = 0; i < richest.Count; i++)
        {
            var account = richest[i].Account;
            var job = _bank.GetJob(account) is { } jobId && _proto.TryIndex(jobId, out var jobProto)
                ? jobProto.LocalizedName
                : Loc.GetString("economy-round-end-unknown-job");

            args.AddLine(Loc.GetString("economy-round-end-richest",
                ("place", i + 1),
                ("name", FormattedMessage.EscapeText(account.OwnerName)),
                ("job", FormattedMessage.EscapeText(job)),
                ("balance", account.Balance)));
        }
    }
}
