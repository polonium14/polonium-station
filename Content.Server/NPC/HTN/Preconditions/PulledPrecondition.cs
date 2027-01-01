using Content.Shared._Polonium.Grab;
using Content.Shared.Movement.Pulling.Systems;

namespace Content.Server.NPC.HTN.Preconditions;

/// <summary>
/// Checks if the owner is being pulled or not.
/// </summary>
public sealed partial class PulledPrecondition : HTNPrecondition
{
    [Dependency] private PullingSystem _pulling = default!;
    [Dependency] private GrabSystem _grab = default!; // Polonium

    [ViewVariables(VVAccess.ReadWrite)] [DataField("isPulled")]
    public bool IsPulled = true;

    public override bool IsMet(NPCBlackboard blackboard)
    {
        var owner = blackboard.GetValue<EntityUid>(NPCBlackboard.Owner);

        // Polonium: after a failed escape from a grab the mob fights until it can try again
        return IsPulled && _pulling.IsPulled(owner) && _grab.CanTryEscape(owner) ||
               !IsPulled && !_pulling.IsPulled(owner);
    }
}
