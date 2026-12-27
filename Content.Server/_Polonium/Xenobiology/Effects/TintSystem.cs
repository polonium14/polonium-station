using Content.Server._Polonium.Xenobiology.Crossbreeds;
using Content.Shared._Polonium.Xenobiology.Effects;
using Content.Shared.EntityEffects;
using Robust.Shared.Random;
using Vector4 = System.Numerics.Vector4;

namespace Content.Server._Polonium.Xenobiology.Effects;

public sealed partial class TintSystem : EntityEffectSystem<MetaDataComponent, Tint>
{
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SlimePaintSystem _paint = default!;

    protected override void Effect(Entity<MetaDataComponent> entity, ref EntityEffectEvent<Tint> args)
    {
        var color = args.Effect.Color ?? Color.FromHsv(new Vector4(_random.NextFloat(), 0.7f, 1f, 1f));
        _paint.Paint(entity, color, args.Effect.Duration);
    }
}
