using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Sprite;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class ScaleMutationSystem : EntitySystem
{
    [Dependency] private SharedScaleVisualsSystem _scale = default!;

    [SubscribeLocalEvent]
    private void OnAdded(Entity<ScaleMutationComponent> ent, ref MutationAddedEvent args)
    {
        _scale.SetSpriteScale(args.Target, _scale.GetSpriteScale(args.Target) * ent.Comp.Scale);
    }

    [SubscribeLocalEvent]
    private void OnRemoved(Entity<ScaleMutationComponent> ent, ref MutationRemovedEvent args)
    {
        _scale.SetSpriteScale(args.Target, _scale.GetSpriteScale(args.Target) / ent.Comp.Scale);
    }
}
