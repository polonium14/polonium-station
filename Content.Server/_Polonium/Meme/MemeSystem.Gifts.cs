using Content.Server.EUI;
using Content.Shared._Polonium.Meme;
using Content.Shared.Database;
using Content.Shared.FixedPoint;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Meme;

public sealed partial class MemeSystem
{
    [Dependency] private EuiManager _eui = default!;

    private static readonly EntProtoId[] PainlessEffects = ["StatusEffectPainNumbness", "StatusEffectAnalgesia"];
    private static readonly TimeSpan HealInterval = TimeSpan.FromSeconds(1);

    private void InitializeGifts()
    {
        SubscribeLocalEvent<MemeComponent, MemeGiftActionEvent>(OnGift);
        SubscribeLocalEvent<MemeOfferComponent, ComponentShutdown>(OnOfferShutdown);
    }

    #region Offers

    private void OnGift(Entity<MemeComponent> ent, ref MemeGiftActionEvent args)
    {
        if (!args.Handled)
            args.Handled = TryOffer(ent, args.Gift, Comp<MemeActionComponent>(args.Action).Cost);
    }

    private bool TryOffer(Entity<MemeComponent> ent, MemeGift gift, float cost)
    {
        if (ent.Comp.Host is not { } host || !TryComp<MemeTraceComponent>(host, out var trace))
            return false;

        if (!CanHear(host))
        {
            Warn(ent, "meme-unreachable");
            return false;
        }

        if (HasComp<MemeOfferComponent>(host))
        {
            Warn(ent, "meme-gift-pending");
            return false;
        }

        if (_timing.CurTime < trace.NextOffer)
        {
            Warn(ent, "meme-gift-too-soon");
            return false;
        }

        var offer = AddComp<MemeOfferComponent>(host);
        offer.Meme = ent;
        offer.Gift = gift;
        offer.Cost = cost;
        offer.Deepens = _timing.CurTime >= trace.NextGift && !IsShielded(host);
        offer.End = _timing.CurTime + ent.Comp.OfferTime;
        if (TryComp<ActorComponent>(host, out var actor))
        {
            offer.Eui = new MemeOfferEui(this, host, new MemeOfferEuiState(gift, offer.Deepens, offer.End));
            _eui.OpenEui(offer.Eui, actor.PlayerSession);
        }

        Reveal(host);
        Tell(ent, "meme-gift-offered", ("target", NameOf(host)));
        return true;
    }

    public void AnswerOffer(EntityUid person, bool accepted)
    {
        if (TerminatingOrDeleted(person) || !TryComp<MemeOfferComponent>(person, out var offer) || offer.LifeStage > ComponentLifeStage.Running)
            return;

        RemComp<MemeOfferComponent>(person);

        if (!TryComp<MemeComponent>(offer.Meme, out var comp))
        {
            if (accepted)
                Tell(person, "meme-gift-failed");

            return;
        }

        Entity<MemeComponent> ent = (offer.Meme, comp);
        if (!accepted)
        {
            if (TryComp<MemeTraceComponent>(person, out var trace))
                trace.NextOffer = _timing.CurTime + comp.RefusalTime;

            Tell(ent, "meme-gift-refused", ("target", NameOf(person)));
            return;
        }

        if (comp.Host != person || !CanHear(person) || !HasAttention(ent, offer.Cost))
        {
            Tell(person, "meme-gift-failed");
            return;
        }

        Give(ent, person, offer.Gift);
        AddAttention(ent, -offer.Cost);
        if (!offer.Deepens)
        {
            Tell(ent, "meme-gift-accepted-flat", ("target", NameOf(person)));
        }
        else
        {
            Comp<MemeTraceComponent>(person).NextGift = _timing.CurTime + comp.GiftInterval;
            if (!Grow(ent, comp.GiftGrowth, "meme-growth-gift"))
                Tell(ent, "meme-gift-accepted", ("target", NameOf(person)));
        }

        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(person):target} took a gift from {ToPrettyString(ent):meme}: {offer.Gift}");
        UpdateUis(ent);
    }

    private static void OnOfferShutdown(Entity<MemeOfferComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.Eui is { IsShutDown: false } eui)
            eui.Close();
    }

    private void UpdateOffers(TimeSpan now)
    {
        var query = EntityQueryEnumerator<MemeOfferComponent>();
        while (query.MoveNext(out var uid, out var offer))
        {
            if (now >= offer.End)
                AnswerOffer(uid, false);
        }
    }

    #endregion

    #region What they do

    private void Give(Entity<MemeComponent> ent, EntityUid person, MemeGift gift)
    {
        if (gift == MemeGift.Heal)
        {
            var healing = EnsureComp<MemeHealingComponent>(person);
            healing.PerSecond = ent.Comp.HealAmount / (float) ent.Comp.HealTime.TotalSeconds;
            healing.End = _timing.CurTime + ent.Comp.HealTime;
            healing.NextHeal = _timing.CurTime;
            Tell(person, "meme-gift-heal");
            return;
        }

        foreach (var effect in PainlessEffects)
        {
            _status.TryUpdateStatusEffectDuration(person, effect, ent.Comp.PainlessTime);
        }

        Tell(person, "meme-gift-painless");
    }

    private void UpdateHealing(TimeSpan now)
    {
        var query = EntityQueryEnumerator<MemeHealingComponent>();
        while (query.MoveNext(out var uid, out var healing))
        {
            if (now >= healing.End || _mobState.IsIncapacitated(uid))
            {
                RemCompDeferred<MemeHealingComponent>(uid);
                continue;
            }

            if (now < healing.NextHeal)
                continue;

            healing.NextHeal = now + HealInterval;
            _damageable.HealEvenly(uid, -FixedPoint2.New(healing.PerSecond));
        }
    }

    #endregion
}
