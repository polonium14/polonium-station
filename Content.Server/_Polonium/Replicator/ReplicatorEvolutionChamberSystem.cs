using Content.Shared._Polonium.Replicator;
using Content.Shared._Polonium.Replicator.Components;
using Content.Shared.DoAfter;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.UserInterface;
using Robust.Shared.Audio.Systems;

namespace Content.Server._Polonium.Replicator;

/// <summary>
/// Lets replicators pay for classes and module stages in the evolution chamber.
/// </summary>
public sealed partial class ReplicatorEvolutionChamberSystem : EntitySystem
{
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private ReplicatorHiveSystem _hive = default!;
    [Dependency] private ReplicatorModuleSystem _modules = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ReplicatorEvolutionChamberComponent, ActivatableUIOpenAttemptEvent>(OnUiOpenAttempt);
        SubscribeLocalEvent<ReplicatorEvolutionChamberComponent, BeforeActivatableUIOpenEvent>(OnBeforeUiOpen);
        SubscribeLocalEvent<ReplicatorEvolutionChamberComponent, ReplicatorEvolutionSpecializeMessage>(OnSpecializeMessage);
        SubscribeLocalEvent<ReplicatorEvolutionChamberComponent, ReplicatorSpecializeDoAfterEvent>(OnSpecializeDoAfter);
        SubscribeLocalEvent<ReplicatorEvolutionChamberComponent, ReplicatorEvolutionGrowMessage>(OnGrowMessage);
        SubscribeLocalEvent<ReplicatorEvolutionChamberComponent, ReplicatorModuleInstallDoAfterEvent>(OnInstallDoAfter);
    }

    private void OnUiOpenAttempt(Entity<ReplicatorEvolutionChamberComponent> ent, ref ActivatableUIOpenAttemptEvent args)
    {
        if (!HasComp<ReplicatorModulesComponent>(args.User))
            args.Cancel();
    }

    private void OnBeforeUiOpen(Entity<ReplicatorEvolutionChamberComponent> ent, ref BeforeActivatableUIOpenEvent args)
    {
        UpdateUi(ent, args.User);
    }

    private void OnSpecializeMessage(Entity<ReplicatorEvolutionChamberComponent> ent, ref ReplicatorEvolutionSpecializeMessage args)
    {
        if (string.IsNullOrEmpty(args.Class.Id)
            || !TryComp<ReplicatorModulesComponent>(args.Actor, out var modules)
            || !ProtoMan.TryIndex(args.Class, out var prototype))
            return;

        if (CanSpecialize((args.Actor, modules), prototype))
            StartInstall(ent, args.Actor, new ReplicatorSpecializeDoAfterEvent(prototype.ID));
    }

    private void OnSpecializeDoAfter(Entity<ReplicatorEvolutionChamberComponent> ent, ref ReplicatorSpecializeDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || !TryComp<ReplicatorModulesComponent>(args.User, out var modules))
            return;

        args.Handled = true;

        var user = new Entity<ReplicatorModulesComponent>(args.User, modules);
        var prototype = ProtoMan.Index(args.Class);
        if (!CanSpecialize(user, prototype) || !_hive.TryGetHive(args.User, out var hive) || !_hive.TrySpend(hive, prototype.Cost))
            return;

        _modules.Specialize(user, prototype);
        FinishInstall(ent, args.User, Loc.GetString("replicator-class-installed", ("class", Loc.GetString(prototype.Name))));
    }

    private void OnGrowMessage(Entity<ReplicatorEvolutionChamberComponent> ent, ref ReplicatorEvolutionGrowMessage args)
    {
        if (string.IsNullOrEmpty(args.Module.Id)
            || !TryComp<ReplicatorModulesComponent>(args.Actor, out var modules)
            || !ProtoMan.TryIndex(args.Module, out var module))
            return;

        if (CanGrow((args.Actor, modules), module))
            StartInstall(ent, args.Actor, new ReplicatorModuleInstallDoAfterEvent(module.ID));
    }

    private void OnInstallDoAfter(Entity<ReplicatorEvolutionChamberComponent> ent, ref ReplicatorModuleInstallDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || !TryComp<ReplicatorModulesComponent>(args.User, out var modules))
            return;

        args.Handled = true;

        var user = new Entity<ReplicatorModulesComponent>(args.User, modules);
        var module = ProtoMan.Index(args.Module);
        if (!CanGrow(user, module) || !_hive.TryGetHive(args.User, out var hive))
            return;

        var stage = _modules.GetStage(user.AsNullable(), module.ID);
        if (!_hive.TrySpend(hive, module.Stages[stage].Cost))
            return;

        _modules.Grow(user, module);
        FinishInstall(ent, args.User, Loc.GetString("replicator-module-installed",
            ("module", Loc.GetString(module.Name)),
            ("stage", stage + 1)));
    }

    private bool CanSpecialize(Entity<ReplicatorModulesComponent> user, ReplicatorClassPrototype prototype)
    {
        var (budget, level) = GetHiveState(user);
        return CheckBlocker(user, _modules.GetClassBlocker(user, prototype, budget, level));
    }

    private bool CanGrow(Entity<ReplicatorModulesComponent> user, ReplicatorModulePrototype module)
    {
        var (budget, level) = GetHiveState(user);
        return CheckBlocker(user, _modules.GetGrowBlocker(user, module, budget, level));
    }

    private bool CheckBlocker(EntityUid user, string? blocker)
    {
        if (blocker == null)
            return true;

        _popup.PopupEntity(blocker, user, user, PopupType.SmallCaution);
        return false;
    }

    private void StartInstall(Entity<ReplicatorEvolutionChamberComponent> ent, EntityUid user, DoAfterEvent ev)
    {
        if (!_mobState.IsAlive(user))
            return;

        var doAfter = new DoAfterArgs(EntityManager, user, ent.Comp.InstallTime, ev, ent, target: ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = false,
        };

        if (_doAfter.TryStartDoAfter(doAfter))
            _popup.PopupEntity(Loc.GetString("replicator-module-started"), user, user);
    }

    private void FinishInstall(Entity<ReplicatorEvolutionChamberComponent> ent, EntityUid user, string message)
    {
        _audio.PlayPvs(ent.Comp.InstallSound, ent);
        _popup.PopupEntity(message, user, user, PopupType.Medium);
        UpdateUi(ent, user);
    }

    private void UpdateUi(EntityUid chamber, EntityUid user)
    {
        var (budget, level) = GetHiveState(user);
        _ui.SetUiState(chamber, ReplicatorEvolutionUiKey.Key, new ReplicatorEvolutionState(budget, level));
    }

    private (int Budget, int NestLevel) GetHiveState(EntityUid user)
    {
        return _hive.TryGetHive(user, out var hive) ? (_hive.GetBudget(hive), hive.Comp2.CurrentLevel) : default;
    }
}
