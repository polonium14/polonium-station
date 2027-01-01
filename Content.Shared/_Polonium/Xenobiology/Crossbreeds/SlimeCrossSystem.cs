using Content.Shared.Examine;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Xenobiology.Crossbreeds;

public sealed partial class SlimeCrossSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _prototype = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SlimeCrossComponent, ExaminedEvent>(OnExamined);
    }

    private void OnExamined(Entity<SlimeCrossComponent> ent, ref ExaminedEvent args)
    {
        if (args.IsInDetailsRange)
            args.PushMarkup(Loc.GetString(_prototype.Index(ent.Comp.Family).Usage));
    }
}
