using System.Numerics;
using Robust.Shared.Audio;
using Robust.Shared.Utility;

namespace Content.Client._Polonium.Replicator.Colossus;

/// <summary>
/// Walks the legs of the colossus by the distance it really covers and plays its steps.
/// </summary>
[RegisterComponent]
public sealed partial class ReplicatorColossusGaitVisualsComponent : Component
{
    [DataField(required: true)]
    public ResPath Sprite;

    [DataField(required: true)]
    public ResPath StrafeSprite;

    [DataField(required: true)]
    public float TilesPerLoop;

    [DataField]
    public int StepsPerLoop = 2;

    [DataField]
    public SoundSpecifier? StepSound;

    [ViewVariables]
    public Vector2 LastPosition;

    [ViewVariables]
    public Vector2 Velocity;

    [ViewVariables]
    public float Phase;

    [ViewVariables]
    public TimeSpan LastMoved;

    [ViewVariables]
    public bool Tracking;

    [ViewVariables]
    public bool StrafeSpriteActive;
}
