namespace Content.Shared._Polonium.WalkAnimation;

/// <summary>
/// Makes the arms and legs of a mob swing while it walks. Purely visual, the client does all the work.
/// The fields fit the animation to the body of the species.
/// </summary>
[RegisterComponent]
public sealed partial class WalkAnimationComponent : Component
{
    /// <summary>
    /// First row of the legs, counted from the top of the 32x32 sprite. Clothes covering the whole body are split there.
    /// </summary>
    [DataField]
    public int LegTop = 23;

    /// <summary>
    /// Off for bodies whose legs are not two separate columns, such as a snail foot.
    /// </summary>
    [DataField]
    public bool Legs = true;

    [DataField]
    public bool Arms = true;

    /// <summary>
    /// Whether the whole body rises a little on every step, for bodies without limbs to swing.
    /// </summary>
    [DataField]
    public bool Bob;
}
