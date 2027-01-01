using Content.Shared._Polonium.PulseDemon;
using Content.Shared.Mobs;

namespace Content.Server._Polonium.PulseDemon;

/// <summary>
/// What the demon buys in its store, apart from new abilities. Prices and limits are in the listings.
/// </summary>
public sealed partial class PulseDemonSystem
{
    private void InitializeUpgrades()
    {
        SubscribeLocalEvent<PulseDemonComponent, PulseDemonBodyUpgradeEvent>(OnBodyUpgrade);
        SubscribeLocalEvent<PulseDemonComponent, PulseDemonAbilityUpgradeEvent>(OnAbilityUpgrade);
    }

    private void OnBodyUpgrade(Entity<PulseDemonComponent> ent, ref PulseDemonBodyUpgradeEvent args)
    {
        var demon = ent.Comp;
        switch (args.Upgrade)
        {
            case PulseDemonUpgrade.HijackSpeed:
                var time = demon.HijackTime - TimeSpan.FromSeconds(args.Amount);
                demon.HijackTime = time > demon.MinHijackTime ? time : demon.MinHijackTime;
                break;
            case PulseDemonUpgrade.Drain:
                demon.DrainPerCycle += args.Amount;
                break;
            case PulseDemonUpgrade.MaxHealth:
                _threshold.SetMobStateThreshold(ent, GetMaxHealth(ent) * args.Amount, MobState.Dead);
                break;
            case PulseDemonUpgrade.Regeneration:
                demon.HealthRegen += args.Amount;
                break;
            case PulseDemonUpgrade.Endurance:
                demon.HealthLoss = Math.Max(0f, demon.HealthLoss - args.Amount);
                break;
            case PulseDemonUpgrade.CableCharge:
                demon.CableChargePerCycle += args.Amount;
                // This energy isn't free, the network has to give it.
                if (_consumerQuery.TryComp(ent, out var consumer))
                    consumer.DrawRate += args.Amount / (float) demon.CycleTime.TotalSeconds;
                break;
            case PulseDemonUpgrade.Capacity:
                demon.BaseMaxCharge += args.Amount;
                break;
            case PulseDemonUpgrade.OffCableSpeed:
                demon.OffCableSpeed += args.Amount;
                break;
        }

        Dirty(ent);
    }

    private void OnAbilityUpgrade(Entity<PulseDemonComponent> ent, ref PulseDemonAbilityUpgradeEvent args)
    {
        foreach (var action in _actions.GetActions(ent))
        {
            if (Prototype(action)?.ID != args.Action.Id || !TryComp<PulseDemonActionComponent>(action, out var ability))
                continue;

            ability.Level++;
            Dirty(action, ability);
            _actions.SetUseDelay(action.AsNullable(), action.Comp.UseDelay / args.CooldownDivisor);
            return;
        }
    }
}
