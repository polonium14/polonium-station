using Content.Server.Chat.Systems;
using Content.Server._Polonium.Genetics.Mutations;
using Content.Shared.Chat;
using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Random.Helpers;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class SpeechSymptomSystem : EntitySystem
{
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private IRobustRandom _random = default!;

    [SubscribeLocalEvent]
    private void OnSymptom(Entity<SpeechSymptomComponent> ent, ref MutationSymptomEvent args)
    {
        var line = _random.Pick(ProtoMan.Index(ent.Comp.Lines));
        if (_random.Prob(ent.Comp.RadioChance))
            line = SharedChatSystem.RadioCommonPrefix + line;

        _chat.TrySendInGameICMessage(args.Target, line, InGameICChatType.Speak, ChatTransmitRange.Normal);
    }
}
