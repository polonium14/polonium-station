using Content.Shared._Polonium.Meme;
using Content.Shared._Shitmed.Medical.Surgery.Consciousness.Systems;
using Content.Shared._Shitmed.Medical.Surgery.Pain;
using Content.Shared._Shitmed.Medical.Surgery.Pain.Systems;
using Content.Shared.Body;
using Content.Shared.Database;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Meme;

public sealed partial class MemeSystem
{
    [Dependency] private ConsciousnessSystem _consciousness = default!;
    [Dependency] private MovementModStatusSystem _movement = default!;
    [Dependency] private PainSystem _pain = default!;

    private static readonly ProtoId<OrganCategoryPrototype> HeadCategory = "Head";
    private static readonly EntProtoId Stutter = "StatusEffectStutter";
    private static readonly EntProtoId SpasmSlowdown = "StatusEffectMemeSpasm";
    private static readonly EntProtoId StuporEffect = "StatusEffectMemeStupor";
    private const string SpasmPainId = "MemeSpasm";

    private void InitializePunishments()
    {
        SubscribeLocalEvent<MemeComponent, MemeSpasmActionEvent>(OnSpasm);
        SubscribeLocalEvent<MemeComponent, MemeStuporActionEvent>(OnStupor);
    }

    private bool CanPunish(Entity<MemeComponent> ent, EntityUid host)
    {
        if (!IsAbsent(host) && !_awareness.IsOblivious(host))
            return true;

        Warn(ent, "meme-punish-unconscious");
        return false;
    }

    private void OnSpasm(Entity<MemeComponent> ent, ref MemeSpasmActionEvent args)
    {
        if (args.Handled || ent.Comp.Host is not { } host || !CanPunish(ent, host))
            return;

        args.Handled = true;
        if (_consciousness.TryGetNerveSystem(host, out var nerves))
        {
            foreach (var organ in _body.EnumerateOrgans<OrganComponent>(host))
            {
                if (organ.Comp1.Category == HeadCategory)
                    _pain.TryAddPainModifier(nerves.Value, organ, SpasmPainId, ent.Comp.SpasmPain, PainDamageTypes.TraumaticPain, nerves.Value, ent.Comp.SpasmTime);
            }
        }

        _chat.TryEmoteWithChat(host, Scream);
        _jitter.DoJitter(host, ent.Comp.SpasmTime, true);
        _status.TryUpdateStatusEffectDuration(host, Stutter, ent.Comp.SpasmTime);
        _movement.TryUpdateMovementSpeedModDuration(host, SpasmSlowdown, ent.Comp.SpasmTime, ent.Comp.SpasmSpeed);
        if (_random.Prob(ent.Comp.SpasmDropChance))
            _hands.TryDrop(host);

        Punished(ent, host);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(ent):meme} gave {ToPrettyString(host):host} a pain spasm");
    }

    private void OnStupor(Entity<MemeComponent> ent, ref MemeStuporActionEvent args)
    {
        if (args.Handled || ent.Comp.Host is not { } host || !CanPunish(ent, host))
            return;

        if (!_status.TryUpdateStatusEffectDuration(host, StuporEffect, ent.Comp.StuporTime))
            return;

        args.Handled = true;
        Punished(ent, host);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(ent):meme} put {ToPrettyString(host):host} in a stupor");
    }

    private void Punished(Entity<MemeComponent> ent, EntityUid host)
    {
        Reveal(host);
        _popup.PopupEntity(Loc.GetString("meme-obey"), host, host, PopupType.LargeCaution);
    }
}
