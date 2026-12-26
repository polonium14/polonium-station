#nullable enable
#pragma warning disable RA0002
using System.Linq;
using Content.Client.Chat.TypingIndicator;
using Content.Client.Chat.UI;
using Content.Client.UserInterface.ControlExtensions;
using Content.Client.UserInterface.Systems.Chat;
using Content.Client.UserInterface.Systems.Chat.Widgets;
using Content.Server._Polonium.Meme;
using Content.Server._Polonium.MindTakeover;
using Content.Server.Suicide;
using Content.Shared._Polonium.Meme;
using Content.Shared.ActionBlocker;
using Content.Shared.Actions;
using Content.Shared.Alert;
using Content.Shared.Bed.Sleep;
using Content.Shared.CCVar;
using Content.Shared.Chat;
using Content.Shared.Chat.TypingIndicator;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Inventory;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Pointing;
using Content.Shared.Revolutionary;
using Content.Shared.StatusEffectNew;
using Robust.Client.GameObjects;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Meme;

/// <summary>
/// What goes on between the anomaly and the people it lives in: traces, gifts, punishments, control and the cure.
/// </summary>
[TestOf(typeof(MemeSystem))]
public sealed class MemeHostTest : MemeTestBase
{
    private static readonly ProtoId<DamageTypePrototype> Blunt = "Blunt";

    private bool IsAgent(EntityUid person)
    {
        if (!Minds.TryGetMind(person, out _, out var mind))
            return false;

        var roles = mind.MindRoleContainer.ContainedEntities.Count(role => SComp<MetaDataComponent>(role).EntityPrototype?.ID == Comp.DeepTraceRole.Id);
        Assert.That(roles, Is.LessThan(2), "The same role was given twice");
        return roles == 1;
    }

    private void Hurt(EntityUid person, float amount)
    {
        SEntMan.System<DamageableSystem>().TryChangeDamage(person, new DamageSpecifier(SProtoMan.Index(Blunt), amount), true);
    }

    private bool HasEffect(EntityUid person, EntProtoId effect)
    {
        return SEntMan.System<StatusEffectsSystem>().HasStatusEffect(person, effect);
    }

    [Test]
    public async Task AnswersLeaveATrace()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var itself = Listen(Node);
            var host = Listen(Host);
            var trace = SComp<MemeTraceComponent>(Host);

            Say(Host, "Ciężka zmiana.");
            Assert.That(trace.Growth, Is.Zero, "Talking to others deepened the trace");

            Say(Node, "Słyszysz mnie?");
            Assert.That(itself(), Is.Empty, "The thought spoke out loud");
            Say(Host, "Kto to powiedział?");
            Assert.That(trace.Growth, Is.EqualTo(Comp.ReplyGrowth));
            Assert.That(SEntMan.System<AlertsSystem>().IsShowingAlert(Host, Comp.TraceAlert), Is.False, "The host can see the trace");
            Say(Host, "Kto tu jest?");
            Assert.That(trace.Growth, Is.EqualTo(Comp.ReplyGrowth), "Talking faster deepens the trace faster");

            trace.NextReply = SGameTiming.CurTime;
            var heard = SComp<MemeHostComponent>(Host);
            heard.LastVoice = SGameTiming.CurTime - Comp.AloudReplyTime - TimeSpan.FromSeconds(1);
            Say(Host, "Podaj mi klucz.");
            Assert.That(trace.Growth, Is.EqualTo(Comp.ReplyGrowth), "Talking to others long after the voice deepened the trace");

            // There is time to find a quiet corner and whisper back.
            Comp.Archive.Clear();
            Say(Host, "Daj mi spokój.", InGameICChatType.Whisper);
            Assert.That(trace.Growth, Is.EqualTo(2 * Comp.ReplyGrowth), "A whisper to the voice isn't an answer");
            Assert.That(host().Last().ObfuscatedMessage, Is.Not.Null, "The answer wasn't an ordinary whisper");
            Assert.That(Comp.Archive.Select(memory => memory.Text), Is.EqualTo(new[] { "Daj mi spokój." }), "The anomaly didn't hear its host whisper");

