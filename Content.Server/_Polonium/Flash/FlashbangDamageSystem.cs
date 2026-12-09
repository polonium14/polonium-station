using Content.Server._Polonium.Body;
using Content.Shared._Polonium.Body;
using Content.Shared._Polonium.Flash;
using Content.Shared.Administration.Logs;
using Content.Shared.Body;
using Content.Shared.Database;
using Content.Shared.Flash;
using Content.Shared.Inventory;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;
using Content.Shared.Trigger;
using Content.Shared.Trigger.Systems;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Flash;

/// <summary>
/// Damages ears and eyes and deafens for a <see cref="FlashbangDamageOnTriggerComponent"/>.
/// </summary>
public sealed partial class FlashbangDamageSystem : XOnTriggerSystem<FlashbangDamageOnTriggerComponent>
{
    [Dependency] private ISharedAdminLogManager _adminLogger = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private OrganHealingSystem _organs = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StatusEffectsSystem _status = default!;

    private static readonly HashSet<ProtoId<OrganCategoryPrototype>> Eyes = ["Eyes"];
    private static readonly HashSet<ProtoId<OrganCategoryPrototype>> Ears = ["Ears"];

    private readonly HashSet<Entity<BodyComponent>> _bodies = new();

    public override void Initialize()
    {
        base.Initialize();

        // Raised on the grenade for each target its flash got, after flash protection and line of sight.
        SubscribeLocalEvent<FlashbangDamageOnTriggerComponent, AfterFlashedEvent>(OnFlashed);
    }

    protected override void OnTrigger(Entity<FlashbangDamageOnTriggerComponent> ent, EntityUid target, ref TriggerEvent args)
    {
        // Sound goes around corners, so the bang needs no line of sight.
        _bodies.Clear();
        _lookup.GetEntitiesInRange(Transform(target).Coordinates, ent.Comp.Range, _bodies);
        foreach (var body in _bodies)
        {
            if (HasEarProtection(body))
                continue;

            var falloff = Falloff(ent, target, body);
            var damage = float.Lerp(ent.Comp.EarDamageEdge, ent.Comp.EarDamageCenter, falloff);
            foreach (var ears in _organs.GetLivingOrgans(body, Ears, []))
            {
                _organs.DamageOrgan(ears, damage);
            }

            var deafen = ent.Comp.DeafenEdge + (ent.Comp.DeafenCenter - ent.Comp.DeafenEdge) * falloff;
            if (!_status.TryUpdateStatusEffectDuration(body, ent.Comp.DeafenEffect, deafen))
                continue;

            _popup.PopupEntity(Loc.GetString("flashbang-deafened"), body, body, PopupType.MediumCaution);
            _adminLogger.Add(LogType.Damaged, LogImpact.Low,
                $"{ToPrettyString(target):grenade} deafened {ToPrettyString(body):target} for {deafen.TotalSeconds:0}s and took {damage:0.#} ear integrity");
        }
    }

    private void OnFlashed(Entity<FlashbangDamageOnTriggerComponent> ent, ref AfterFlashedEvent args)
    {
        // The event also goes to the user and the target, only take it once.
        if (args.Used != ent.Owner)
            return;

        var damage = float.Lerp(ent.Comp.EyeDamageEdge, ent.Comp.EyeDamageCenter, Falloff(ent, ent, args.Target));
        foreach (var eyes in _organs.GetLivingOrgans(args.Target, Eyes, []))
        {
            _organs.DamageOrgan(eyes, damage);
        }
    }

    /// <summary>
    /// 1 at the centre, 0 at the edge of the range.
    /// </summary>
    private float Falloff(Entity<FlashbangDamageOnTriggerComponent> ent, EntityUid source, EntityUid target)
    {
        var distance = (_transform.GetWorldPosition(target) - _transform.GetWorldPosition(source)).Length();
        return Math.Clamp(1f - distance / ent.Comp.Range, 0f, 1f);
    }

    private bool HasEarProtection(EntityUid uid)
    {
        if (!_inventory.TryGetContainerSlotEnumerator(uid, out var slots, SlotFlags.EARS | SlotFlags.HEAD))
            return false;

        while (slots.NextItem(out var item))
        {
            if (HasComp<EarProtectionComponent>(item))
                return true;
        }

        return false;
    }
}
