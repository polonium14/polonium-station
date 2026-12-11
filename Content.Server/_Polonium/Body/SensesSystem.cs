using Content.Shared._Polonium.Body;
using Content.Shared._Shitmed.Medical;
using Content.Shared._Shitmed.Medical.Surgery.Traumas;
using Content.Shared._Shitmed.Medical.Surgery.Steps.Parts;
using Content.Shared._Shitmed.Medical.Surgery.Traumas.Components;
using Content.Shared.CCVar;
using Robust.Shared.Configuration;
using Content.Shared.Body;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.Humanoid;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Body;

/// <summary>
/// What the body's senses still do, kept on it to undo only what this system changed.
/// </summary>
[RegisterComponent]
[Access(typeof(SensesSystem))]
public sealed partial class SensesComponent : Component
{
    /// <summary>
    /// The eye damage floor this system set for blurry vision.
    /// </summary>
    [DataField]
    public int EyeFloor;
}

/// <summary>
/// Damaged eyes, tongue and ears of a humanoid weaken their sense step by step, in proportion to the organ's
/// integrity times the brain's. Bad hearing starts below <see cref="SickBelow"/>; sight blurs from the eyes'
/// first damage, and from a damaged brain below <see cref="BrainBlurBelow"/>; the tongue lisps from the first damage. Dead or missing eyes and tongue blind and mute as before,
/// dead or missing ears deafen.
/// </summary>
public sealed partial class SensesSystem : EntitySystem
{
    [Dependency] private BlindableSystem _blindable = default!;
    [Dependency] private OrganFunctionSystem _organFunction = default!;
    [Dependency] private PolishLispSystem _lisp = default!;
    [Dependency] private IConfigurationManager _cfg = default!;

    private float _lobotomyBrainEfficiency;

    private static readonly ProtoId<OrganCategoryPrototype> Brain = "Brain";
    private static readonly ProtoId<OrganCategoryPrototype> Eyes = "Eyes";
    private static readonly ProtoId<OrganCategoryPrototype> Ears = "Ears";
    private static readonly ProtoId<OrganCategoryPrototype> Tongue = "Tongue";

    /// <summary>
    /// Efficiency at which sight and hearing start to fail, the same line as a sick organ.
    /// </summary>
    public const float SickBelow = 0.35f;

    /// <summary>
    /// Efficiency of eyes times brain below which a damaged brain blurs sight, even with healthy eyes.
    /// Higher than <see cref="SickBelow"/>, so the brain's lowest 20% blurs sight strongly.
    /// </summary>
    public const float BrainBlurBelow = 0.7f;