            trace.NextReply = SGameTiming.CurTime;
            heard.LastVoice = SGameTiming.CurTime - Comp.WhisperReplyTime - TimeSpan.FromSeconds(1);
            Say(Host, "Nic mi nie jest.", InGameICChatType.Whisper);
            Assert.That(trace.Growth, Is.EqualTo(2 * Comp.ReplyGrowth), "Whispering to others long after the voice deepened the trace");
        });
    }

    [Test]
    public async Task TracesLeadBack()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Assert.That(System.GetIncome(Anomaly), Is.EqualTo(Comp.HostIncome));
            System.Grow(Anomaly, Comp.LightThreshold);
            Assert.That(System.GetDepth(Anomaly, Host), Is.EqualTo(MemeDepth.Light));
            Assert.That(IsAgent(Host), Is.False);

            System.Move(Anomaly, Target);
            Assert.That(System.GetIncome(Anomaly), Is.EqualTo(Comp.HostIncome + Comp.LightIncome));
            Assert.That(System.TryJump(Anomaly, Host), Is.False, "It jumped to a light trace");
            Assert.That(Use(Node, "ActionMemeTransfer", Host), Is.True);
            Assert.That(Comp.Attention, Is.EqualTo(Comp.MaxAttention - Comp.ReturnCost));

            System.Grow(Anomaly, Comp.DeepThreshold - Comp.LightThreshold);
            Assert.That(System.GetDepth(Anomaly, Host), Is.EqualTo(MemeDepth.Deep), "The growth didn't start from where it stopped");
            Assert.That(IsAgent(Host), Is.True);

            System.Move(Anomaly, Target);
            Assert.That(System.GetIncome(Anomaly), Is.EqualTo(Comp.HostIncome + Comp.DeepIncome));
            MoveTo(Host, 11);
            Assert.That(Use(Node, "ActionMemeTransfer", Host), Is.False);
            Comp.Attention = Comp.MaxAttention;
            Assert.That(System.TryJump(Anomaly, Host), Is.True);
            Assert.That(Comp.Host, Is.EqualTo(Host));
            Assert.That(Comp.Attention, Is.EqualTo(Comp.MaxAttention - Comp.JumpCost));

            SEntMan.EnsureComponent<SleepingComponent>(Host);
            Assert.That(System.GetIncome(Anomaly), Is.Zero, "Sleepers think of it");
        });
    }

    [Test]
    public async Task GiftsHaveToBeTaken()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var trace = SComp<MemeTraceComponent>(Host);

            Assert.That(Use(Node, "ActionMemePainless"), Is.True);
            Assert.That(Use(Node, "ActionMemePainless"), Is.False, "Two offers at once");
            System.AnswerOffer(Host, false);
            Assert.That((trace.Growth, Comp.Attention), Is.EqualTo((0f, Comp.MaxAttention)), "A refused gift had a price");

            Assert.That(Use(Node, "ActionMemePainless"), Is.False, "Someone who refused gets no peace");
            trace.NextOffer = SGameTiming.CurTime;
            Assert.That(Use(Node, "ActionMemePainless"), Is.True);
            System.AnswerOffer(Host, true);
            var left = Comp.MaxAttention - Cost("ActionMemePainless");
            Assert.That((trace.Growth, Comp.Attention), Is.EqualTo((Comp.GiftGrowth, left)));
            Assert.That(HasEffect(Host, "StatusEffectPainNumbness"), Is.True);

            Assert.That(Use(Node, "ActionMemeHeal"), Is.True);
            System.AnswerOffer(Host, true);
            Assert.That(trace.Growth, Is.EqualTo(Comp.GiftGrowth), "Gifts one after another deepen the trace");
            Assert.That(Comp.Attention, Is.EqualTo(left - Cost("ActionMemeHeal")));

            Comp.Attention = Cost("ActionMemeHeal") - 1f;
            Assert.That(Use(Node, "ActionMemeHeal"), Is.False, "It offered what it can't afford");
        });
    }

    [Test]
    public async Task NothingElseGivesItAway()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            void Check(EntityUid uid)
            {
                Assert.That(Server.PlayerMan.TryGetSessionByEntity(uid, out var session), Is.True);
                var looc = new InGameOocMessageAttemptEvent(session!, InGameOOCChatType.Looc);
                SEntMan.EventBus.RaiseLocalEvent(uid, ref looc, true);
                Assert.That(looc.Cancelled, Is.True, "People around can read its LOOC");

                var point = new PointAttemptEvent(uid);
                SEntMan.EventBus.RaiseLocalEvent(uid, ref point);
                Assert.That(point.Cancelled, Is.True, "It points at things");
            }

            Check(Node);
            Assert.That(SEntMan.System<ActionBlockerSystem>().CanInteract(Node, Witness), Is.False);
            var mask = SComp<MetaDataComponent>(Node).VisibilityMask;
            Assert.That(SComp<EyeComponent>(Host).VisibilityMask & mask, Is.Not.EqualTo(mask), "The server sends the anomaly to its host");
            Assert.That(SComp<EyeComponent>(Node).VisibilityMask & mask, Is.EqualTo(mask), "The anomaly isn't sent to its own player");

            Assert.That(System.TakeControl(Anomaly, Host), Is.True);
            Check(SComp<MindTakeoverComponent>(Host).Captive);
        });
    }

    [Test]
    public async Task TypingInAHeadShowsNothing([Values] bool anomaly)
    {
        await Setup();
        var typist = anomaly ? Node : Host;
        await Server.WaitPost(() => Minds.SetUserId(Minds.GetMind(typist)!.Value, ServerSession!.UserId));
        await RunTicksSync(20);
        var bubble = false;
        await Client.WaitPost(() =>
        {
            var typing = CEntMan.System<TypingIndicatorSystem>();
            typing.ClientChangedChatFocus(true);
            typing.ClientChangedChatText();

            Client.CfgMan.SetCVar(CCVars.ChatTypingPreviewEnabled, true);
            var chat = Client.ResolveDependency<IUserInterfaceManager>().GetUIController<ChatUIController>();
            var screen = new LayoutContainer();
            chat.SetSpeechBubbleRoot(screen);
            var box = new ChatBox();
            box.ChatInput.Input.Text = "Cisza";
            chat.UpdateTypingPreview(box);
            bubble = screen.GetControlOfType<PreviewBubble>().Count > 0;
            chat.ClearTypingPreview();
        });
        await RunTicksSync(10);

        await Server.WaitAssertion(() =>
        {
            SEntMan.System<SharedAppearanceSystem>().TryGetData<TypingIndicatorState>(typist, TypingIndicatorVisuals.State, out var state);
            Assert.That(state, Is.EqualTo(anomaly ? TypingIndicatorState.None : TypingIndicatorState.Typing));
            Assert.That(bubble, Is.EqualTo(!anomaly));
        });
    }

    [Test]
    public async Task PunishmentsStopTheHost()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Assert.That(Use(Node, "ActionMemeSpasm"), Is.True);
            Assert.That(Comp.Attention, Is.EqualTo(Comp.MaxAttention - Cost("ActionMemeSpasm")));
            Assert.That(HasEffect(Host, "StatusEffectMemeSpasm"), Is.True);

            Assert.That(Use(Node, "ActionMemeStupor"), Is.True);
            Assert.That(Comp.Attention, Is.EqualTo(Comp.MaxAttention - Cost("ActionMemeSpasm") - Cost("ActionMemeStupor")));
            var host = Listen(Host);
            Say(Host, "Pomocy!");
            Assert.That(host(), Is.Empty, "A host in stupor can speak");
            Assert.That(Use(Node, "ActionMemeBorrowMouth"), Is.False);

            Assert.That(SComp<MemeTraceComponent>(Host).Growth, Is.Zero, "Fear left a trace");
            Comp.Attention = 0f;
            Assert.That(Use(Node, "ActionMemeStupor"), Is.False, "It punished without attention");
        });
        await RunSeconds((float) Comp.StuporTime.TotalSeconds + 1f);
        await Server.WaitAssertion(() => Assert.That(HasEffect(Host, "StatusEffectMemeStupor"), Is.False));
    }

    [Test]
    public async Task TheMouthSpeaksTheWayItWasMeant()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var host = Listen(Host);
            Say(Node, "macha ręką", InGameICChatType.Emote);
            Assert.That(SComp<MemeHostComponent>(Host).Revealed, Is.False, "A gesture became a voice");

            Assert.That(Use(Node, "ActionMemeBorrowMouth"), Is.True);
            Say(Node, "macha ręką", InGameICChatType.Emote);
            Assert.That(host(), Is.Empty, "A gesture was said out loud");
            Say(Node, "Nikomu nie mów.", InGameICChatType.Whisper);
            Assert.That(host().Single().ObfuscatedMessage, Is.Not.Null, "The mouth turned a whisper into a shout");

            SEntMan.System<InventorySystem>().SpawnItemInSlot(Host, "ears", "ClothingHeadsetGrey", true, true);
            Comp.BorrowMouth = true;
            Say(Node, "; Halo, stacja.");
            // The headset takes the channel out of the event once it has sent the words.
            var radio = host().Last();
            Assert.That(radio.Message, Is.EqualTo("Halo, stacja."));
            Assert.That(radio.ObfuscatedMessage, Is.Not.Null, "The mouth can't use the radio");
        });
    }

    [Test]
    public async Task ASleepingHostHearsNothing()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var sleeping = SEntMan.EnsureComponent<SleepingComponent>(Host);
            Say(Node, "Słyszysz mnie?");
            Assert.That(SComp<MemeHostComponent>(Host).LastVoice, Is.Null);
            SEntMan.RemoveComponent(Host, sleeping);
            Say(Node, "Słyszysz mnie?");
            Assert.That(SComp<MemeHostComponent>(Host).LastVoice, Is.Not.Null);
        });
    }

    [Test]
    public async Task AShieldStopsItInsideTheHead()
    {
        await Setup();
        EntityUid owner = default;
        await Server.WaitAssertion(() =>
        {
            owner = Minds.GetMind(Host)!.Value;
            System.Grow(Anomaly, Comp.LightThreshold);
            Shield(Host);
            Say(Node, "Słyszysz mnie?");
            Say(Host, "Słyszę.", InGameICChatType.Whisper);
            Assert.That(Use(Node, "ActionMemeRoot"), Is.False);
            Assert.That(Use(Node, "ActionMemePainless"), Is.True);
            System.AnswerOffer(Host, true);
            Assert.That(HasEffect(Host, "StatusEffectPainNumbness"), Is.True);
            Assert.That(SComp<MemeTraceComponent>(Host).Growth, Is.EqualTo(Comp.LightThreshold), "The trace grows under a shield");
            Assert.That(Use(Node, "ActionMemeSpasm"), Is.True, "A shield stops punishments");
        });

        await Server.WaitAssertion(() =>
        {
            System.Move(Anomaly, Target);
            System.Grow(Anomaly, Comp.DeepThreshold);
            owner = Minds.GetMind(Target)!.Value;
            Comp.Attention = Comp.MaxAttention;
            Assert.That(Use(Node, "ActionMemeTakeControl"), Is.True);
            Shield(Target);
            Assert.That(Comp.Controlling, Is.False, "A shield doesn't throw it out of the body");
            Assert.That(Minds.GetMind(Target), Is.EqualTo(owner));
        });
        await RunTicksSync(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Use(Node, "ActionMemeTakeControl"), Is.False, "It takes over a shielded body");
            Assert.That(Comp.Host, Is.EqualTo(Target));
        });
    }

    [Test]
    public async Task ATakenBodyIsNotItsOwn()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var owner = Minds.GetMind(Host)!.Value;
            var actions = SEntMan.System<SharedActionsSystem>();
            SEntMan.System<ActionContainerSystem>().AddAction(owner, "ActionKnock");
            bool Knows(EntityUid uid) => actions.GetActions(uid).Any(action => SComp<MetaDataComponent>(action).EntityPrototype?.ID == "ActionKnock");
            Assert.That(Knows(Host), Is.True);

            Assert.That(System.TakeControl(Anomaly, Host), Is.True);
            Assert.That(Knows(SComp<MindTakeoverComponent>(Host).Captive), Is.False, "The trapped mind casts spells");
            Assert.That(Knows(Host), Is.False);

            Assert.That(SEntMan.System<SuicideSystem>().Suicide(Host), Is.False);
            Assert.That(SEntMan.System<MobStateSystem>().IsAlive(Host), Is.True, "It killed the owner of the body");
            Assert.That(Comp.Controlling, Is.True);

            var convert = new AttemptConvertRevolutionaryEvent();
            SEntMan.EventBus.RaiseLocalEvent(Host, ref convert);
            Assert.That(convert.Cancelled, Is.True, "The anomaly became a revolutionary");

            System.ReleaseControl(Anomaly);
            Assert.That(Knows(Host), Is.True, "The spell was lost with the body");
        });
    }

    [Test]
    public async Task NobodyNearbyIsSentWhereItIs([Values] bool driver)
    {
        await Setup();
        await Server.WaitPost(() =>
        {
            Server.CfgMan.SetCVar(CVars.NetPVS, true);
            Minds.SetUserId(Minds.GetMind(driver ? Node : Witness)!.Value, ServerSession!.UserId);
            System.Grow(Anomaly, Comp.DeepThreshold);
            Assert.That(System.TakeControl(Anomaly, Host), Is.True);
        });
        await RunTicksSync(30);

        NetEntity host = default, node = default, captive = default, release = default;
        await Server.WaitPost(() =>
        {
            var comp = SComp<MemeHostComponent>(Host);
            (host, node) = (SEntMan.GetNetEntity(Host), SEntMan.GetNetEntity(Node));
            (captive, release) = (SEntMan.GetNetEntity(SComp<MindTakeoverComponent>(Host).Captive), SEntMan.GetNetEntity(comp.ReleaseActionEntity!.Value));
        });
        await Client.WaitAssertion(() =>
        {
            Assert.That(CEntMan.TryGetEntity(host, out var body), Is.True, "The host isn't in sight");
            foreach (var secret in new[] { node, captive, release })
                Assert.That(CEntMan.TryGetEntity(secret, out _), Is.EqualTo(driver));

            if (driver)
                Assert.That(CEntMan.GetComponent<SpriteComponent>(CEntMan.GetEntity(node)).Visible, Is.False, "The portrait shows in the world");

            var containers = CEntMan.GetComponent<ContainerManagerComponent>(body!.Value).Containers;
            Assert.That(containers.Keys.Where(id => id.Contains("meme")), Is.Empty, "The body has a place that others don't");
            Assert.That(containers.Values.SelectMany(container => container.PvsDetachedEntities), Is.Empty, "The body holds something the client isn't sent");
        });
        await Server.WaitPost(() => Server.CfgMan.SetCVar(CVars.NetPVS, false));
    }

    [Test]
    public async Task ItDrivesTheBodyUntilItIsThrownOut()
    {
        await Setup();
        EntityUid Mind(EntityUid uid) => SComp<MindContainerComponent>(uid).Mind!.Value;
        EntityUid owner = default;
        EntityUid meme = default;

        await Server.WaitAssertion(() =>
        {
            (owner, meme) = (Mind(Host), Mind(Node));
            Assert.That(Use(Node, "ActionMemeTakeControl"), Is.False, "It drives a body without a deep trace");
            System.Grow(Anomaly, Comp.DeepThreshold);
            Assert.That(Use(Node, "ActionMemeTakeControl"), Is.True);
            Assert.That(Comp.Attention, Is.EqualTo(Comp.MaxAttention - Cost("ActionMemeTakeControl")));
            Assert.That(Mind(Host), Is.EqualTo(meme));
            Assert.That(IsAgent(Host), Is.False, "The anomaly became its own agent");

            var captive = SComp<MindTakeoverComponent>(Host).Captive;
            Assert.That(Mind(captive), Is.EqualTo(owner));
            Assert.That(IsAgent(captive), Is.True, "The owner lost their role while locked in");
            var host = Listen(Host);
            Say(captive, "Oddaj mi ciało!");
            Say(Host, "Wszystko w porządku.");
            Assert.That(host().Select(ev => ev.Message), Is.EqualTo(new[] { "Wszystko w porządku." }));

            var end = Comp.ControlEnd;
            Assert.That(Use(captive, "ActionMemeResist"), Is.True);
            Assert.That(Comp.ControlEnd, Is.EqualTo(end - Comp.ResistTime));

            Assert.That(Use(Host, "ActionMemeReleaseControl"), Is.True);
            Assert.That((Mind(Host), Mind(Node)), Is.EqualTo((owner, meme)));
            Assert.That(IsAgent(Host), Is.True, "The owner came back without their role");
        });

        // Pain throws it out.
        await RunTicksSync(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(System.TakeControl(Anomaly, Host), Is.True);
            Hurt(Host, Comp.ControlBreakDamage);
        });
        await RunTicksSync(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Comp.Controlling, Is.False);
            Assert.That((Mind(Host), Mind(Node)), Is.EqualTo((owner, meme)));
        });

        // So does time.
        await RunTicksSync(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(System.TakeControl(Anomaly, Host), Is.True);
            Comp.ControlEnd = SGameTiming.CurTime;
        });
        await RunTicksSync(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That((Mind(Host), Mind(Node)), Is.EqualTo((owner, meme)));
        });

        // The body is gone in the middle of it all.
        await RunTicksSync(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(System.TakeControl(Anomaly, Host), Is.True);
            SEntMan.DeleteEntity(Host);
        });
        await RunTicksSync(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(Node), Is.False, "It had nowhere to go");
            Assert.That(SEntMan.EntityExists(owner), Is.True, "The host's mind is lost");
        });
    }

    [Test]
    public async Task TheMedicineCuresTracesStepByStep()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            System.Grow(Anomaly, Comp.DeepThreshold);
            System.Move(Anomaly, Target);
            System.Grow(Anomaly, Comp.LightThreshold);
            System.Move(Anomaly, Witness);
            Inject(Host, Comp.LightCureDose);
            Inject(Target, Comp.LightCureDose);
        });
        await RunSeconds(25);
        await Server.WaitAssertion(() =>
        {
            Assert.That(System.GetDepth(Anomaly, Target), Is.EqualTo(MemeDepth.None), "Ten units left a light trace");
            Assert.That(System.GetDepth(Anomaly, Host), Is.EqualTo(MemeDepth.Deep), "Ten units removed a deep trace");
            Inject(Host, Comp.DeepCureDose - Comp.LightCureDose);
        });
        await RunSeconds(25);
        await Server.WaitAssertion(() =>
        {
            Assert.That(System.GetDepth(Anomaly, Host), Is.EqualTo(MemeDepth.None), "The doses didn't add up");
            Assert.That(IsAgent(Host), Is.False);
            Assert.That(Comp.Host, Is.EqualTo(Witness));
        });
    }

    [Test]
    public async Task ABottleOfMedicineDrivesItOut()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Comp.Attention = Comp.ExpelDose * Comp.BurnPerUnit;
            Inject(Host, Comp.ExpelDose + 1f);
        });
        await RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Comp.Silenced, Is.True);
            foreach (var action in new[] { "ActionMemeSpasm", "ActionMemeStupor", "ActionMemeBorrowMouth" })
                Assert.That(Use(Node, action), Is.False, $"{action} works on a treated host");

            Say(Node, "Słyszysz mnie?");
            Assert.That(SComp<MemeHostComponent>(Host).Revealed, Is.False, "A treated host hears the voice");
            Assert.That(Comp.Host, Is.EqualTo(Host));
        });
        await RunSeconds(25);
        await Server.WaitAssertion(() => Assert.That(SEntMan.EntityExists(Node), Is.False, "It stayed without any attention left"));
    }

    [Test]
    public async Task AttentionShieldsItFromTheMedicine()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            const float bottle = 30f;
            var host = SEntity<MemeTraceComponent>(Host);
            System.Treat(host, bottle);
            Assert.That(Comp.Attention, Is.EqualTo(Comp.MaxAttention - bottle * Comp.BurnPerUnit));
            Assert.That(Comp.Host, Is.EqualTo(Host), "One bottle drove out an anomaly that had saved up");
            System.Treat(host, bottle);
            Assert.That(Comp.Host, Is.Null);
        });
    }

    [Test]
    public async Task DozingFromTheMedicineGivesItAway([Values] bool treated)
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            System.Grow(Anomaly, Comp.LightThreshold);
            System.Move(Anomaly, Target);
            var said = Listen(Host);
            var healthy = Listen(Witness);
            if (treated)
                System.Treat(SEntity<MemeTraceComponent>(Host), 1f);

            var sleeping = SEntMan.System<SleepingSystem>();
            Assert.That(sleeping.TrySleeping(Host), Is.True);
            Assert.That(sleeping.TrySleeping(Witness), Is.True);
            Assert.That(healthy(), Is.Empty);
            if (treated)
                Assert.That(NobodysWords(), Does.Contain(said().Single().Message));
            else
                Assert.That(said(), Is.Empty, "Ordinary sleep gave it away");
        });
    }
}
