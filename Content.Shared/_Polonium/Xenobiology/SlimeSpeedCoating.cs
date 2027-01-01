using Content.Shared.Movement.Systems;
using Robust.Shared.GameStates;

namespace Content.Shared._Polonium.Xenobiology;

/// <summary>
/// A slime coating that makes whatever it covers move faster for good.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SlimeSpeedCoatingComponent : Component
{
    [DataField, AutoNetworkedField]
    public float Modifier = 1.15f;
}

public sealed partial class SlimeSpeedCoatingSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SlimeSpeedCoatingComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
    }

    private void OnRefreshSpeed(Entity<SlimeSpeedCoatingComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        args.ModifySpeed(ent.Comp.Modifier);
    }
}
