namespace Content.Shared._Polonium.PdaApps;

/// <summary>
/// Handles PDA app servers. The logic is only on the server, this lets the shared components limit who can change them.
/// </summary>
public abstract partial class SharedPdaAppServerSystem : EntitySystem;
