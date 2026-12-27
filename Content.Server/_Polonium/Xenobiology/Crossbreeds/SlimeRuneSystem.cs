using System.Linq;
using Content.Shared._Polonium.Xenobiology;
using Content.Shared._Polonium.Xenobiology.Crossbreeds;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.EntityEffects;
using Content.Shared.EntityTable;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Content.Shared.StepTrigger.Systems;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Xenobiology.Crossbreeds;

/// <summary>
/// Runes painted with warping crossbreeds.
/// </summary>
public sealed partial class SlimeRuneSystem : EntitySystem
{
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private EntityTableSystem _table = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedEntityEffectsSystem _effects = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStackSystem _stack = default!;
    [Dependency] private XenoSlimeSystem _slime = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SlimeRuneComponent, StepTriggerAttemptEvent>(OnStepAttempt);
        SubscribeLocalEvent<SlimeRuneComponent, StepTriggeredOffEvent>(OnStepped);
        SubscribeLocalEvent<SlimeRuneComponent, InteractHandEvent>(OnTouched);
        SubscribeLocalEvent<SlimeRitualComponent, InteractHandEvent>(OnRitual);
        SubscribeLocalEvent<SlimeRebirthRuneComponent, InteractHandEvent>(OnRebirth);
    }

    private void OnStepAttempt(Entity<SlimeRuneComponent> ent, ref StepTriggerAttemptEvent args)
    {
        args.Continue |= !ent.Comp.Touch && _timing.CurTime >= ent.Comp.ReadyAt && HasComp<MobStateComponent>(args.Tripper);
    }

    private void OnStepped(Entity<SlimeRuneComponent> ent, ref StepTriggeredOffEvent args)
    {
        if (_timing.CurTime >= ent.Comp.ReadyAt && !TerminatingOrDeleted(args.Tripper))
            Activate(ent, args.Tripper);
    }

    private void OnTouched(Entity<SlimeRuneComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled || !ent.Comp.Touch)
            return;

        args.Handled = true;
        if (_timing.CurTime >= ent.Comp.ReadyAt)
            Activate(ent, args.User);
        else
            _popup.PopupEntity(Loc.GetString("slime-cross-resting", ("cross", ent.Owner)), ent, args.User);
    }

    private void Activate(Entity<SlimeRuneComponent> ent, EntityUid user)
    {
        ent.Comp.ReadyAt = _timing.CurTime + ent.Comp.Cooldown;
        _audio.PlayPvs(ent.Comp.Sound, Transform(ent).Coordinates);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(user):user} activated {ToPrettyString(ent):entity}");

        // First, because the effects can blow the rune up.
        if (ent.Comp.SingleUse)
            QueueDel(ent);

        _effects.ApplyEffects(user, ent.Comp.Effects, 1f, user);
        _effects.ApplyEffects(ent, ent.Comp.RuneEffects, 1f, user);
    }

    private void OnRitual(Entity<SlimeRitualComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        if (_timing.CurTime < ent.Comp.ReadyAt)
        {
            _popup.PopupEntity(Loc.GetString("slime-cross-resting", ("cross", ent.Owner)), ent, args.User);
            return;
        }

        if (ent.Comp.Material is { } material && !TryTakeMaterial(ent, material, ent.Comp.Amount))
        {
            _popup.PopupEntity(
                Loc.GetString("slime-rune-needs-material", ("amount", ent.Comp.Amount), ("material", Loc.GetString(_prototype.Index(material).Name))),
                ent,
                args.User);
            return;
        }

        ent.Comp.ReadyAt = _timing.CurTime + ent.Comp.Cooldown;
        foreach (var id in _table.GetSpawns(ent.Comp.Table))
        {
            Spawn(id, Transform(ent).Coordinates);
        }

        _popup.PopupEntity(Loc.GetString("slime-rune-works"), ent);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(args.User):user} used {ToPrettyString(ent):entity}");
    }

    private bool TryTakeMaterial(EntityUid rune, ProtoId<StackPrototype> material, int amount)
    {
        foreach (var item in _lookup.GetEntitiesIntersecting(rune, LookupFlags.Uncontained))
        {
            if (TryComp<StackComponent>(item, out var stack)
                && stack.StackTypeId == material
                && _stack.TryUse((item, stack), amount))
            {
                return true;
            }
        }

        return false;
    }

    private void OnRebirth(Entity<SlimeRebirthRuneComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        var extracts = new Dictionary<string, List<EntityUid>>();
        foreach (var item in _lookup.GetEntitiesIntersecting(ent, LookupFlags.Uncontained))
        {
            if (HasComp<SlimeExtractComponent>(item) && !HasComp<SlimeCrossComponent>(item) && Prototype(item)?.ID is { } id)
                (extracts.TryGetValue(id, out var pile) ? pile : extracts[id] = new List<EntityUid>()).Add(item);
        }

        foreach (var breed in _prototype.EnumeratePrototypes<SlimeBreedPrototype>())
        {
            if (!extracts.TryGetValue(breed.Extract, out var core) || core.Count < ent.Comp.Extracts)
                continue;

            if (_slime.SpawnSlime(breed.ID, ent, args.User) is not { } slime)
            {
                _popup.PopupEntity(Loc.GetString("slime-extract-no-room"), ent, args.User);
                return;
            }

            _slime.SetStage((slime, Comp<XenoSlimeComponent>(slime)), XenoSlimeStage.Adult);
            foreach (var extract in core.Take(ent.Comp.Extracts))
            {
                QueueDel(extract);
            }

            _popup.PopupEntity(Loc.GetString("slime-rune-works"), ent);
            return;
        }

        _popup.PopupEntity(Loc.GetString("slime-rune-needs-extracts", ("amount", ent.Comp.Extracts)), ent, args.User);
    }
}
