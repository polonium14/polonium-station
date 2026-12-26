using Content.Shared._Polonium.Voidwalker.Components;
using Content.Shared.Construction;
using Content.Shared.Tag;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Voidwalker;

/// <summary>
/// Glass and grilles a voidwalker has changed for a moment.
/// </summary>
public abstract partial class SharedVoidGlassSystem : EntitySystem
{
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private TagSystem _tag = default!;

    private static readonly ProtoId<TagPrototype> WindowTag = "Window";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SoftGlassComponent, PreventCollideEvent>(OnSoftPreventCollide);
        SubscribeLocalEvent<SoftGlassComponent, ComponentStartup>(OnSoftStartup);
        SubscribeLocalEvent<SoftGlassComponent, ComponentRemove>(OnSoftRemove);
        SubscribeLocalEvent<LiveGrilleComponent, ComponentStartup>(OnLiveStartup);
        SubscribeLocalEvent<LiveGrilleComponent, ComponentRemove>(OnLiveRemove);
    }

    private void OnSoftPreventCollide(Entity<SoftGlassComponent> ent, ref PreventCollideEvent args)
    {
        // It becomes solid again while the component is being removed.
        if (ent.Comp.LifeStage <= ComponentLifeStage.Running)
            args.Cancelled = true;
    }

    private void OnSoftStartup(Entity<SoftGlassComponent> ent, ref ComponentStartup args)
    {
        RefreshContacts(ent);
    }

    private void OnSoftRemove(Entity<SoftGlassComponent> ent, ref ComponentRemove args)
    {
        RefreshContacts(ent);
    }

    private void OnLiveStartup(Entity<LiveGrilleComponent> ent, ref ComponentStartup args)
    {
        RefreshContacts(ent);
    }

    private void OnLiveRemove(Entity<LiveGrilleComponent> ent, ref ComponentRemove args)
    {
        RefreshContacts(ent);
    }

    /// <summary>
    /// A window or a grille, the things the void can pass.
    /// </summary>
    public bool IsGlass(EntityUid uid)
    {
        return _tag.HasTag(uid, WindowTag) || HasComp<SharedCanBuildWindowOnTopComponent>(uid);
    }

    /// <summary>
    /// A grille that would shock whoever touches it. The client only knows about the ones the server has marked.
    /// </summary>
    public virtual bool IsLive(EntityUid uid)
    {
        return HasComp<LiveGrilleComponent>(uid);
    }

    /// <summary>
    /// Whether two things collide is only asked when they meet, so those already touching have to meet again.
    /// </summary>
    private void RefreshContacts(EntityUid uid)
    {
        if (!TerminatingOrDeleted(uid) && HasComp<PhysicsComponent>(uid))
            _physics.RegenerateContacts(uid);
    }
}
