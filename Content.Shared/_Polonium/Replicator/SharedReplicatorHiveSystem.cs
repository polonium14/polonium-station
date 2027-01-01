using Content.Shared._Impstation.Replicator;
using Content.Shared._Polonium.Replicator.Components;
using Content.Shared.Humanoid;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Tag;
using Content.Shared.UserInterface;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Replicator;

public abstract partial class SharedReplicatorHiveSystem : EntitySystem
{
    public const int UnitsPerSheet = 100;

    public static readonly ProtoId<TagPrototype> StructureTag = "ReplicatorStructure";

    [Dependency] private MobStateSystem _mobState = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ReplicatorMachineComponent, ActivatableUIOpenAttemptEvent>(OnMachineUiOpenAttempt);
    }

    private void OnMachineUiOpenAttempt(Entity<ReplicatorMachineComponent> ent, ref ActivatableUIOpenAttemptEvent args)
    {
        if (!HasComp<ReplicatorComponent>(args.User))
            args.Cancel();
    }

    /// <summary>
    /// Whether a nest can eat this. The living, player characters and bodies that still hold a mind are spared,
    /// only dead replicators always go back into the hive.
    /// </summary>
    public bool CanDigest(EntityUid uid)
    {
        if (HasComp<HumanoidProfileComponent>(uid))
            return false;

        if (HasComp<MobStateComponent>(uid) && _mobState.IsAlive(uid))
            return false;

        return HasComp<ReplicatorComponent>(uid)
            || !TryComp<MindContainerComponent>(uid, out var mind)
            || !mind.HasMind;
    }

    public static double ToSheets(int units)
    {
        return Math.Round(units / (double) UnitsPerSheet, 2);
    }
}
