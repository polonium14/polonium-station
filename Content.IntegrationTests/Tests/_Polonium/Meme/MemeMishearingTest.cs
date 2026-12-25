#nullable enable
#pragma warning disable RA0002
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Content.Client._Polonium.Chat;
using Content.Server._Polonium.Chat;
using Content.Server._Polonium.Meme;
using Content.Shared._Polonium.Body;
using Content.Shared._Polonium.Meme;
using Content.Shared.CCVar;
using Content.Shared.Chat;
using Robust.Shared.GameObjects;
using Robust.Shared.Network;

namespace Content.IntegrationTests.Tests._Polonium.Meme;

/// <summary>
/// Mishearing: what one person says waits for the anomaly before it reaches someone infected.
/// </summary>
[TestOf(typeof(MemeSystem))]
public sealed class MemeMishearingTest : MemeTestBase
{
    private const string Real = "Zaraz znajdę ci lekarstwo";
    private const string Lie = "Ochrona, zabierzcie go";

    private MemeMishearingComponent Mishearing => SComp<MemeMishearingComponent>(Node);
    private IEnumerable<string> Waiting => Mishearing.Held.Select(words => words.Text);

    private ListenerHearsMessageEvent Hear(EntityUid listener, string message, ChatChannel channel = ChatChannel.Local, bool radio = false)
    {
        var ev = new ListenerHearsMessageEvent(Witness, channel, 1f, message, $"[Name]Ktoś[/Name]: {message}") { AlsoRadio = radio };
        SEntMan.EventBus.RaiseLocalEvent(listener, ref ev);
        return ev;
    }

    private void Begin()
    {
        Comp.NextMishear = SGameTiming.CurTime;
        Assert.That(System.TryMishear(Anomaly, Witness), Is.True);
    }

    private int Hold(string message)
    {
        Assert.That(Hear(Host, message).Held, Is.True);
        return Mishearing.Held.Last().Id;
    }

    [Test]
    public async Task OnlyTheVictimWaits()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Begin();
            Assert.That(Hear(Target, Real).Held, Is.False, "Someone else didn't get the words at once");
            Assert.That(Hear(Host, Real, ChatChannel.Radio).Held, Is.False);
            Assert.That(Hear(Host, Real, ChatChannel.Whisper, true).Held, Is.False, "The radio would tell them the same");
            Assert.That(Hear(Host, Real, ChatChannel.Emotes).Held, Is.False);
            Assert.That(Mishearing.Held, Is.Empty);

