using Content.Shared._Polonium.Horror;
using Content.Shared._Polonium.Horror.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Database;

namespace Content.Server._Polonium.Horror;

public sealed partial class EldritchHorrorSystem
{
    [Dependency] private BloodstreamSystem _bloodstream = default!;

    private void InitializeChemicals()
    {
        SubscribeLocalEvent<EldritchHorrorComponent, HorrorChemicalsMenuActionEvent>(OnChemicalsMenu);
        SubscribeLocalEvent<EldritchHorrorComponent, HorrorInjectChemicalMessage>(OnInjectMessage);
    }

    private void OnChemicalsMenu(Entity<EldritchHorrorComponent> ent, ref HorrorChemicalsMenuActionEvent args)
    {
        if (args.Handled || ent.Comp.Host == null)
            return;

        args.Handled = true;
        _ui.TryToggleUi(ent.Owner, HorrorChemicalsUiKey.Key, ent);
        UpdateChemicalsUi(ent);
    }

    private void OnInjectMessage(Entity<EldritchHorrorComponent> ent, ref HorrorInjectChemicalMessage args)
    {
        if (args.Actor == ent.Owner && _proto.TryIndex(args.Chemical, out var chemical))
            TryInject(ent, chemical);
    }

    public bool TryInject(Entity<EldritchHorrorComponent> ent, HorrorChemicalPrototype chemical)
    {
        if (ent.Comp.Controlling || ent.Comp.Host is not { } host || !CanAct(ent, host))
            return false;

        if (ent.Comp.Chemicals < chemical.Cost)
        {
            Warn(ent, "horror-not-enough-chemicals", ("amount", chemical.Cost));
            return false;
        }

        var solution = new Solution();
        solution.AddReagent(chemical.Reagent, chemical.Amount);
        if (!_bloodstream.TryAddToBloodstream(host, solution))
        {
            Warn(ent, "horror-inject-failed");
            return false;
        }

        AddChemicals(ent, -chemical.Cost);
        Tell(ent, "horror-inject-done", ("reagent", _proto.Index(chemical.Reagent).LocalizedName));
        _adminLog.Add(LogType.ForceFeed,
            chemical.Harmful ? LogImpact.Medium : LogImpact.Low,
            $"{ToPrettyString(ent):horror} injected {chemical.Amount}u of {chemical.Reagent} into {ToPrettyString(host):host}");
        return true;
    }

    private void AddChemicals(Entity<EldritchHorrorComponent> ent, int amount)
    {
        var chemicals = Math.Clamp(ent.Comp.Chemicals + amount, 0, ent.Comp.MaxChemicals);
        if (ent.Comp.Chemicals == chemicals)
            return;

        ent.Comp.Chemicals = chemicals;
        Dirty(ent);
        _alerts.ShowAlert(ent.Owner, ent.Comp.ChemicalAlert);
        UpdateChemicalsUi(ent);
    }

    private void UpdateChemicalsUi(Entity<EldritchHorrorComponent> ent)
    {
        if (_ui.IsUiOpen(ent.Owner, HorrorChemicalsUiKey.Key))
            _ui.SetUiState(ent.Owner, HorrorChemicalsUiKey.Key, new HorrorChemicalsBoundUserInterfaceState(ent.Comp.Chemicals));
    }
}
