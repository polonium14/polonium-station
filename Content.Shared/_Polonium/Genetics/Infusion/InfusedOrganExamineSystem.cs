using Content.Shared.Examine;

namespace Content.Shared._Polonium.Genetics.Infusion;

public sealed partial class InfusedOrganExamineSystem : EntitySystem
{
    [SubscribeLocalEvent]
    private void OnExamined(Entity<InfusedOrganComponent> ent, ref ExaminedEvent args)
    {
        var infusion = ProtoMan.Index(ent.Comp.Infusion);
        args.PushMarkup(Loc.GetString("infused-organ-examine", ("name", Loc.GetString(infusion.Name))));
        if (infusion.BonusOrgans > 0)
            args.PushMarkup(Loc.GetString("infused-organ-examine-bonus", ("count", infusion.BonusOrgans)));
    }
}
