using Content.Shared.Access;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.PdaApps;

/// <summary>
/// A machine that holds program cartridges and lets every PDA on its station download their programs.
/// Its access reader decides who can take cartridges out and change who can download what.
/// </summary>
[RegisterComponent, Access(typeof(SharedPdaAppServerSystem))]
public sealed partial class PdaAppServerComponent : Component
{
    public const string ContainerId = "app-cartridges";

    /// <summary>
    /// Access groups whose levels can be required to download a program.
    /// </summary>
    [DataField]
    public List<ProtoId<AccessGroupPrototype>> AccessGroups = new();

    [DataField]
    public SoundSpecifier InsertSound = new SoundPathSpecifier("/Audio/Machines/id_insert.ogg");

    [DataField]
    public SoundSpecifier EjectSound = new SoundPathSpecifier("/Audio/Machines/id_swipe.ogg");
}

[Serializable, NetSerializable]
public enum PdaAppServerUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class PdaAppServerUiState(List<PdaAppServerEntry> apps) : BoundUserInterfaceState
{
    public readonly List<PdaAppServerEntry> Apps = apps;
}

/// <summary>
/// A single cartridge in the server.
/// </summary>
/// <param name="Cartridge">The cartridge entity.</param>
/// <param name="App">Prototype of the cartridge.</param>
/// <param name="Access">Access levels that allow downloading the program, empty if everyone can.</param>
/// <param name="IsCustom">Whether the access differs from the program's default.</param>
[Serializable, NetSerializable]
public readonly record struct PdaAppServerEntry(
    NetEntity Cartridge,
    EntProtoId App,
    HashSet<ProtoId<AccessLevelPrototype>> Access,
    bool IsCustom);

/// <summary>
/// Adds or removes access levels that allow downloading a program.
/// </summary>
[Serializable, NetSerializable]
public sealed class PdaAppServerSetAccessMessage(NetEntity cartridge, List<ProtoId<AccessLevelPrototype>> levels, bool enabled)
    : BoundUserInterfaceMessage
{
    public readonly NetEntity Cartridge = cartridge;
    public readonly List<ProtoId<AccessLevelPrototype>> Levels = levels;
    public readonly bool Enabled = enabled;
}

/// <summary>
/// Brings back the default access levels of a program.
/// </summary>
[Serializable, NetSerializable]
public sealed class PdaAppServerResetAccessMessage(NetEntity cartridge) : BoundUserInterfaceMessage
{
    public readonly NetEntity Cartridge = cartridge;
}

[Serializable, NetSerializable]
public sealed class PdaAppServerEjectMessage(NetEntity cartridge) : BoundUserInterfaceMessage
{
    public readonly NetEntity Cartridge = cartridge;
}
