namespace Content.Server._Polonium.Body;

/// <summary>
/// The organs this body was born with never get a sale price, even after a player has been in it.
/// For bodies a ghost can take over that would otherwise print money, like patient intake patients.
/// </summary>
[RegisterComponent]
public sealed partial class UnpricedOrgansComponent : Component;