    /// <summary>
    /// Bodies to refresh next tick. Deferred, because organ insertion restores sight only after the body hears of it.
    /// </summary>
    private readonly HashSet<EntityUid> _dirty = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<OrganIntegrityComponent, OrganIntegrityChangedEvent>(OnIntegrityChanged);
        SubscribeLocalEvent<LobotomizedComponent, ComponentStartup>(OnLobotomyChanged);
        SubscribeLocalEvent<LobotomizedComponent, ComponentShutdown>(OnLobotomyChanged);
        Subs.CVar(_cfg, CCVars.OrgansLobotomyBrainEfficiency, value => _lobotomyBrainEfficiency = value, true);
    }

    /// <summary>
    /// The lobotomy surgery marks the head, the mending surgery takes the mark off; either way the senses change.
    /// </summary>
    private void OnLobotomyChanged<T>(Entity<LobotomizedComponent> ent, ref T args)
    {
        if (CompOrNull<OrganComponent>(ent)?.Body is { } body)
            MarkDirty(body);
    }

    private void OnIntegrityChanged(Entity<OrganIntegrityComponent> ent, ref OrganIntegrityChangedEvent args)
    {
        if (CompOrNull<OrganComponent>(ent)?.Body is { } body)
            MarkDirty(body);
    }

    /// <summary>
    /// Refreshes the body's senses next tick.
    /// </summary>
    public void MarkDirty(EntityUid body)
    {
        _dirty.Add(body);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        foreach (var body in _dirty)
        {
            Refresh(body);
        }

        _dirty.Clear();
    }

    /// <summary>
    /// How well the brain works, from its integrity and a lobotomy; null if the body never had one.
    /// </summary>
    public float? GetBrainEfficiency(EntityUid body)
    {
        return GetIntegrity(body, Brain)?.Brain;
    }

    /// <summary>
    /// Efficiency of one sense organ: its integrity times the brain's, 0 if it is dead or missing,
    /// null if the body never had one.
    /// </summary>
    public float? GetEfficiency(EntityUid body, ProtoId<OrganCategoryPrototype> category)
    {
        return GetIntegrity(body, category) is { } parts ? parts.Organ * parts.Brain : null;
    }

    /// <summary>
    /// The organ's and the brain's share of integrity, 0 for a dead or missing one, null if the body never had the organ.
    /// </summary>
    private (float Organ, float Brain)? GetIntegrity(EntityUid body, ProtoId<OrganCategoryPrototype> category)
    {
        if (!TryComp<BodyComponent>(body, out var bodyComp) || bodyComp.Organs is not { } organs)
            return null;

        var expected = false;
        foreach (var expectedCategory in bodyComp.ExpectedOrgans)
        {
            expected |= expectedCategory == category;
        }

        if (!expected)
            return null;

        var brain = 0f;
        var organ = 0f;
        var lobotomized = false;
        foreach (var uid in organs.ContainedEntities)
        {
            lobotomized |= HasComp<LobotomizedComponent>(uid);
            var organCategory = CompOrNull<OrganComponent>(uid)?.Category;
            if (organCategory != category && organCategory != Brain || HasComp<DeadOrganComponent>(uid))
                continue;

            // An organ without integrity cannot wear down (some species have none), so it works in full.
            // In floats: FixedPoint2 division keeps two decimals and would round a sliver of integrity to nothing.
            var fraction = TryComp<OrganIntegrityComponent>(uid, out var integrity)
                ? integrity.OrganIntegrity.Float() / integrity.IntegrityCap.Float()
                : 1f;
            if (organCategory == Brain)
                brain = fraction;
            else
                organ = fraction;
        }

        if (lobotomized)
            brain = MathF.Min(brain, _lobotomyBrainEfficiency);

        return (organ, brain);
    }

    private void Refresh(EntityUid body)
    {
        if (TerminatingOrDeleted(body) || !HasComp<HumanoidProfileComponent>(body))
            return;

        var senses = EnsureComp<SensesComponent>(body);
        RefreshSight((body, senses), GetIntegrity(body, Eyes));
        RefreshSpeech(body, GetEfficiency(body, Tongue));
        RefreshHearing(body, GetEfficiency(body, Ears));
    }

    private void RefreshSight(Entity<SensesComponent> body, (float Organ, float Brain)? integrity)
    {
        if (!TryComp<BlindableComponent>(body, out var blindable))
            return;

        // Dead or missing eyes blind the body through OrganFunctionSystem; leave them be.
        if (integrity is not { } parts || parts.Organ * parts.Brain <= 0f)
        {
            body.Comp.EyeFloor = 0;
            return;
        }

        // The eyes blur from their first damage, in step with the integrity they lost.
        var strongest = blindable.MaxDamage - 1;
        var eyes = (int) MathF.Round((1f - parts.Organ) * strongest);
        // A damaged brain blurs them only below its own line, so a light concussion doesn't.
        var efficiency = parts.Organ * parts.Brain;
        var brain = efficiency >= BrainBlurBelow ? 0 : (int) MathF.Round((1f - efficiency / BrainBlurBelow) * strongest);
        var floor = Math.Max(eyes, brain);

        if (floor == body.Comp.EyeFloor)
            return;

        var lowered = body.Comp.EyeFloor - floor;
        body.Comp.EyeFloor = floor;
        // Healing eyes never lift the blindness trait's floor.
        _blindable.SetMinDamage((body, blindable), Math.Max(floor, _organFunction.TraitEyeFloor(body)));

        // Lowering the floor does not lower the damage already sitting on it.
        if (lowered > 0)
            _blindable.AdjustEyeDamage((body, blindable), -lowered);
    }

    private void RefreshSpeech(EntityUid body, float? efficiency)
    {
        // A dead or missing tongue mutes the body through OrganFunctionSystem.
        _lisp.SetChance(body, efficiency is > 0f ? 1f - efficiency.Value : 0f);
    }

    private void RefreshHearing(EntityUid body, float? efficiency)
    {
        var deaf = efficiency is <= 0f;
        var garble = efficiency is > 0f and < SickBelow ? 1f - efficiency.Value / SickBelow : 0f;

        if (!deaf && garble <= 0f)
        {
            RemComp<HearingLossComponent>(body);
            return;
        }

        var hearing = EnsureComp<HearingLossComponent>(body);
        hearing.Deaf = deaf;
        hearing.Garble = garble;
    }
}
