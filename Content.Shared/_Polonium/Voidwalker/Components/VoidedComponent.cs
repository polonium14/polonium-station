using Content.Shared.Damage;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.Voidwalker.Components;

/// <summary>
/// Somebody the void has touched. Those who came back from it can't fight or enter space and cough up nebulae.
/// Those who looked into a cosmic skull are stable: they keep only the good sides.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true), AutoGenerateComponentPause]
public sealed partial class VoidedComponent : Component
{
    [DataField, AutoNetworkedField]
    public Color SkinColor = Color.White;

    [DataField, AutoNetworkedField]
    public bool Stable;

    /// <summary>
    /// The colours the skin can take. Half of the time it stays white.
    /// </summary>
    [DataField]
    public List<Color> SkinColors = new()
    {
        Color.FromHex("#00ccff"),
        Color.FromHex("#b12bff"),
        Color.FromHex("#ff7f3a"),
        Color.FromHex("#ff1c55"),
        Color.FromHex("#ff7597"),
        Color.FromHex("#28ff94"),
        Color.FromHex("#0fcfff"),
        Color.FromHex("#ff8b4c"),
        Color.FromHex("#ffc425"),
        Color.FromHex("#2dff96"),
        Color.FromHex("#1770ff"),
        Color.FromHex("#ff3f31"),
        Color.FromHex("#ffba3b"),
    };

    /// <summary>
    /// The person was a pacifist before the void took them, so a cure must not change it.
    /// </summary>
    [DataField]
    public bool WasPacified;

    /// <summary>
    /// How the void changes the damage a kidnapped person takes.
    /// </summary>
    [DataField]
    public DamageModifierSet DamageModifiers = new()
    {
        Coefficients =
        {
            { "Blunt", 1.1f },
            { "Slash", 1.1f },
            { "Piercing", 1.1f },
        },
    };

    #region Nebula

    [DataField]
    public EntProtoId Nebula = "PoloniumNebulaVomit";

    [DataField]
    public float NebulaChance = 0.02f;

    [DataField]
    public TimeSpan NebulaInterval = TimeSpan.FromSeconds(2);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextNebula;

    [DataField]
    public TimeSpan NebulaParalyzeTime = TimeSpan.FromSeconds(1.5);

    [DataField]
    public TimeSpan NebulaKnockdownTime = TimeSpan.FromSeconds(9);

    [DataField]
    public SoundSpecifier NebulaSound = new SoundCollectionSpecifier("Vomit");

    #endregion

    #region Space

    [DataField]
    public TimeSpan SpaceCheckInterval = TimeSpan.FromSeconds(0.25);

    [ViewVariables, AutoPausedField]
    public TimeSpan NextSpaceCheck;

    /// <summary>
    /// The last tile the person stood on that was not space.
    /// </summary>
    [ViewVariables]
    public EntityCoordinates? SafeSpot;

    #endregion

    /// <summary>
    /// How long a stable person needs to squeeze through glass.
    /// </summary>
    [DataField]
    public TimeSpan SqueezeTime = TimeSpan.FromSeconds(2);

    /// <summary>
    /// How long the glass they went through stays soft.
    /// </summary>
    [DataField]
    public TimeSpan SoftGlassTime = TimeSpan.FromSeconds(5);
}

/// <summary>
/// Surgery step that cuts the void out of the patient's head.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class VoidRemovalStepComponent : Component;
