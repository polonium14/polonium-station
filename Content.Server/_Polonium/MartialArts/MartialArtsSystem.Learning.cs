// Ported from Goob Station (https://github.com/Goob-Station/Goob-Station), reworked for Polonium.
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.MartialArts;
using Content.Shared.Changeling.Components;
using Content.Shared.Clothing;
using Content.Shared.Database;
using Content.Shared.Interaction.Events;
using Content.Shared.Popups;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Polonium.MartialArts;

public sealed partial class MartialArtsSystem
{
    private void InitializeLearning()
    {
        SubscribeLocalEvent<MartialArtManualComponent, UseInHandEvent>(OnReadManual);
        SubscribeLocalEvent<ClothingMartialArtComponent, ClothingGotEquippedEvent>(OnClothingEquipped);
        SubscribeLocalEvent<ClothingMartialArtComponent, ClothingGotUnequippedEvent>(OnClothingUnequipped);
    }

    private void OnReadManual(Entity<MartialArtManualComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        var user = args.User;
        var comp = ent.Comp;

        // A chef who reads the manual can use the style everywhere.
        var unbinds = TryComp<MartialArtsKnowledgeComponent>(user, out var known)
                      && known.KitchenBound
                      && known.Style == comp.Style
                      && !HasComp<ChangelingIdentityComponent>(user);
        if (!unbinds && !CanLearn(user, ent))
            return;

        if (comp.Student != user)
        {
            comp.Student = user;
            comp.LessonsTaken = 0;
            comp.NextLesson = TimeSpan.Zero;
        }

        if (Timing.CurTime < comp.NextLesson)
        {
            Popup.PopupEntity(Loc.GetString("martial-arts-manual-waiting"), ent, user, PopupType.MediumCaution);
            return;
        }

        comp.LessonsTaken++;
        if (comp.LessonsTaken < comp.Lessons)
        {
            comp.NextLesson = Timing.CurTime + _random.Next(comp.MinLessonDelay, comp.MaxLessonDelay);
            Popup.PopupEntity(Loc.GetString("martial-arts-manual-advance"), ent, user, PopupType.Medium);
            return;
        }

        Teach(user, comp.Style);

        if (comp.Faction is { } faction)
            _faction.AddFaction(user, faction);
        if (comp.TeachesDodging)
            EnsureComp<ShotDodgeComponent>(user);

        Popup.PopupEntity(Loc.GetString(comp.LearnedMessage), user, user, PopupType.Large);

        var coordinates = Transform(user).Coordinates;
        Audio.PlayPvs(comp.BurnSound, coordinates);
        SpawnAtPosition(comp.Remains, coordinates);
        QueueDel(ent);
    }

    private void OnClothingEquipped(Entity<ClothingMartialArtComponent> ent, ref ClothingGotEquippedEvent args)
    {
        GiveClothingStyle(ent, args.Wearer);
    }

    private void GiveClothingStyle(Entity<ClothingMartialArtComponent> ent, EntityUid wearer)
    {
        if (!CanLearn(wearer, ent))
            return;

        Teach(wearer, ent.Comp.Style);
        ent.Comp.Student = wearer;
    }

    private void OnClothingUnequipped(Entity<ClothingMartialArtComponent> ent, ref ClothingGotUnequippedEvent args)
    {
        if (ent.Comp.Student != args.Wearer)
            return;

        ent.Comp.Student = null;
        RemComp<MartialArtsKnowledgeComponent>(args.Wearer);
        GiveCarriedStyles(args.Wearer);
    }

    private void Teach(EntityUid user, ProtoId<MartialArtPrototype> style)
    {
        var knowledge = EnsureComp<MartialArtsKnowledgeComponent>(user);
        knowledge.Style = style;
        knowledge.KitchenBound = false;
        knowledge.LastAttacks.Clear();
        Dirty(user, knowledge);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(user):user} can now use the martial art {style}");
    }

    /// <summary>
    /// Nobody can know two styles, and changelings cannot learn any.
    /// </summary>
    private bool CanLearn(EntityUid user, EntityUid source)
    {
        string? reason = null;
        if (HasComp<ChangelingIdentityComponent>(user))
            reason = "martial-arts-fail-changeling";
        else if (HasComp<MartialArtsKnowledgeComponent>(user) || HasComp<KravMagaComponent>(user))
            reason = "martial-arts-fail-know-another";

        if (reason == null)
            return true;

        Popup.PopupEntity(Loc.GetString(reason), source, user);
        return false;
    }
}
