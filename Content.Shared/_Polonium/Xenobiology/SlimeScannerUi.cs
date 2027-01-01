using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Xenobiology;

[Serializable, NetSerializable]
public enum SlimeScannerUiKey : byte
{
    Key,
}

/// <summary>
/// What the scanner read off a slime.
/// </summary>
[Serializable, NetSerializable]
public sealed class SlimeScannerSlimeState(
    string name,
    ProtoId<SlimeBreedPrototype> breed,
    XenoSlimeStage stage,
    int hunger,
    int hungerGoal,
    float mutationChance,
    int extracts,
    ProtoId<SlimeBreedPrototype>? specialMutation,
    int population,
    int maxPopulation) : BoundUserInterfaceState
{
    public readonly string Name = name;
    public readonly ProtoId<SlimeBreedPrototype> Breed = breed;
    public readonly XenoSlimeStage Stage = stage;
    public readonly int Hunger = hunger;
    public readonly int HungerGoal = hungerGoal;
    public readonly float MutationChance = mutationChance;
    public readonly int Extracts = extracts;
    public readonly ProtoId<SlimeBreedPrototype>? SpecialMutation = specialMutation;
    public readonly int Population = population;
    public readonly int MaxPopulation = maxPopulation;
}

/// <summary>
/// What the scanner read off an extract.
/// </summary>
[Serializable, NetSerializable]
public sealed class SlimeScannerExtractState(
    string name,
    int uses,
    List<ProtoId<SlimeReactionPrototype>> reactions) : BoundUserInterfaceState
{
    public readonly string Name = name;
    public readonly int Uses = uses;
    public readonly List<ProtoId<SlimeReactionPrototype>> Reactions = reactions;
}
