using Content.Server._Polonium.GameTicking;
using Robust.Shared.Prototypes;

namespace Content.Server.StationEvents;

public sealed partial class EventManagerSystem
{
    /// <summary>
    /// Whether the feature a game rule belongs to is switched on. Rules without a switch always are.
    /// </summary>
    public bool IsFeatureOn(EntityPrototype rule)
    {
        return !rule.TryComp<GameRuleFeatureSwitchComponent>(out var feature, EntityManager.ComponentFactory)
               || _configurationManager.GetCVar<bool>(feature.CVar);
    }
}
