using Content.Server._Polonium.Xenobiology.Effects;
using Content.Server.Administration;
using Content.Server.EUI;
using Content.Shared._Polonium.Xenobiology;
using Content.Shared.Administration.Logs;
using Content.Shared.Body;
using Content.Shared.CCVar;
using Content.Shared.Database;
using Content.Shared.EntityEffects;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Mind;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Preferences;
using Content.Shared.Radio.Components;
using Content.Shared.Whitelist;
using Robust.Shared.Configuration;
using Robust.Shared.Containers;
using Robust.Shared.Enums;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Xenobiology;

/// <summary>
/// Potions made out of slime extracts.
/// </summary>
public sealed partial class SlimePotionSystem : EntitySystem
{
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private EuiManager _eui = default!;
    [Dependency] private HumanoidProfileSystem _humanoid = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MovementSpeedModifierSystem _speed = default!;
    [Dependency] private QuickDialogSystem _dialog = default!;
    [Dependency] private RefillStackSystem _refill = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedEntityEffectsSystem _effects = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedVisualBodySystem _visualBody = default!;
    [Dependency] private SlimeExtractSystem _extract = default!;
    [Dependency] private XenoSlimeSystem _slime = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SlimePotionComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<SlimeStatPotionComponent, SlimePotionAppliedEvent>(OnStat);
        SubscribeLocalEvent<SlimeExtractPotionComponent, SlimePotionAppliedEvent>(OnExtract);
        SubscribeLocalEvent<SlimeClonePotionComponent, SlimePotionAppliedEvent>(OnClone);
        SubscribeLocalEvent<SlimeStackPotionComponent, SlimePotionAppliedEvent>(OnStack);
        SubscribeLocalEvent<SlimeCoatingPotionComponent, SlimePotionAppliedEvent>(OnCoating);
        SubscribeLocalEvent<SlimeRadioPotionComponent, SlimePotionAppliedEvent>(OnRadio);
        SubscribeLocalEvent<SlimeEffectPotionComponent, SlimePotionAppliedEvent>(OnEffect);
        SubscribeLocalEvent<SlimeNamePotionComponent, SlimePotionAppliedEvent>(OnName);
        SubscribeLocalEvent<SlimeSexPotionComponent, SlimePotionAppliedEvent>(OnSex);
        SubscribeLocalEvent<SlimeMindPotionComponent, SlimePotionAppliedEvent>(OnMind);
    }

    private void OnAfterInteract(Entity<SlimePotionComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        args.Handled = true;
        TryApply(ent.AsNullable(), target, args.User);
    }

    /// <summary>
    /// Pours the potion over something. Does not check whether the user can reach it.
    /// </summary>
    public bool TryApply(Entity<SlimePotionComponent?> ent, EntityUid target, EntityUid user)
    {
        if (!Resolve(ent, ref ent.Comp) || TerminatingOrDeleted(ent))
            return false;

        if (_whitelist.IsWhitelistFail(ent.Comp.Whitelist, target) || _whitelist.IsWhitelistPass(ent.Comp.Blacklist, target))
        {
            _popup.PopupEntity(Loc.GetString("slime-potion-invalid"), target, user);
            return false;
        }

        var ev = new SlimePotionAppliedEvent(target, user);
        RaiseLocalEvent(ent, ref ev);
        if (ev.Refusal is { } refusal)
            _popup.PopupEntity(Loc.GetString(refusal), target, user);

        if (ev.Applied)
            Consume((ent, ent.Comp), target, user);

        return ev.Applied;
    }

    private void Consume(Entity<SlimePotionComponent> ent, EntityUid target, EntityUid user)
    {
        _popup.PopupEntity(Loc.GetString(ent.Comp.Applied, ("target", Identity.Entity(target, EntityManager))), target, user);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(user):user} used {ToPrettyString(ent):tool} on {ToPrettyString(target):target}");

        ent.Comp.Uses--;
        if (ent.Comp.Uses <= 0)
            QueueDel(ent);
    }

    private void OnStat(Entity<SlimeStatPotionComponent> ent, ref SlimePotionAppliedEvent args)
    {
        if (!TryComp<XenoSlimeComponent>(args.Target, out var slime))
            return;

        args.Applied = _slime.TryImprove((args.Target, slime), ent.Comp.MutationChance, ent.Comp.Extracts, ent.Comp.Docile);
        if (!args.Applied)
            args.Refusal = "slime-potion-no-effect";
    }

    private void OnExtract(Entity<SlimeExtractPotionComponent> ent, ref SlimePotionAppliedEvent args)
    {
        if (!TryComp<SlimeExtractComponent>(args.Target, out var extract))
            return;

        _extract.AddUses((args.Target, extract), ent.Comp.Uses);
        args.Applied = true;
    }

    private void OnClone(Entity<SlimeClonePotionComponent> ent, ref SlimePotionAppliedEvent args)
    {
        if (Prototype(args.Target)?.ID is not { } id)
            return;

        SpawnNextToOrDrop(id, args.Target);
        args.Applied = true;
    }

    private void OnStack(Entity<SlimeStackPotionComponent> ent, ref SlimePotionAppliedEvent args)
    {
        args.Applied = _refill.TryRefill(args.Target, ent.Comp.Materials, ent.Comp.Amount);
        if (!args.Applied)
            args.Refusal = "slime-potion-no-effect";
    }

    private void OnCoating(Entity<SlimeCoatingPotionComponent> ent, ref SlimePotionAppliedEvent args)
    {
        if (Prototype(ent)?.ID is not { } id)
            return;

        if (!EnsureComp<SlimeCoatedComponent>(args.Target).Potions.Add(id))
        {
            args.Refusal = "slime-potion-already-coated";
            return;
        }

        EntityManager.AddComponents(args.Target, ent.Comp.Components);
        _speed.RefreshMovementSpeedModifiers(args.Target);
        if (_container.TryGetContainingContainer(args.Target, out var container))
            _speed.RefreshMovementSpeedModifiers(container.Owner);

        args.Applied = true;
    }

    private void OnRadio(Entity<SlimeRadioPotionComponent> ent, ref SlimePotionAppliedEvent args)
    {
        // The channels of borgs and the like come from elsewhere and are not to be touched.
        if (HasComp<IntrinsicRadioTransmitterComponent>(args.Target))
        {
            args.Refusal = "slime-potion-no-effect";
            return;
        }

        AddComp<IntrinsicRadioTransmitterComponent>(args.Target).Channels = [.. ent.Comp.Channels];
        EnsureComp<IntrinsicRadioReceiverComponent>(args.Target);
        EnsureComp<ActiveRadioComponent>(args.Target).Channels.UnionWith(ent.Comp.Channels);
        args.Applied = true;
    }

    private void OnEffect(Entity<SlimeEffectPotionComponent> ent, ref SlimePotionAppliedEvent args)
    {
        if (_mobState.IsDead(args.Target) != ent.Comp.ForDead)
        {
            args.Refusal = ent.Comp.ForDead ? "slime-potion-alive" : "slime-potion-dead";
            return;
        }

        if (_mind.TryGetMind(args.Target, out _, out _))
        {
            args.Refusal = "slime-potion-has-mind";
            return;
        }

        _effects.ApplyEffects(args.Target, ent.Comp.Effects, 1f, args.User);
        args.Applied = true;
    }

    private void OnMind(Entity<SlimeMindPotionComponent> ent, ref SlimePotionAppliedEvent args)
    {
        if (args.Target == args.User || !_mind.TryGetMind(args.User, out var mindId, out var mind))
            return;

        if (_mobState.IsDead(args.Target))
        {
            args.Refusal = "slime-potion-dead";
            return;
        }

        if (_mind.TryGetMind(args.Target, out _, out _))
        {
            args.Refusal = "slime-potion-has-mind";
            return;
        }

        _mind.MakeSentient(args.Target);
        _mind.TransferTo(mindId, args.Target, mind: mind);
        args.Applied = true;
    }

    private void OnName(Entity<SlimeNamePotionComponent> ent, ref SlimePotionAppliedEvent args)
    {
        if (!TryComp<ActorComponent>(args.User, out var actor))
            return;

        var potion = ent.Owner;
        var target = args.Target;
        var user = args.User;
        _dialog.OpenDialog<string>(
            actor.PlayerSession,
            Loc.GetString("slime-potion-name-title"),
            Loc.GetString("slime-potion-name-prompt"),
            input =>
            {
                var name = input.Trim();
                if (name.Length == 0 || name.Length > _cfg.GetCVar(CCVars.MaxNameLength))
                {
                    if (!TerminatingOrDeleted(user))
                        _popup.PopupEntity(Loc.GetString("slime-potion-name-invalid"), user, user);
                    return;
                }

                AskFor(
                    potion,
                    target,
                    user,
                    Loc.GetString("slime-potion-name-consent", ("user", Identity.Name(user, EntityManager, target)), ("name", name)),
                    () => _metaData.SetEntityName(target, name));
            });
    }

    private void OnSex(Entity<SlimeSexPotionComponent> ent, ref SlimePotionAppliedEvent args)
    {
        var target = args.Target;
        if (!TryComp<HumanoidProfileComponent>(target, out var humanoid) || humanoid.Sex == Sex.Unsexed)
        {
            args.Refusal = "slime-potion-no-effect";
            return;
        }

        AskFor(
            ent,
            target,
            args.User,
            Loc.GetString("slime-potion-sex-consent", ("user", Identity.Name(args.User, EntityManager, target))),
            () => SwapSex(target));
    }

    /// <summary>
    /// Changes the target right away if it is the user or has no player, and asks the player otherwise.
    /// </summary>
    private void AskFor(EntityUid potion, EntityUid target, EntityUid user, string question, Action change)
    {
        if (!CanStillApply(potion, target, user, out _))
            return;

        if (target == user || !TryComp<ActorComponent>(target, out var actor))
        {
            Finish();
            return;
        }

        _popup.PopupEntity(Loc.GetString("slime-potion-asked"), target, user);
        _eui.OpenEui(new SlimePotionConsentEui(question, Finish), actor.PlayerSession);
        return;

        void Finish()
        {
            if (!CanStillApply(potion, target, user, out var comp))
                return;

            change();
            Consume((potion, comp), target, user);
        }
    }

    /// <summary>
    /// The answer can come long after the question, so everything has to be checked again.
    /// </summary>
    private bool CanStillApply(EntityUid potion, EntityUid target, EntityUid user, out SlimePotionComponent comp)
    {
        comp = default!;
        if (TerminatingOrDeleted(potion)
            || TerminatingOrDeleted(target)
            || TerminatingOrDeleted(user)
            || !TryComp<SlimePotionComponent>(potion, out var potionComp)
            || potionComp.Uses <= 0
            || !_mobState.IsAlive(user)
            || !_container.TryGetContainingContainer(potion, out var holder)
            || holder.Owner != user
            || !_interaction.InRangeUnobstructed(user, target))
        {
            return false;
        }

        comp = potionComp;
        return true;
    }

    private void SwapSex(EntityUid target)
    {
        if (!TryComp<HumanoidProfileComponent>(target, out var humanoid))
            return;

        var (sex, gender) = humanoid.Sex == Sex.Male ? (Sex.Female, Gender.Female) : (Sex.Male, Gender.Male);
        var voices = _prototype.Index(humanoid.Species).DefaultSoundsBySex;
        var voice = (int) sex < voices.Length ? voices[(int) sex] : humanoid.Voice;
        _humanoid.ApplyProfileTo(
            (target, humanoid),
            new HumanoidCharacterProfile()
                .WithSpecies(humanoid.Species)
                .WithAge(humanoid.Age)
                .WithVoice(voice)
                .WithSex(sex)
                .WithGender(gender));

        // Only the sex changes, so that the skin and eyes of every organ stay as they were.
        if (!_visualBody.TryGatherMarkingsData(target, null, out var profiles, out _, out _))
            return;

        foreach (var (category, profile) in profiles)
        {
            profiles[category] = profile with { Sex = sex };
        }

        _visualBody.ApplyProfiles(target, profiles);
    }
}

/// <summary>
/// Raised on a potion that is being poured over something it works on.
/// </summary>
[ByRefEvent]
public record struct SlimePotionAppliedEvent(EntityUid Target, EntityUid User)
{
    /// <summary>
    /// Whether the potion worked and should be used up.
    /// </summary>
    public bool Applied;

    /// <summary>
    /// Why the potion did not work.
    /// </summary>
    public LocId? Refusal;
}
