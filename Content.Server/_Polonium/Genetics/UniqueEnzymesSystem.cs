// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.Genetics;
using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Body;
using Content.Shared.Forensics.Components;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.IdentityManagement;
using Content.Shared.Preferences;

namespace Content.Server._Polonium.Genetics;

/// <summary>
/// Simple API for getting and changing <see cref="UniqueEnzymes"/> for mobs.
/// </summary>
public sealed partial class UniqueEnzymesSystem : EntitySystem
{
    [Dependency] private HumanoidProfileSystem _humanoid = default!;
    [Dependency] private IdentitySystem _identity = default!;
    [Dependency] private MetaDataSystem _meta = default!;
    [Dependency] private SharedVisualBodySystem _visualBody = default!;
    [Dependency] private EntityQuery<FingerprintComponent> _printsQuery = default!;
    [Dependency] private EntityQuery<HumanoidProfileComponent> _humanoidQuery = default!;
    [Dependency] private EntityQuery<MutatableComponent> _mutatableQuery = default!;

    /// <summary>
    /// Change a mob's unique enzymes, if it is mutatable (i.e. no renaming mice and shit).
    /// Works on dead mobs too, so a copied look can always be reverted.
    /// </summary>
    public void ChangeEnzymes(EntityUid mob, UniqueEnzymes enzymes)
    {
        if (!_mutatableQuery.HasComp(mob))
            return;

        // raising events would also rename the ID card, station record, etc.
        _meta.SetEntityName(mob, enzymes.Name, raiseEvents: false);
        if (enzymes.Prints is {} print && _printsQuery.TryComp(mob, out var prints))
        {
            prints.Fingerprint = print;
            Dirty(mob, prints);
        }

        if (_humanoidQuery.TryComp(mob, out var humanoid))
        {
            // no age because peter thiel
            // no species because lol
            var profile = new HumanoidCharacterProfile()
                .WithSpecies(humanoid.Species)
                .WithAge(humanoid.Age)
                .WithVoice(humanoid.Voice)
                .WithSex(enzymes.Sex ?? humanoid.Sex)
                .WithGender(enzymes.Gender ?? humanoid.Gender);
            _humanoid.ApplyProfileTo((mob, humanoid), profile);

            if (enzymes.EyeColor is {} eyeColor && enzymes.SkinColor is {} skinColor)
            {
                _visualBody.ApplyProfile(mob, new OrganProfileData
                {
                    Sex = profile.Sex,
                    EyeColor = eyeColor,
                    SkinColor = GetValidSkinColor(humanoid, skinColor),
                });
            }
        }

        _identity.QueueIdentityUpdate(mob);
    }

    /// <summary>
    /// The enzymes can come from another species, e.g. humans still can't have green skin.
    /// </summary>
    private Color GetValidSkinColor(HumanoidProfileComponent humanoid, Color color)
    {
        if (!ProtoMan.Resolve(humanoid.Species, out var species) || !ProtoMan.Resolve(species.SkinColoration, out var coloration))
            return color;

        return coloration.Strategy.EnsureVerified(color);
    }

    /// <summary>
    /// Get the unique enzymes for a mob.
    /// </summary>
    public UniqueEnzymes GetEnzymes(EntityUid mob)
    {
        var humanoid = _humanoidQuery.CompOrNull(mob);
        Color? eyeColor = null;
        Color? skinColor = null;
        if (_visualBody.TryGatherMarkingsData(mob, null, out var profiles, out _, out _))
        {
            foreach (var profile in profiles.Values)
            {
                eyeColor = profile.EyeColor;
                skinColor = profile.SkinColor;
                break;
            }
        }

        return new UniqueEnzymes(
            Name(mob),
            _printsQuery.CompOrNull(mob)?.Fingerprint,
            humanoid?.Sex,
            humanoid?.Gender,
            eyeColor,
            skinColor);
    }
}
