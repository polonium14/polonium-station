using Content.Shared.Forensics;

namespace Content.Shared._Polonium.Genetics.Abilities;

public sealed partial class FingerprintsHiddenMutationSystem : EntitySystem
{
    [SubscribeLocalEvent]
    private void OnTryAccessFingerprint(Entity<FingerprintsHiddenMutationComponent> ent, ref TryAccessFingerprintEvent args)
    {
        args.Cancel();
    }
}
