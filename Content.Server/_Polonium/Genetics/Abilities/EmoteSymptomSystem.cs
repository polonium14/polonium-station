using Content.Server.Chat.Systems;
using Content.Server._Polonium.Genetics.Mutations;
using Content.Shared._Polonium.Genetics.Mutations;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class EmoteSymptomSystem : EntitySystem
{
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private IRobustRandom _random = default!;

    [SubscribeLocalEvent]
    private void OnSymptom(Entity<EmoteSymptomComponent> ent, ref MutationSymptomEvent args)
    {
        _chat.TryEmoteWithChat(args.Target, _random.Pick(ent.Comp.Emotes), ignoreActionBlocker: true);
    }
}
