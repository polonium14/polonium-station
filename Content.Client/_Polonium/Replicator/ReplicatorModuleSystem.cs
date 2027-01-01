using Content.Client._Impstation.Replicator;
using Content.Client._Polonium.Replicator.UI;
using Content.Client.DamageState;
using Content.Shared._Impstation.Replicator;
using Content.Shared._Polonium.Replicator;
using Content.Shared._Polonium.Replicator.Components;
using Content.Shared.Mobs;
using Robust.Client.GameObjects;
using Robust.Client.Player;

namespace Content.Client._Polonium.Replicator;

/// <summary>
/// Draws the body that a replicator has grown into.
/// </summary>
public sealed partial class ReplicatorModuleSystem : SharedReplicatorModuleSystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ReplicatorModulesComponent, AfterAutoHandleStateEvent>(OnState);
        SubscribeLocalEvent<ReplicatorModulesComponent, AppearanceChangeEvent>(OnAppearanceChange,
            after: [typeof(DamageStateVisualizerSystem), typeof(ReplicatorSystem)]);
    }

    protected override void OnStartup(Entity<ReplicatorModulesComponent> ent, ref ComponentStartup args)
    {
        base.OnStartup(ent, ref args);
        UpdateForm(ent);
    }

    private void OnState(Entity<ReplicatorModulesComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        UpdateModifiers(ent);
        UpdateForm(ent);

        if (ent.Owner == _player.LocalEntity)
            UpdateEvolutionUi(ent);
    }

    private void OnAppearanceChange(Entity<ReplicatorModulesComponent> ent, ref AppearanceChangeEvent args)
    {
        UpdateForm(ent);
    }

    private void UpdateEvolutionUi(EntityUid user)
    {
        foreach (var (uid, key) in _ui.GetActorUis(user))
        {
            if (key is ReplicatorEvolutionUiKey.Key && _ui.TryGetOpenUi<ReplicatorEvolutionBoundUserInterface>(uid, key, out var bui))
                bui.Update<ReplicatorEvolutionState>();
        }
    }

    private void UpdateForm(Entity<ReplicatorModulesComponent> ent)
    {
        if (!TryComp<SpriteComponent>(ent, out var spriteComp))
            return;

        var sprite = new Entity<SpriteComponent?>(ent, spriteComp);
        var dead = _appearance.TryGetData<MobState>(ent, MobStateVisuals.State, out var state) && state == MobState.Dead;
        var hasThrust = _sprite.LayerMapTryGet(sprite, ReplicatorVisuals.Thrust, out var thrust, false);

        if (hasThrust)
            _sprite.LayerSetVisible(sprite, thrust, !dead);

        if (!TryGetForm(ent.AsNullable(), out var prototype, out var form))
            return;

        if (TryComp<DamageStateVisualsComponent>(ent, out var damageState))
        {
            SetState(damageState, MobState.Alive, form.State);
            SetState(damageState, MobState.Dead, form.DeadState);
        }

        if (_sprite.LayerMapTryGet(sprite, DamageStateVisualLayers.Base, out var body, false))
            _sprite.LayerSetRsi(sprite, body, prototype.Sprite, dead ? form.DeadState : form.State);

        if (hasThrust)
            _sprite.LayerSetRsi(sprite, thrust, prototype.Sprite, form.ThrustState);

        if (!_sprite.LayerMapTryGet(sprite, ReplicatorVisuals.Combat, out var combat, false))
            return;

        _sprite.LayerSetRsi(sprite, combat, prototype.Sprite, form.CombatState);

        if (dead)
            _sprite.LayerSetVisible(sprite, combat, false);
    }

    private static void SetState(DamageStateVisualsComponent component, MobState state, string value)
    {
        if (!component.States.TryGetValue(state, out var layers))
            component.States[state] = layers = new Dictionary<DamageStateVisualLayers, string>();

        layers[DamageStateVisualLayers.Base] = value;
    }
}
