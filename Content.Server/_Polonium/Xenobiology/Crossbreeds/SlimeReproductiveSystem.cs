using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Tag;
using Content.Shared.Timing.Systems;

namespace Content.Server._Polonium.Xenobiology.Crossbreeds;

public sealed partial class SlimeReproductiveSystem : EntitySystem
{
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private TagSystem _tag = default!;
    [Dependency] private UseDelaySystem _useDelay = default!;
    [Dependency] private XenoSlimeSystem _slime = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SlimeReproductiveComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<SlimeReproductiveComponent, ExaminedEvent>(OnExamined);
    }

    private void OnInteractUsing(Entity<SlimeReproductiveComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !_tag.HasTag(args.Used, ent.Comp.CubeTag))
            return;

        args.Handled = true;
        if (_useDelay.IsDelayed(ent.Owner))
        {
            _popup.PopupEntity(Loc.GetString("slime-cross-resting", ("cross", ent.Owner)), ent, args.User);
            return;
        }

        if (ent.Comp.Cubes + 1 >= ent.Comp.Cost)
        {
            if (_slime.SpawnSlime(ent.Comp.Breed, ent, args.User) == null)
            {
                _popup.PopupEntity(Loc.GetString("slime-extract-no-room"), ent, args.User);
                return;
            }

            ent.Comp.Cubes = 0;
            _useDelay.TryResetDelay(ent.Owner);
            _popup.PopupEntity(Loc.GetString("slime-reproductive-born", ("cross", ent.Owner)), ent);
        }
        else
        {
            ent.Comp.Cubes++;
            _popup.PopupEntity(Loc.GetString("slime-reproductive-cube", ("cross", ent.Owner)), ent, args.User);
        }

        QueueDel(args.Used);
    }

    private void OnExamined(Entity<SlimeReproductiveComponent> ent, ref ExaminedEvent args)
    {
        if (args.IsInDetailsRange)
            args.PushMarkup(Loc.GetString("slime-reproductive-examine", ("cubes", ent.Comp.Cubes), ("cost", ent.Comp.Cost)));
    }
}
