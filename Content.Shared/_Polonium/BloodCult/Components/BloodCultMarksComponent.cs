// SPDX-License-Identifier: AGPL-3.0-or-later
using Content.Shared.Humanoid.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared._Polonium.BloodCult.Components;

/// <summary>
/// Visible signs of the cult's power on a cultist. Everybody can see them.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class BloodCultMarksComponent : Component
{
    /// <summary>
    /// Whether the eyes glow red.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool Eyes;

    /// <summary>
    /// Whether a halo hangs over the head.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool Halo;

    /// <summary>
    /// Sprite with the glowing eyes, one state per species.
    /// </summary>
    [DataField]
    public ResPath EyesSprite = new("_Polonium/BloodCult/Effects/culteyes.rsi");

    /// <summary>
    /// State of <see cref="EyesSprite"/> for species whose eyes are not where humans have them.
    /// </summary>
    [DataField]
    public Dictionary<ProtoId<SpeciesPrototype>, string> EyesStates = new()
    {
        { "Arachnid", "arachnid" },
        { "Diona", "diona" },
        { "Gingerbread", "gingerbread" },
        { "Moth", "moth" },
        { "Reptilian", "reptillian" },
        { "Skeleton", "skeleton" },
        { "SlimePerson", "slime" },
        { "Thaven", "thaven" },
        { "Vox", "vox" },
    };

    /// <summary>
    /// Sprite with the halos, each cultist gets one of its states.
    /// </summary>
    [DataField]
    public ResPath HaloSprite = new("_Polonium/BloodCult/Effects/pentagram.rsi");
}
