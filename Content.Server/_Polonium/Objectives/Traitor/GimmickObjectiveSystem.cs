using Content.Shared.Dataset;
using Content.Shared.Mind;
using Content.Shared.Objectives.Components;
using Content.Shared.Objectives.Systems;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Objectives.Traitor;

/// <summary>
/// Sets the objective's title to a random idea for roleplay.
/// </summary>
[RegisterComponent, Access(typeof(GimmickObjectiveSystem))]
public sealed partial class GimmickObjectiveComponent : Component
{
    /// <summary>
    /// Texts to pick from. They all get "department" and "target".
    /// </summary>
    [DataField(required: true)]
    public List<ProtoId<LocalizedDatasetPrototype>> Datasets = new();

    /// <summary>
    /// Texts that only make sense when there is someone to target.
    /// </summary>
    [DataField]
    public List<ProtoId<LocalizedDatasetPrototype>> TargetDatasets = new();

    [DataField(required: true)]
    public List<ProtoId<DepartmentPrototype>> Departments = new();
}

/// <summary>
/// Picks texts for <see cref="GimmickObjectiveComponent"/>.
/// </summary>
public sealed partial class GimmickObjectiveSystem : EntitySystem
{
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private SharedMindSystem _mind = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GimmickObjectiveComponent, ObjectiveAfterAssignEvent>(OnAfterAssign);
    }

    private void OnAfterAssign(Entity<GimmickObjectiveComponent> ent, ref ObjectiveAfterAssignEvent args)
    {
        var texts = new List<string>();
        AddTexts(texts, ent.Comp.Datasets);

        var target = _mind.PickFromPool(new AliveHumansPool(), args.MindId);
        if (target != null)
            AddTexts(texts, ent.Comp.TargetDatasets);

        var department = Loc.GetString(ProtoMan.Index(_random.Pick(ent.Comp.Departments)).Name);
        var title = Loc.GetString(_random.Pick(texts),
            ("department", department),
            ("target", target?.Comp.CharacterName ?? string.Empty));
        _metaData.SetEntityName(ent, title, args.Meta);
    }

    private void AddTexts(List<string> texts, List<ProtoId<LocalizedDatasetPrototype>> datasets)
    {
        foreach (var dataset in datasets)
        {
            texts.AddRange(ProtoMan.Index(dataset).Values);
        }
    }
}
