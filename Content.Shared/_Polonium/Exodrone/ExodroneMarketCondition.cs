using Content.Shared.Cargo.Prototypes;
using Content.Shared.EntityTable;
using Content.Shared.EntityTable.Conditions;
using Content.Shared.EntityTable.EntitySelectors;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Exodrone;

/// <summary>
/// Met if any station can already order from all of the given markets.
/// </summary>
public sealed partial class ExodroneMarketCondition : EntityTableCondition
{
    [DataField(required: true)]
    public List<ProtoId<CargoMarketPrototype>> Markets = new();

    protected override bool EvaluateImplementation(EntityTableSelector root,
        IEntityManager entMan,
        IPrototypeManager proto,
        EntityTableContext ctx)
    {
        foreach (var market in Markets)
        {
            var ev = new ExodroneMarketUnlockedEvent(market);
            entMan.EventBus.RaiseEvent(EventSource.Local, ref ev);
            if (!ev.Unlocked)
                return false;
        }

        return true;
    }
}

/// <summary>
/// Raised to find out whether any station can order from a market. Only the server knows.
/// </summary>
[ByRefEvent]
public record struct ExodroneMarketUnlockedEvent(ProtoId<CargoMarketPrototype> Market, bool Unlocked = false);
