using Content.Shared.Body;
using Content.Shared.Cloning.Events;
using Content.Shared.Mobs;
using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Popups;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class HulkMutationSystem : EntitySystem
{
    [Dependency] private MutationSystem _mutation = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedVisualBodySystem _visualBody = default!;

    [SubscribeLocalEvent]
    private void OnAdded(Entity<HulkMutationComponent> ent, ref MutationAddedEvent args)
    {
        ent.Comp.OldSkinColor = null;
        if (GetProfile(args.Target) is not { } profile || profile.SkinColor == ent.Comp.SkinColor)
            return;

        ent.Comp.OldSkinColor = profile.SkinColor;
        SetSkinColor(args.Target, profile, ent.Comp.SkinColor);
    }

    [SubscribeLocalEvent]
    private void OnRemoved(Entity<HulkMutationComponent> ent, ref MutationRemovedEvent args)
    {
        RestoreSkinColor(ent, args.Target);
        ent.Comp.OldSkinColor = null;
    }

    [SubscribeLocalEvent]
    private void OnCloning(Entity<HulkMutationComponent> ent, ref CloningEvent args)
    {
        RestoreSkinColor(ent, args.CloneUid);
    }

    /// <summary>
    /// Beating the hulk up is the way to stop it.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnStateChanged(Entity<HulkMutationComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState == MobState.Alive || !TryComp<MutatableComponent>(args.Target, out var mutatable))
            return;

        _popup.PopupEntity(Loc.GetString("mutation-hulk-calm"), args.Target, args.Target, PopupType.LargeCaution);
        _mutation.RemoveMutation((args.Target, mutatable), _mutation.GetID(ent), automatic: true);
    }

    private void RestoreSkinColor(Entity<HulkMutationComponent> ent, EntityUid target)
    {
        // something else could have changed it in the meantime
        if (ent.Comp.OldSkinColor is { } color && GetProfile(target) is { } profile && profile.SkinColor == ent.Comp.SkinColor)
            SetSkinColor(target, profile, color);
    }

    private OrganProfileData? GetProfile(EntityUid target)
    {
        if (!_visualBody.TryGatherMarkingsData(target, null, out var profiles, out _, out _))
            return null;

        foreach (var profile in profiles.Values)
        {
            return profile;
        }

        return null;
    }

    private void SetSkinColor(EntityUid target, OrganProfileData profile, Color color)
    {
        _visualBody.ApplyProfile(target, new OrganProfileData
        {
            Sex = profile.Sex,
            EyeColor = profile.EyeColor,
            SkinColor = color,
        });
    }
}
