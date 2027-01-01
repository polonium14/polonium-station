using Content.Shared.Access;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.PdaApps;

/// <summary>
/// A cartridge whose program takes up PDA memory and can be offered by a PDA app server.
/// Programs without this component take no memory and can't be put into the server.
/// </summary>
[RegisterComponent, Access(typeof(SharedPdaAppServerSystem))]
public sealed partial class PdaAppComponent : Component
{
    /// <summary>
    /// How much memory the installed program takes, in MB.
    /// </summary>
    [DataField(required: true)]
    public int Size;

    /// <summary>
    /// Access levels that allow downloading the program unless the server says otherwise. Any one of them is enough,
    /// and an empty set lets everyone download it.
    /// </summary>
    [DataField]
    public HashSet<ProtoId<AccessLevelPrototype>> DefaultAccess = new();

    /// <summary>
    /// Access levels set in the app server's UI, or null if the default ones apply. Only used while the cartridge is in a server.
    /// </summary>
    [DataField]
    public HashSet<ProtoId<AccessLevelPrototype>>? CustomAccess;

    /// <summary>
    /// Access levels that currently allow downloading the program.
    /// </summary>
    [ViewVariables]
    public HashSet<ProtoId<AccessLevelPrototype>> Access => CustomAccess ?? DefaultAccess;
}
