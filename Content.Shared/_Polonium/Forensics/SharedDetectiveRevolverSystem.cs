using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Tag;
using Content.Shared.Tools.Systems;
using Content.Shared.Verbs;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Weapons.Ranged.Systems;

namespace Content.Shared._Polonium.Forensics;

public abstract partial class SharedDetectiveRevolverSystem : EntitySystem
{
    [Dependency] protected SharedGunSystem Gun = default!;
    [Dependency] protected SharedPopupSystem Popup = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedToolSystem _tool = default!;
    [Dependency] private TagSystem _tag = default!;

    private static readonly VerbCategory SkinCategory = new("detective-revolver-skin-category", null);

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<DetectiveRevolverComponent, InteractUsingEvent>(OnInteractUsing, before: [typeof(SharedGunSystem)]);
        SubscribeLocalEvent<DetectiveRevolverComponent, ModifyRevolverDoAfterEvent>(OnModified);
        SubscribeLocalEvent<DetectiveRevolverComponent, GunRefreshModifiersEvent>(OnRefreshModifiers);
        SubscribeLocalEvent<DetectiveRevolverComponent, GetVerbsEvent<InteractionVerb>>(OnGetVerbs);
        SubscribeLocalEvent<DetectiveRevolverComponent, ExaminedEvent>(OnExamined);
    }

    protected int GetLoadedRounds(EntityUid gun)
    {
        var ev = new GetAmmoCountEvent();
        RaiseLocalEvent(gun, ref ev);
        return ev.Count;
    }

    /// <summary>
    /// Fires the loaded round at the person who works on the revolver.
    /// </summary>
    protected virtual void ShootSelf(Entity<DetectiveRevolverComponent> ent, EntityUid user)
    {
    }

    private void OnInteractUsing(Entity<DetectiveRevolverComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        if (_tool.HasQuality(args.Used, ent.Comp.ModifyTool))
        {
            args.Handled = true;
            if (GetLoadedRounds(ent) > 0)
            {
                ShootSelf(ent, args.User);
                return;
            }

            if (_tool.UseTool(args.Used, args.User, ent, (float) ent.Comp.ModifyDelay.TotalSeconds, ent.Comp.ModifyTool, new ModifyRevolverDoAfterEvent()))
                Popup.PopupClient(Loc.GetString(ent.Comp.Modified ? "detective-revolver-restore-start" : "detective-revolver-modify-start"), ent, args.User);
            return;
        }

        // The gun itself accepts both calibers, only one of them fits at a time.
        if (!_tag.HasAnyTag(args.Used, ent.Comp.Modified ? ent.Comp.StandardAmmo : ent.Comp.ModifiedAmmo))
            return;

        args.Handled = true;
        Popup.PopupClient(Loc.GetString("detective-revolver-wrong-caliber"), ent, args.User);
    }

    private void OnModified(Entity<DetectiveRevolverComponent> ent, ref ModifyRevolverDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled)
            return;

        args.Handled = true;
        if (GetLoadedRounds(ent) > 0)
        {
            Popup.PopupClient(Loc.GetString("detective-revolver-loaded"), ent, args.User);
            return;
        }

        ent.Comp.Modified = !ent.Comp.Modified;
        Dirty(ent);
        Gun.RefreshModifiers(ent.Owner);
        Popup.PopupClient(Loc.GetString(ent.Comp.Modified ? "detective-revolver-modified" : "detective-revolver-restored"), ent, args.User);
    }

    private void OnRefreshModifiers(Entity<DetectiveRevolverComponent> ent, ref GunRefreshModifiersEvent args)
    {
        if (!ent.Comp.Modified)
            return;

        args.FireRate *= ent.Comp.ModifiedFireRate;
        args.SoundGunshot = ent.Comp.ModifiedSound;
    }

    private void OnGetVerbs(Entity<DetectiveRevolverComponent> ent, ref GetVerbsEvent<InteractionVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands == null || ent.Comp.SkinPicked)
            return;

        foreach (var skin in Enum.GetValues<DetectiveRevolverSkin>())
        {
            args.Verbs.Add(new InteractionVerb
            {
                Text = Loc.GetString(GetSkinName(skin)),
                Category = SkinCategory,
                Priority = -(int) skin,
                Act = () => PickSkin(ent, skin),
            });
        }
    }

    private void PickSkin(Entity<DetectiveRevolverComponent> ent, DetectiveRevolverSkin skin)
    {
        if (ent.Comp.SkinPicked)
            return;

        ent.Comp.SkinPicked = true;
        Dirty(ent);
        _appearance.SetData(ent, DetectiveRevolverVisuals.Skin, skin);
    }

    private static LocId GetSkinName(DetectiveRevolverSkin skin)
    {
        return skin switch
        {
            DetectiveRevolverSkin.Standard => "detective-revolver-skin-standard",
            DetectiveRevolverSkin.Fitz => "detective-revolver-skin-fitz",
            DetectiveRevolverSkin.Police => "detective-revolver-skin-police",
            DetectiveRevolverSkin.Blued => "detective-revolver-skin-blued",
            DetectiveRevolverSkin.Stainless => "detective-revolver-skin-stainless",
            DetectiveRevolverSkin.Gold => "detective-revolver-skin-gold",
            DetectiveRevolverSkin.Leopard => "detective-revolver-skin-leopard",
            DetectiveRevolverSkin.Peacemaker => "detective-revolver-skin-peacemaker",
            _ => "detective-revolver-skin-panther",
        };
    }

    private void OnExamined(Entity<DetectiveRevolverComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.Modified && args.IsInDetailsRange)
            args.PushMarkup(Loc.GetString("detective-revolver-examine-modified"));
    }
}
