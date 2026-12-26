using Content.Server.Chat.Managers;
using Content.Shared._Polonium.Forensics;
using Content.Shared.Chat;
using Content.Shared.Examine;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.IdentityManagement;
using Content.Shared.Inventory;
using Content.Shared.Mobs.Components;
using Robust.Shared.Containers;
using Robust.Shared.Player;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server._Polonium.Forensics;

/// <summary>
/// Tells the wearers of investigation glasses who looks at what.
/// </summary>
public sealed partial class GazeGlassesSystem : EntitySystem
{
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedHandsSystem _hands = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MobStateComponent, TookALookEvent>(OnTookALook);
    }

    private void OnTookALook(Entity<MobStateComponent> ent, ref TookALookEvent args)
    {
        if (args.Target == ent.Owner || IsBlind(ent))
            return;

        string? message = null;
        var glasses = EntityQueryEnumerator<GazeGlassesComponent, TransformComponent>();
        while (glasses.MoveNext(out var uid, out var comp, out var xform))
        {
            var wearer = xform.ParentUid;
            if (wearer == ent.Owner
                || comp.NextReport.TryGetValue(ent, out var next) && next > _timing.CurTime
                || !TryComp<ActorComponent>(wearer, out var actor)
                || !_inventory.TryGetContainingSlot(uid, out var slot)
                || (slot.SlotFlags & SlotFlags.EYES) == 0
                || IsBlind(wearer)
                || !_examine.InRangeUnOccluded(wearer, ent, comp.Range))
                continue;

            message ??= Describe(ent, args.Target);
            if (message == null)
                return;

            // Every examine request of a client ends up here, and nothing else limits them.
            comp.NextReport[ent] = _timing.CurTime + comp.Cooldown;
            _chat.ChatMessageToOne(ChatChannel.Emotes, message, message, ent, false, actor.PlayerSession.Channel);
        }
    }

    /// <summary>
    /// What the looking person seems to be doing, or null when it cannot be seen from the outside.
    /// </summary>
    private string? Describe(EntityUid viewer, EntityUid target)
    {
        var viewerName = FormattedMessage.EscapeText(Identity.Name(viewer, EntityManager));
        if (_container.TryGetContainingContainer(target, out var container) && !_hands.IsHolding(container.Owner, target))
        {
            // Nobody sees which of their own things someone is looking at.
            if (container.Owner == viewer)
                return null;

            if (!HasComp<MobStateComponent>(container.Owner))
            {
                return Loc.GetString("gaze-glasses-looks-into",
                    ("user", viewerName),
                    ("container", FormattedMessage.EscapeText(Name(container.Owner))));
            }
        }

        return Loc.GetString("gaze-glasses-looks-at",
            ("user", viewerName),
            ("target", FormattedMessage.EscapeText(Identity.Name(target, EntityManager))));
    }

    private bool IsBlind(EntityUid uid)
    {
        return TryComp<BlindableComponent>(uid, out var blindable) && blindable.IsBlind;
    }
}
