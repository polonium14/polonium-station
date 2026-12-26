using Content.Server.Electrocution;
using Content.Shared._Polonium.PulseDemon;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Components;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Physics.Events;

namespace Content.Server._Polonium.PulseDemon;

/// <summary>
/// Shocking everyone who touches a demon that isn't hidden.
/// </summary>
public sealed partial class PulseDemonSystem
{
    [Dependency] private ElectrocutionSystem _electrocution = default!;

    private void InitializeShocks()
    {
        SubscribeLocalEvent<PulseDemonComponent, StartCollideEvent>(OnCollide);
        SubscribeLocalEvent<PulseDemonComponent, InteractHandEvent>(OnTouched);
        SubscribeLocalEvent<PulseDemonComponent, AttackedEvent>(OnAttacked);
    }

    private void OnCollide(Entity<PulseDemonComponent> ent, ref StartCollideEvent args)
    {
        if (args.OurFixtureId == ent.Comp.ShockFixture)
            Shock(ent, args.OtherEntity);
    }

    private void OnTouched(Entity<PulseDemonComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = Shock(ent, args.User);
    }

    private void OnAttacked(Entity<PulseDemonComponent> ent, ref AttackedEvent args)
    {
        Shock(ent, args.User);

        // It drinks from whatever it was hit with.
        if (args.Used != args.User && _batteryQuery.TryComp(args.Used, out var battery))
        {
            var amount = Math.Min(_battery.GetCharge((args.Used, battery)), GetMaxCharge(ent) - ent.Comp.Charge);
            if (amount <= 0f)
                return;

            _battery.UseCharge((args.Used, battery), amount);
            ChangeCharge(ent, amount);
        }
    }

    private bool Shock(Entity<PulseDemonComponent> ent, EntityUid target)
    {
        if (ent.Comp.Hidden
            || target == ent.Owner
            || ent.Comp.NextShock > _timing.CurTime
            || !_mobState.IsAlive(ent)
            || !HasComp<MobStateComponent>(target)
            || _mobState.IsDead(target))
            return false;

        ent.Comp.NextShock = _timing.CurTime + ent.Comp.ShockCooldown;
        if (_electrocution.TryDoElectrocution(target, ent, ent.Comp.ShockDamage, ent.Comp.ShockTime, true))
            return true;

        if (!ent.Comp.StrongShocks || ent.Comp.Charge < ent.Comp.StrongShockCost)
            return false;

        if (!_electrocution.TryDoElectrocution(target, ent, ent.Comp.ShockDamage, ent.Comp.ShockTime, true, ignoreInsulation: true))
            return false;

        ChangeCharge(ent, -ent.Comp.StrongShockCost);
        return true;
    }
}
