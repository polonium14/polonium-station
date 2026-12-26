using Content.Server._Polonium.Body;
using Content.Shared._Polonium.Horror;
using Content.Shared._Polonium.Horror.Components;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Medical;
using Content.Shared.Popups;
using Robust.Shared.Player;

namespace Content.Server._Polonium.Horror;

public sealed partial class EldritchHorrorSystem
{
    [Dependency] private HorrorWeaknessSystem _weakness = default!;
    [Dependency] private OrganHealingSystem _organs = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private VomitSystem _vomit = default!;

    private void InitializeEggs()
    {
        SubscribeLocalEvent<EldritchHorrorComponent, HorrorLayEggActionEvent>(OnLayEgg);
        SubscribeLocalEvent<EldritchHorrorComponent, DoAfterAttemptEvent<HorrorLayEggDoAfterEvent>>(OnLayEggAttempt);
        SubscribeLocalEvent<EldritchHorrorComponent, HorrorLayEggDoAfterEvent>(OnLayEggDoAfter);
        SubscribeLocalEvent<HorrorEggComponent, MapInitEvent>(OnEggMapInit);
    }

    private void OnLayEgg(Entity<EldritchHorrorComponent> ent, ref HorrorLayEggActionEvent args)
    {
        if (args.Handled || !CanLayEgg(ent, out var host))
            return;

        var doAfter = new DoAfterArgs(EntityManager, host, ent.Comp.LayTime, new HorrorLayEggDoAfterEvent(), ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            AttemptFrequency = AttemptFrequency.EveryTick,
        };

        if (!_doAfter.TryStartDoAfter(doAfter))
            return;

        args.Handled = true;
        _popup.PopupEntity(Loc.GetString("horror-egg-start", ("target", Identified(host))), host, Filter.PvsExcept(host), true, PopupType.MediumCaution);
        Tell(ent, "horror-egg-start-self");
    }

    private bool CanLayEgg(Entity<EldritchHorrorComponent> ent, out EntityUid host)
    {
        host = ent.Comp.Host ?? default;
        if (!ent.Comp.Controlling || !host.IsValid() || !CanAct(ent, host))
            return false;

        if (HasComp<HorrorSpentHostComponent>(host))
        {
            Warn(ent, "horror-egg-spent");
            return false;
        }

        if (CountHorrors() + Count<HorrorEggComponent>() >= ent.Comp.BroodLimit)
        {
            Warn(ent, "horror-egg-limit");
            return false;
        }

        if (ent.Comp.Chemicals >= ent.Comp.EggCost)
            return true;

        Warn(ent, "horror-not-enough-chemicals", ("amount", ent.Comp.EggCost));
        return false;
    }

    private void OnLayEggAttempt(Entity<EldritchHorrorComponent> ent, ref DoAfterAttemptEvent<HorrorLayEggDoAfterEvent> args)
    {
        if (!ent.Comp.Controlling)
            args.Cancel();
    }

    private void OnLayEggDoAfter(Entity<EldritchHorrorComponent> ent, ref HorrorLayEggDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || !CanLayEgg(ent, out _))
            return;

        args.Handled = true;
        LayEgg(ent);
    }

    public void LayEgg(Entity<EldritchHorrorComponent> ent)
    {
        if (ent.Comp.Host is not { } host)
            return;

        AddChemicals(ent, -ent.Comp.EggCost);
        _weakness.Exhaust(host, ent.Comp.EggWeakness);
        _vomit.Vomit(host, force: true);
        var egg = SpawnAtPosition(ent.Comp.EggPrototype, Transform(host).Coordinates);
        Toss(egg, _transform.GetWorldRotation(host));

        foreach (var brain in _organs.GetLivingOrgans(host, [Brain], []))
        {
            _organs.DamageOrgan(brain, brain.Comp.IntegrityCap * ent.Comp.EggBrainDamage);
        }

        _popup.PopupEntity(Loc.GetString("horror-egg-done", ("target", Identified(host)), ("egg", egg)), host, PopupType.LargeCaution);
        _adminLog.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(ent):horror} laid {ToPrettyString(egg):egg} through {ToPrettyString(host):host}");
    }

    public int CountHorrors()
    {
        var count = 0;
        var query = EntityQueryEnumerator<EldritchHorrorComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            if (!_mobState.IsDead(uid))
                count++;
        }

        return count;
    }

    public int CountRipeEggs()
    {
        var count = 0;
        var query = EntityQueryEnumerator<HorrorEggComponent>();
        while (query.MoveNext(out _, out var egg))
        {
            if (egg.RipensAt == null)
                count++;
        }

        return count;
    }

    private void OnEggMapInit(Entity<HorrorEggComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.RipensAt = _timing.CurTime + ent.Comp.RipenTime;
    }

    private void UpdateEggs(TimeSpan now)
    {
        var query = EntityQueryEnumerator<HorrorEggComponent>();
        while (query.MoveNext(out var uid, out var egg))
        {
            if (egg.RipensAt is not { } time)
                continue;

            var stage = now >= time ? HorrorEggStage.Ripe
                : now >= time - egg.RipenTime / 2 ? HorrorEggStage.Growing
                : HorrorEggStage.Fresh;
            _appearance.SetData(uid, HorrorEggVisuals.Stage, stage);
            if (stage != HorrorEggStage.Ripe)
                continue;

            egg.RipensAt = null;
            EntityManager.AddComponents(uid, egg.RipeComponents);
            _popup.PopupEntity(Loc.GetString("horror-egg-ripe", ("egg", uid)), uid, PopupType.Small);
        }
    }
}
