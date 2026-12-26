using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Content.Server.Ghost;
using Content.Server.Singularity.EntitySystems;
using Content.Server.Singularity.Events;
using Content.Shared._Polonium.Chat;
using Content.Shared._Polonium.Interaction;
using Content.Shared.Actions;
using Content.Shared.Bed.Cryostorage;
using Content.Shared.Chat;
using Content.Shared.Damage.Systems;
using Content.Shared.Emoting;
using Content.Shared.FixedPoint;
using Content.Shared.GameTicking;
using Content.Shared.Ghost.Systems;
using Content.Shared.Mind;
using Content.Shared.Mindshield.Components;
using Content.Shared.Pointing;
using Content.Shared.Popups;
using Content.Shared.Revolutionary;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.MindTakeover;

/// <summary>
/// Lets one mind move the body of another for a while, for antagonists that sit in people's heads.
/// Whoever starts it decides how long it lasts and what breaks it.
/// </summary>
public sealed partial class MindTakeoverSystem : EntitySystem
{
    [Dependency] private GhostSystem _ghost = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedEyeSystem _eye = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MindTakeoverComponent, DamageDealtEvent>(OnDamaged);
        SubscribeLocalEvent<MindTakeoverComponent, ContainerGettingInsertedAttemptEvent>(OnInserted);
        SubscribeLocalEvent<MindTakeoverComponent, EntInsertedIntoContainerMessage>(OnImplanted);
        SubscribeLocalEvent<MindTakeoverComponent, AttemptConvertRevolutionaryEvent>(OnConverted);
        SubscribeLocalEvent<MindTakeoverComponent, SuicideAttemptEvent>(OnSuicide);

        SubscribeLocalEvent<CaptiveMindComponent, SpeechRedirectEvent>(OnCaptiveSpeech);
        SubscribeLocalEvent<CaptiveMindComponent, EmoteAttemptEvent>(OnCaptiveEmote);
        SubscribeLocalEvent<CaptiveMindComponent, PointAttemptEvent>(OnCaptivePoint);
        SubscribeLocalEvent<CaptiveMindComponent, InGameOocMessageAttemptEvent>(OnCaptiveLooc);
        SubscribeLocalEvent<CaptiveMindComponent, GhostAttemptEvent>(OnCaptiveGhost);
        SubscribeLocalEvent<CaptiveMindComponent, EventHorizonAttemptConsumeEntityEvent>(EventHorizonSystem.PreventConsume);