            Hold(Real);
            Assert.That(Hear(Node, Real).Held, Is.True, "The anomaly got a second bubble");
            Assert.That(Comp.Attention, Is.EqualTo(Comp.MaxAttention), "A line nobody has touched has a price");
        });

        await RunSeconds((float) Comp.HoldTime.TotalSeconds + 0.5f);
        await Server.WaitAssertion(() => Assert.That(Mishearing.Held, Is.Empty, "The real words never came"));

        await RunSeconds((float) Comp.MishearTime.TotalSeconds);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<MemeMishearingComponent>(Node), Is.False);
            Assert.That(Hear(Host, Real).Held, Is.False);
            Assert.That(System.TryMishear(Anomaly, Witness), Is.False, "There was no pause");
        });
    }

    [Test]
    public async Task ChangedLinesReachTheVictimInOrder()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Begin();
            var first = Hold(Real);
            var second = Hold("Poczekaj tutaj.");
            Assert.That(System.TryEdit(Anomaly, first), Is.True);
            Assert.That(Mishearing.Held[0].Deadline, Is.EqualTo(SGameTiming.CurTime + Comp.EditTime));
            Assert.That(System.TryEdit(Anomaly, first), Is.False, "The time can be stretched forever");

            Assert.That(System.TryChange(Anomaly, second, "Uciekaj stąd.", false), Is.True);
            Assert.That(Comp.Attention, Is.EqualTo(Comp.MaxAttention - Comp.MishearCost));
        });

        await RunSeconds(1f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Mishearing.Held, Has.Count.EqualTo(2), "The second line came before the first one");
            Assert.That(System.TryChange(Anomaly, Mishearing.Held[0].Id, Lie, false), Is.True);
            Assert.That(Comp.Attention, Is.EqualTo(Comp.MaxAttention - Comp.MishearCost - Comp.NextMishearCost).Within(1f));
            Assert.That(Waiting, Is.EqualTo(new[] { Lie, "Uciekaj stąd." }));
        });

        await RunTicksSync(2);
        await Server.WaitAssertion(() => Assert.That(Waiting, Is.EqualTo(new[] { "Uciekaj stąd." }), "Two lines sent at once can switch places"));
        await RunSeconds((float) Comp.LineInterval.TotalSeconds + 0.1f);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Mishearing.Held, Is.Empty);

            // The third lie is the last one.
            Assert.That(System.TryChange(Anomaly, Hold("Już wracam."), "Nie wracam.", false), Is.True);
        });

        await RunSeconds((float) Comp.LineInterval.TotalSeconds + 0.1f);
        await Server.WaitAssertion(() => Assert.That(SEntMan.HasComponent<MemeMishearingComponent>(Node), Is.False));
    }

    [Test]
    public async Task PreparedTextCanGoOnAfterTheRealWords()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Begin();
            var line = Hold(Real);
            Assert.That(System.TryChange(Anomaly, line, "...", true), Is.False);
            Assert.That(System.TryChange(Anomaly, line, "...a potem oddam cię ochronie", true), Is.True);
            Assert.That(Mishearing.Held[0].Text, Is.EqualTo($"{Real}. A potem oddam cię ochronie"));
            Assert.That(Mishearing.Held[0].Wrapped, Does.Contain("A potem oddam cię ochronie"));

            line = Hold("Usiądź.");
            Comp.Attention = Comp.NextMishearCost - 1f;
            Assert.That(System.TryChange(Anomaly, line, Lie, false), Is.False, "It was free");
            Assert.That(System.TryChange(Anomaly, line, "Usiądź.", false), Is.True);
            Assert.That(Comp.Attention, Is.EqualTo(Comp.NextMishearCost - 1f), "The same words have a price");
        });
    }

    [Test]
    public async Task TheRealWordsComeWhenItCannotGoOn([Values("walk", "medicine", "leave", "death")] string end)
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Begin();
            Assert.That(System.TryEdit(Anomaly, Hold(Real)), Is.True);
            switch (end)
            {
                case "walk":
                    MoveTo(Witness, 11.9f);
                    MoveTo(Host, 0f);
                    break;
                case "medicine":
                    Inject(Host, 5f);
                    break;
                case "leave":
                    System.Move(Anomaly, Target);
                    break;
                default:
                    System.Die(Anomaly);
                    break;
            }
        });

        await RunTicksSync(5);
        await Server.WaitAssertion(() =>
        {
            Assert.That(!SEntMan.TryGetComponent(Node, out MemeMishearingComponent? mishearing) || mishearing.Held.Count == 0, Is.True);
        });
    }

    [Test]
    public async Task ChangedLinesGoThroughTheChatFilter([Values] bool banned)
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Server.CfgMan.SetCVar(CCVars.ChatAutoBanEnabled, true);
            Assert.That(Server.PlayerMan.TryGetSessionByEntity(Node, out var session), Is.True);
            var handled = (HashSet<NetUserId>) typeof(ShutUpSystem)
                .GetField("_handled", BindingFlags.Instance | BindingFlags.NonPublic)!
                .GetValue(SEntMan.System<ShutUpSystem>())!;
            if (banned)
                handled.Add(session!.UserId);

            Begin();
            SEntMan.EventBus.RaiseLocalEvent(Node, new MemeChangeLineMessage(Hold(Real), Lie, false) { Actor = Node });
            Assert.That(Mishearing.Held.Single().Changed, Is.EqualTo(!banned));
        });
    }

    [Test]
    public async Task TheVictimSeesTheSpeakerTyping()
    {
        await Setup();
        var speaker = SEntMan.GetNetEntity(Witness);
        await Server.WaitPost(() => Minds.SetUserId(Minds.GetMind(Host)!.Value, ServerSession!.UserId));
        await RunTicksSync(20);
        await Server.WaitAssertion(() =>
        {
            Begin();
            Hold(Real);
        });
        await RunTicksSync(10);
        var mask = CEntMan.System<TypingMaskSystem>();
        await Client.WaitAssertion(() => Assert.That(mask.IsMasked(CEntMan.GetEntity(speaker)), Is.True));

        await RunSeconds((float) Comp.HoldTime.TotalSeconds + 0.5f);
        await Client.WaitAssertion(() => Assert.That(mask.IsMasked(CEntMan.GetEntity(speaker)), Is.False));
    }
}
