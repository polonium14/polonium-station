// Ported from Goob Station (https://github.com/Goob-Station/Goob-Station), reworked for Polonium.
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Damage;
using Robust.Shared.GameStates;

namespace Content.Shared._Polonium.Grab;

/// <summary>
/// Lets a puller tighten the hold on the pulled mob in combat mode, up to choking and throwing it.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(GrabSystem), Other = AccessPermissions.Read)]
public sealed partial class GrabIntentComponent : Component
{
    /// <summary>
    /// How firmly the pulled mob is held right now.
    /// </summary>
    [DataField, AutoNetworkedField]
    public GrabStage Stage = GrabStage.No;

    /// <summary>
    /// The time between two stages. It also delays the next unarmed attack.
    /// </summary>
    [DataField]
    public TimeSpan StageChangeCooldown = TimeSpan.FromSeconds(1);

    /// <summary>
    /// The base chance to break free from each stage.
    /// </summary>
    [DataField]
    public Dictionary<GrabStage, float> EscapeChances = new()
    {
        { GrabStage.Soft, 1f },
        { GrabStage.Hard, 0.6f },
        { GrabStage.Suffocate, 0.2f },
    };

    /// <summary>
    /// Multiplies the chance to break free when the held mob is lying down.
    /// </summary>
    [DataField]
    public float DownedEscapeMultiplier = 0.5f;

    /// <summary>
    /// The puller's speed in each stage.
    /// </summary>
    [DataField]
    public Dictionary<GrabStage, float> SpeedModifiers = new()
    {
        { GrabStage.Soft, 0.9f },
        { GrabStage.Hard, 0.7f },
        { GrabStage.Suffocate, 0.4f },
    };

    /// <summary>
    /// Stamina damage of every further squeeze while choking.
    /// </summary>
    [DataField]
    public float SuffocateStaminaDamage = 10f;

    /// <summary>
    /// Damage a thrown mob takes when it lands.
    /// </summary>
    [DataField]
    public DamageSpecifier ThrowDamage = new() { DamageDict = { { "Blunt", 10 } } };

    /// <summary>
    /// How fast a held mob is thrown.
    /// </summary>
    [DataField]
    public float ThrowSpeed = 7f;

    /// <summary>
    /// How far a held mob can be thrown.
    /// </summary>
    [DataField]
    public float ThrowDistance = 4f;
}
