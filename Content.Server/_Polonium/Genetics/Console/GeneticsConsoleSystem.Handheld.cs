// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.Genetics.Console;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;

namespace Content.Server._Polonium.Genetics.Console;

public sealed partial class GeneticsConsoleSystem
{
    [Dependency] private SharedTransformSystem _transform = default!;

    private void InitializeHandheld()
    {
        SubscribeLocalEvent<HandheldGeneticsScannerComponent, AfterInteractEvent>(OnHandheldInteract);
        SubscribeLocalEvent<HandheldGeneticsScannerComponent, LinkDoAfterEvent>(OnLinkDoAfter);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = Timing.CurTime;
        var query = EntityQueryEnumerator<HandheldGeneticsScannerComponent, GeneticsScannerComponent>();
        while (query.MoveNext(out var uid, out var handheld, out var scanner))
        {
            if (scanner.ScannedMob is not {} mob || now < handheld.NextCheck)
                continue;

            handheld.NextCheck = now + handheld.CheckInterval;
            if (TerminatingOrDeleted(mob) || !_transform.InRange(uid, mob, handheld.Range))
                SetScanner((uid, scanner), uid, null);
        }
    }

    private void OnHandheldInteract(Entity<HandheldGeneticsScannerComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not {} target || !Mutation.IsMutatable(target))
            return;

        args.Handled = true;
        var user = args.User;
        var targetIdentity = Identity.Entity(target, EntityManager);
        if (!Mutation.CanMutate(target))
        {
            _popup.PopupEntity(Loc.GetString("mutator-cant-mutate", ("target", targetIdentity)), target, user);
            return;
        }

        if (target != user)
        {
            var userIdentity = Identity.Entity(user, EntityManager);
            var you = Loc.GetString("genetics-console-linking-you", ("scanner", ent.Owner), ("user", userIdentity));
            var others = Loc.GetString("genetics-console-linking-others", ("scanner", ent.Owner), ("user", userIdentity), ("target", targetIdentity));
            _popup.PopupEntity(you, others, target, target);
        }

        var doAfterArgs = new DoAfterArgs(
            EntityManager,
            user,
            ent.Comp.LinkTime,
            new LinkDoAfterEvent(),
            eventTarget: ent,
            target: target,
            used: ent)
        {
            BreakOnMove = true
        };
        _doAfter.TryStartDoAfter(doAfterArgs);
    }

    private void OnLinkDoAfter(Entity<HandheldGeneticsScannerComponent> ent, ref LinkDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Target is not {} target || !ScannerQuery.TryComp(ent, out var scanner))
            return;

        args.Handled = true;
        var user = args.User;
        _popup.PopupEntity(Loc.GetString("genetics-console-linked"), user, user);
        SetScanner((ent, scanner), ent.Owner, target);

        _adminLog.Add(LogType.Genetics, LogImpact.Low, $"{user:user} linked {target:target} to {ent.Owner:console}");
        _ui.TryOpenUi(ent.Owner, GeneticsConsoleUiKey.Key, user);
    }
}
