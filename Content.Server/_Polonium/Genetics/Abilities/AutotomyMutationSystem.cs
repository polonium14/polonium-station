// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Administration.Logs;
using Content.Shared.Body;
using Content.Shared.Database;
using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Popups;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class AutotomyMutationSystem : EntitySystem
{
    [Dependency] private BodySystem _body = default!;
    [Dependency] private DetachableOrganSystem _detachable = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    /// <summary>
    /// The mob would die without these.
    /// </summary>
    private static readonly HashSet<ProtoId<OrganCategoryPrototype>> Vital = ["Head", "Torso"];

    [SubscribeLocalEvent]
    private void OnAction(Entity<AutotomyMutationComponent> ent, ref MutationInstantActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        var user = args.Performer;
        var limbs = new List<Entity<DetachableOrganComponent>>();
        foreach (var organ in _body.EnumerateOrgans<DetachableOrganComponent>(user))
        {
            if (organ.Comp1.Category is { } category && !Vital.Contains(category))
                limbs.Add((organ, organ.Comp2));
        }

        if (limbs.Count == 0)
        {
            _popup.PopupEntity(Loc.GetString("mutation-autotomy-failed"), user, user);
            return;
        }

        var limb = _random.Pick(limbs);
        _popup.PopupEntity(Loc.GetString("mutation-autotomy-popup", ("limb", limb.Owner)), user, user, PopupType.MediumCaution);
        _detachable.Detach(limb.AsNullable());
        _adminLog.Add(LogType.Genetics, LogImpact.Low, $"{user:user} dropped their {limb.Owner:limb} using autotomy");
    }
}
