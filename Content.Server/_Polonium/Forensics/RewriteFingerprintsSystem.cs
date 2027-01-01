using Content.Shared._Polonium.Forensics;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.EntityEffects;
using Content.Shared.Forensics.Components;
using Content.Shared.Forensics.Systems;
using Content.Shared.Popups;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Forensics;

public sealed partial class RewriteFingerprintsSystem : EntityEffectSystem<BodyComponent, RewriteFingerprints>
{
    [Dependency] private ForensicsSystem _forensics = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    /// <summary>
    /// The reagent works over many metabolism steps, but one drink changes the prints only once.
    /// </summary>
    private static readonly TimeSpan SameDoseGap = TimeSpan.FromSeconds(30);

    protected override void Effect(Entity<BodyComponent> entity, ref EntityEffectEvent<RewriteFingerprints> args)
    {
        if (!TryComp<FingerprintComponent>(entity, out var fingerprint))
            return;

        var rewritten = EnsureComp<RewrittenFingerprintsComponent>(entity);
        var sameDose = _timing.CurTime - rewritten.LastStep < SameDoseGap && rewritten.LastStep != TimeSpan.Zero;
        rewritten.LastStep = _timing.CurTime;

        if (GetDonorFingerprint(entity) is { } donor)
        {
            if (fingerprint.Fingerprint == donor)
                return;

            fingerprint.Fingerprint = donor;
            Dirty(entity, fingerprint);
        }
        else if (!sameDose)
        {
            _forensics.RandomizeFingerprint((entity, fingerprint));
        }
        else
        {
            return;
        }

        _popup.PopupEntity(Loc.GetString("fingerprint-nanites-effect"), entity, entity, PopupType.MediumCaution);
    }

    /// <summary>
    /// The fingerprint of whoever's blood lies in the stomach together with the reagent.
    /// </summary>
    private string? GetDonorFingerprint(Entity<BodyComponent> body)
    {
        if (body.Comp.Organs == null)
            return null;

        var own = CompOrNull<DnaComponent>(body)?.DNA;
        foreach (var organ in body.Comp.Organs.ContainedEntities)
        {
            if (!HasComp<StomachComponent>(organ))
                continue;

            foreach (var dna in _forensics.GetSolutionsDNA(organ))
            {
                if (dna != own && FindFingerprint(dna) is { } print)
                    return print;
            }
        }

        return null;
    }

    private string? FindFingerprint(string dna)
    {
        var query = EntityQueryEnumerator<DnaComponent, FingerprintComponent>();
        while (query.MoveNext(out _, out var donor, out var print))
        {
            if (donor.DNA == dna)
                return print.Fingerprint;
        }

        return null;
    }
}

/// <summary>
/// Remembers when the fingerprint changing reagent last worked on someone.
/// </summary>
[RegisterComponent]
[Access(typeof(RewriteFingerprintsSystem))]
public sealed partial class RewrittenFingerprintsComponent : Component
{
    public TimeSpan LastStep;
}
