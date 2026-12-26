using Content.Shared._Polonium.Voidwalker.Components;
using Content.Shared.Humanoid;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Prototypes;

namespace Content.Client._Polonium.Voidwalker;

/// <summary>
/// Shows stars instead of the skin of people the void has touched.
/// </summary>
public sealed partial class VoidedVisualsSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprite = default!;

    private static readonly ProtoId<ShaderPrototype> SkinShader = "PoloniumVoidedSkin";

    private static readonly HumanoidVisualLayers[] SkinLayers =
    {
        HumanoidVisualLayers.Chest,
        HumanoidVisualLayers.Head,
        HumanoidVisualLayers.RArm,
        HumanoidVisualLayers.LArm,
        HumanoidVisualLayers.RHand,
        HumanoidVisualLayers.LHand,
        HumanoidVisualLayers.RLeg,
        HumanoidVisualLayers.LLeg,
        HumanoidVisualLayers.RFoot,
        HumanoidVisualLayers.LFoot,
    };

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<VoidedComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<VoidedComponent, AfterAutoHandleStateEvent>(OnState);
        SubscribeLocalEvent<VoidedComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnStartup(Entity<VoidedComponent> ent, ref ComponentStartup args)
    {
        Apply(ent);
    }

    private void OnState(Entity<VoidedComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        Apply(ent);
    }

    private void OnShutdown(Entity<VoidedComponent> ent, ref ComponentShutdown args)
    {
        if (!TerminatingOrDeleted(ent))
            SetShader(ent, null);
    }

    private void Apply(Entity<VoidedComponent> ent)
    {
        var shader = ProtoMan.Index(SkinShader).InstanceUnique();
        shader.SetParameter("tint", ent.Comp.SkinColor);
        SetShader(ent, shader);
    }

    private void SetShader(EntityUid uid, ShaderInstance? shader)
    {
        if (!TryComp<SpriteComponent>(uid, out var sprite))
            return;

        foreach (var layer in SkinLayers)
        {
            if (_sprite.LayerMapTryGet((uid, sprite), layer, out var index, false))
                sprite.LayerSetShader(index, shader);
        }
    }
}