        SubscribeLocalEvent<GhostAttemptHandleEvent>(OnGhostAttempt);
        SubscribeLocalEvent<GameRunLevelChangedEvent>(OnRunLevelChanged);
    }

    /// <summary>
    /// Moves the driver's mind into the body and locks the body's own mind inside it.
    /// </summary>
    public bool TryStart(EntityUid driver, EntityUid body, EntProtoId captivePrototype, [NotNullWhen(true)] out EntityUid? captive)
    {
        captive = null;
        if (HasComp<MindTakeoverComponent>(body)
            || !_mind.TryGetMind(driver, out var driverMind, out _)
            || !_mind.TryGetMind(body, out var ownerMind, out _))
            return false;

        var locked = SpawnAttachedTo(captivePrototype, new EntityCoordinates(body, Vector2.Zero));
        EnsureComp<CaptiveMindComponent>(locked).Body = body;
        _eye.RefreshVisibilityMask(locked);
        _eye.SetTarget(locked, body);
        _metaData.SetEntityName(locked, Name(body));

        var comp = EnsureComp<MindTakeoverComponent>(body);
        comp.Driver = driver;
        comp.DriverMind = driverMind;
        comp.Captive = locked;
        comp.OwnerMind = ownerMind;

        var started = new MindTakeoverStartedEvent(body);
        RaiseLocalEvent(driver, ref started);

        _mind.TransferTo(ownerMind, locked);
        // Spells and the like belong to the mind and would come along.
        _actions.RemoveProvidedActions(locked, ownerMind);
        _mind.TransferTo(driverMind, body);

        captive = locked;
        return true;
    }

    /// <summary>
    /// Gives the body back to its owner and puts the driver's mind back into the driver.
    /// </summary>
    public void End(EntityUid body)
    {
        if (!TryComp<MindTakeoverComponent>(body, out var comp) || comp.Ending)
            return;

        // Moving the minds can make one of them ghost, and that ends the takeover too.
        comp.Ending = true;
        if (!TerminatingOrDeleted(comp.DriverMind) && !TerminatingOrDeleted(comp.Driver))
            _mind.TransferTo(comp.DriverMind, comp.Driver);

        if (!Deleted(comp.Driver))
        {
            var ended = new MindTakeoverEndedEvent(body);
            RaiseLocalEvent(comp.Driver, ref ended);
        }

        if (TerminatingOrDeleted(body))
            return;

        if (!TerminatingOrDeleted(comp.OwnerMind))
            _mind.TransferTo(comp.OwnerMind, body);

        RemComp(body, comp);
        QueueDel(comp.Captive);
    }

    /// <summary>
    /// The mind locked inside a taken over body, null if the body is its own.
    /// </summary>
    public EntityUid? GetOwner(EntityUid body)
    {
        return CompOrNull<MindTakeoverComponent>(body)?.OwnerMind;
    }

    #region The body

    private void OnDamaged(Entity<MindTakeoverComponent> ent, ref DamageDealtEvent args)
    {
        // The mind can't be moved while the damage is still being dealt, so the driver looks at the sum on its next update.
        foreach (var amount in args.Damage.DamageDict.Values)
        {
            if (amount > FixedPoint2.Zero)
                ent.Comp.Damage += amount;
        }
    }

    private void OnInserted(Entity<MindTakeoverComponent> ent, ref ContainerGettingInsertedAttemptEvent args)
    {
        if (HasComp<CryostorageComponent>(args.Container.Owner))
            args.Cancel();
    }

    private void OnImplanted(Entity<MindTakeoverComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (!HasComp<MindShieldImplantComponent>(args.Entity))
            return;

        var shielded = new MindTakeoverShieldedEvent(ent);
        RaiseLocalEvent(ent.Comp.Driver, ref shielded);
    }

    private void OnConverted(Entity<MindTakeoverComponent> ent, ref AttemptConvertRevolutionaryEvent args)
    {
        args.Cancelled = true;
    }

    private void OnSuicide(Entity<MindTakeoverComponent> ent, ref SuicideAttemptEvent args)
    {
        args.Cancelled = true;
        Warn(ent, "mind-takeover-suicide");
    }

    #endregion

    #region The locked mind

    private void OnCaptiveSpeech(Entity<CaptiveMindComponent> ent, ref SpeechRedirectEvent args)
    {
        args.Handled = true;
        Warn(ent, "mind-takeover-captive-mute");
    }

    private void OnCaptiveEmote(Entity<CaptiveMindComponent> ent, ref EmoteAttemptEvent args)
    {
        args.Cancel();
    }

    private void OnCaptivePoint(Entity<CaptiveMindComponent> ent, ref PointAttemptEvent args)
    {
        args.Cancel();
    }

    private void OnCaptiveLooc(Entity<CaptiveMindComponent> ent, ref InGameOocMessageAttemptEvent args)
    {
        args.Cancelled = true;
        Warn(ent, "mind-takeover-no-looc");
    }

    private void OnCaptiveGhost(Entity<CaptiveMindComponent> ent, ref GhostAttemptEvent args)
    {
        args.Cancelled = true;
        _popup.PopupEntity(Loc.GetString("mind-takeover-captive-stay"), ent, ent, PopupType.Medium);
    }

    private void Warn(EntityUid uid, LocId message)
    {
        _popup.PopupEntity(Loc.GetString(message), uid, uid, PopupType.SmallCaution);
    }

    #endregion

    private void OnGhostAttempt(GhostAttemptHandleEvent args)
    {
        if (args.Handled || args.Mind.OwnedEntity is not { } body || !TryComp<MindTakeoverComponent>(body, out var comp) || comp.Ending)
            return;

        var driver = comp.Driver;
        End(body);
        args.Handled = true;
        args.Result = _mind.TryGetMind(driver, out var mind, out _) && _ghost.SpawnGhost(mind, driver) != null;
    }

    /// <summary>
    /// The summary of the round looks at minds and their bodies, so everyone has to be in their own.
    /// </summary>
    private void OnRunLevelChanged(GameRunLevelChangedEvent args)
    {
        if (args.New != GameRunLevel.PostRound)
            return;

        var query = AllEntityQuery<MindTakeoverComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            End(uid);
        }
    }
}
