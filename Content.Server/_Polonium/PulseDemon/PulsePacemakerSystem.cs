using Content.Shared.Body;
using Content.Shared.Electrocution;
using Content.Shared.Inventory;
using Content.Shared.Power.Components;
using Content.Shared.Power.EntitySystems;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.PulseDemon;

public sealed partial class PulsePacemakerSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedBatterySystem _battery = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PulsePacemakerComponent, OrganGotInsertedEvent>(OnInserted);
        SubscribeLocalEvent<PulsePacemakerComponent, OrganGotRemovedEvent>(OnRemoved);
        SubscribeLocalEvent<PulsePacemakerBearerComponent, ElectrocutionAttemptEvent>(OnElectrocution);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<PulsePacemakerComponent>();
        while (query.MoveNext(out _, out var pacemaker))
        {
            if (pacemaker.Body is not { } body || pacemaker.NextCharge > _timing.CurTime)
                continue;

            pacemaker.NextCharge = _timing.CurTime + pacemaker.Interval;
            foreach (var item in _inventory.GetHandOrInventoryEntities(body))
            {
                if (TryComp<BatteryComponent>(item, out var battery))
                    _battery.ChangeCharge((item, battery), battery.MaxCharge * pacemaker.ChargePart);
            }
        }
    }

    private void OnInserted(Entity<PulsePacemakerComponent> ent, ref OrganGotInsertedEvent args)
    {
        ent.Comp.Body = args.Target;
        EnsureComp<PulsePacemakerBearerComponent>(args.Target);
    }

    private void OnRemoved(Entity<PulsePacemakerComponent> ent, ref OrganGotRemovedEvent args)
    {
        ent.Comp.Body = null;
        if (!TerminatingOrDeleted(args.Target))
            RemCompDeferred<PulsePacemakerBearerComponent>(args.Target);
    }

    private void OnElectrocution(Entity<PulsePacemakerBearerComponent> ent, ref ElectrocutionAttemptEvent args)
    {
        args.SiemensCoefficient = 0f;
    }
}
