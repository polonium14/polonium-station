using Content.Shared.Alert;
using Robust.Shared.Prototypes;

namespace Content.Client._Polonium.Alerts;

/// <summary>
/// Raised when the tooltip of an alert is built, so that a system can add live numbers to it.
/// </summary>
[ByRefEvent]
public record struct AlertTooltipEvent(ProtoId<AlertPrototype> Alert, string Description);
