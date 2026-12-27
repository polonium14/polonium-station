using Content.Shared.Examine;

namespace Content.Shared._Polonium.Genetics.Abilities;

public sealed partial class GildedSystem : EntitySystem
{
    [SubscribeLocalEvent]
    private void OnExamined(Entity<GildedComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString("gilded-component-examine"));
    }
}
