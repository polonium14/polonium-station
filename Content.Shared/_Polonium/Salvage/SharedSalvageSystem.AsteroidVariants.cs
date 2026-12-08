// ReSharper disable CheckNamespace
using Content.Shared._Polonium.Salvage.Magnet;
using Content.Shared.Procedural;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Shared.Salvage;

public abstract partial class SharedSalvageSystem
{
    private readonly List<MagnetAsteroidVariantPrototype> _asteroidVariants = new();

    private MagnetAsteroidVariantPrototype PickAsteroidVariant(IRobustRandom rand, ProtoId<DungeonConfigPrototype> configId)
    {
        _asteroidVariants.Clear();
        foreach (var variant in ProtoMan.EnumeratePrototypes<MagnetAsteroidVariantPrototype>())
        {
            if (variant.Configs.Count == 0 || variant.Configs.Contains(configId))
                _asteroidVariants.Add(variant);
        }

        // The client rebuilds offerings from the seed, so both sides must walk the variants in the same order.
        _asteroidVariants.Sort((x, y) => string.Compare(x.ID, y.ID, StringComparison.Ordinal));

        var total = 0f;
        foreach (var variant in _asteroidVariants)
        {
            total += variant.Weight;
        }

        var roll = rand.NextFloat(total);
        foreach (var variant in _asteroidVariants)
        {
            roll -= variant.Weight;

            if (roll < 0f)
                return variant;
        }

        return _asteroidVariants[^1];
    }

    private void AddAsteroidVariantOre(
        MagnetAsteroidVariantPrototype variant,
        IRobustRandom rand,
        DungeonConfig config,
        Dictionary<string, int> layers)
    {
        foreach (var (ore, chance) in variant.ExtraOre)
        {
            if (!rand.Prob(chance))
                continue;

            config.Layers.Add(ProtoMan.Index(ore));
            layers[ore] = layers.GetValueOrDefault(ore) + 1;
        }
    }
}
