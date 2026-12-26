// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Numerics;
using Content.Shared._Polonium.BloodCult.Components;
using Content.Shared.Humanoid;
using Robust.Client.GameObjects;
using Robust.Shared.Utility;

namespace Content.Client._Polonium.BloodCult;

/// <summary>
/// Draws glowing eyes and halos of cultists.
/// </summary>
public sealed partial class BloodCultMarksSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprite = default!;

    private const string DefaultEyes = "human";
    private const string UnshadedShader = "unshaded";
    private static readonly string[] HaloStates = ["halo1", "halo2", "halo3", "halo4", "halo5", "halo6"];
    private static readonly Vector2 HaloOffset = new(0f, 0.8125f);

    [SubscribeLocalEvent]
    private void OnStartup(Entity<BloodCultMarksComponent> ent, ref ComponentStartup args)
    {
        UpdateMarks(ent);
    }

    [SubscribeLocalEvent]
    private void OnState(Entity<BloodCultMarksComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        UpdateMarks(ent);
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<BloodCultMarksComponent> ent, ref ComponentShutdown args)
    {
        _sprite.RemoveLayer(ent.Owner, MarkLayers.Eyes, false);
        _sprite.RemoveLayer(ent.Owner, MarkLayers.Halo, false);
    }

    private void UpdateMarks(Entity<BloodCultMarksComponent> ent)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        var eyes = DefaultEyes;
        if (TryComp<HumanoidProfileComponent>(ent, out var humanoid) && ent.Comp.EyesStates.TryGetValue(humanoid.Species, out var state))
            eyes = state;

        SetLayer((ent, sprite), MarkLayers.Eyes, ent.Comp.Eyes, new SpriteSpecifier.Rsi(ent.Comp.EyesSprite, eyes), Vector2.Zero);
        // Everybody keeps the same halo for the whole round
        var halo = HaloStates[GetNetEntity(ent).Id % HaloStates.Length];
        SetLayer((ent, sprite), MarkLayers.Halo, ent.Comp.Halo, new SpriteSpecifier.Rsi(ent.Comp.HaloSprite, halo), HaloOffset);
    }

    private void SetLayer(Entity<SpriteComponent?> ent, MarkLayers key, bool visible, SpriteSpecifier sprite, Vector2 offset)
    {
        if (!visible)
        {
            _sprite.RemoveLayer(ent, key, false);
            return;
        }

        var index = _sprite.LayerMapReserve(ent, key);
        _sprite.LayerSetSprite(ent, index, sprite);
        _sprite.LayerSetOffset(ent, index, offset);
        ent.Comp!.LayerSetShader(index, UnshadedShader);
    }

    private enum MarkLayers : byte
    {
        Eyes,
        Halo,
    }
}
