namespace Content.Shared._Polonium.Genetics.Infusion;

/// <summary>
/// The mob takes less damage from attacks that come from behind.
/// </summary>
[RegisterComponent, Access(typeof(BackArmorSystem))]
public sealed partial class BackArmorComponent : Component
{
    [DataField]
    public float Coefficient = 0.6f;
}
