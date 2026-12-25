#nullable enable
#pragma warning disable RA0002
using System.Linq;
using Content.Server._Polonium.Body;
using Content.Server._Polonium.Meme;
using Content.Shared._Polonium.Body;
using Content.Shared._Polonium.Meme;
using Content.Shared.Bed.Sleep;
using Content.Shared.Chat;
using Content.Shared.Implants;
using Robust.Client.GameObjects;
using Robust.Client.Input;
using Robust.Shared.GameObjects;
using Robust.Shared.Input;

namespace Content.IntegrationTests.Tests._Polonium.Meme;

/// <summary>
/// Overheard phrases: only the chosen listener hears them, three open the way into their head.
/// </summary>
[TestOf(typeof(MemeSystem))]
public sealed class MemePhrasesTest : MemeTestBase
{
    private const string Secret = "Kapitan był w nocy w kostnicy";

    private string Hears(EntityUid listener, string message, EntityUid source, float distance = 1f, ChatChannel channel = ChatChannel.Local)
    {
        var ev = new ListenerHearsMessageEvent(source, channel, distance, message, $"[Name]Ktoś[/Name]: {message}");
        SEntMan.EventBus.RaiseLocalEvent(listener, ref ev);
        Assert.That(ev.WrappedMessage, Does.EndWith(ev.Message), "The bubble and the chat show different words");
        return ev.Message;
    }

    private int Remember(string text)
    {
        System.Remember(Anomaly, "Marek", text);
        return Comp.Archive.Last().Id;
    }

    private void Order(string text, EntityUid listener, EntityUid speaker)
    {
        Comp.NextPhrase = SGameTiming.CurTime;
        Assert.That(System.TryOrder(Anomaly, Remember(text), listener, speaker, out var reason), Is.True, reason.Id);
    }

    private void OpenTarget()
    {
        for (var i = 0; i < Comp.PhrasesToOpen; i++)
        {
            Order($"{Secret} numer {i}", Target, Host);
            Hears(Target, "Cześć", Host);
        }
    }

    [Test]
    public async Task OnlyTheChosenOneHearsThePhrase()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            Order(Secret, Target, Witness);
            Assert.That(Comp.Attention, Is.EqualTo(Comp.MaxAttention), "An order is paid for only when it is heard");

            Assert.That(Hears(Host, "Masz bandaże?", Witness), Is.EqualTo("Masz bandaże?"));
            Assert.That(Hears(Target, "Masz bandaże?", Host), Is.EqualTo("Masz bandaże?"), "The phrase waited for someone else");
            Assert.That(Hears(Target, "Masz bandaże?", Witness, channel: ChatChannel.Radio), Is.EqualTo("Masz bandaże?"));
            Assert.That(Hears(Target, "Masz bandaże?", Witness, 4f, ChatChannel.Whisper), Is.EqualTo("Masz bandaże?"));

            var radio = new ListenerHearsMessageEvent(Witness, ChatChannel.Whisper, 1f, "Masz bandaże?", "Masz bandaże?") { AlsoRadio = true };
            SEntMan.EventBus.RaiseLocalEvent(Target, ref radio);
            Assert.That(radio.Message, Is.EqualTo("Masz bandaże?"), "The same words from the radio would give the phrase away");

            Assert.That(Hears(Target, "Masz bandaże?", Witness), Is.EqualTo($"Masz bandaże? {Secret}"));
            Assert.That(Comp.Attention, Is.EqualTo(Comp.MaxAttention - Comp.PhraseCost));
            Assert.That(Comp.Archive, Is.Empty, "A used phrase stayed in the memory");
            Assert.That(Hears(Target, "I maść.", Witness), Is.EqualTo("I maść."), "The phrase was heard twice");

            Assert.That(System.TryOrder(Anomaly, Remember("Mam trzy nowe słowa"), Target, Host, out var reason), Is.False);
            Assert.That(reason.Id, Is.EqualTo("meme-phrase-too-soon"));
        });
    }

    [Test]
    public async Task AClickPicksWhoHearsIt()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var ui = SEntMan.System<SharedUserInterfaceSystem>();
            System.Click(Anomaly, Target);
            Assert.That(Comp.Order, Is.Null);
            Assert.That(ui.IsUiOpen(Node, MemeUiKey.Phrases), Is.True, "It wasn't asked for a phrase");

            // Without a speaker the first person to talk will do, but not a machine and not the listener.
            System.Pick(Anomaly, Remember(Secret));
            System.Click(Anomaly, Target);
            Assert.That(Comp.Order?.Listener, Is.EqualTo(Target));
            var mindless = SSpawnAtPosition("MobHuman", SComp<TransformComponent>(Witness).Coordinates);
            Assert.That(Hears(Target, "Cześć.", mindless), Is.EqualTo("Cześć."));
            Assert.That(Hears(Target, "Cześć.", Target), Is.EqualTo("Cześć."), "They heard it in their own words");
            Assert.That(Hears(Witness, "Cześć.", Host), Is.EqualTo("Cześć."));
            Assert.That(Hears(Target, "Cześć.", Witness), Is.EqualTo($"Cześć. {Secret}"));

            // The phrase is gone from the memory, so the same click asks for a new one.
            Comp.NextPhrase = SGameTiming.CurTime;
            System.Click(Anomaly, Target);
            Assert.That(Comp.Order, Is.Null);

            System.Pick(Anomaly, Remember(Secret), Witness);
            System.Click(Anomaly, Witness);
            Assert.That(Comp.Order, Is.Null, "The speaker would hear it in their own words");
            System.Click(Anomaly, Target);
            Assert.That(Hears(Target, "Cześć.", Host), Is.EqualTo("Cześć."), "Someone else's words were picked");
            Assert.That(Hears(Target, "Cześć.", Witness), Is.EqualTo($"Cześć. {Secret}"));
        });
    }

    [Test]
    public async Task ClicksComeFromTheClient()
    {
        await Setup();
        await Server.WaitPost(() =>
        {
            Minds.SetUserId(Comp.Mind!.Value, ServerSession!.UserId);
            System.Pick(Anomaly, Remember(Secret));
        });
        await RunTicksSync(20);
        // People can be dragged, so the click is sent only once the button is up again.
        foreach (var state in new[] { BoundKeyState.Down, BoundKeyState.Up })
        {
            await Client.WaitPost(() =>
            {
                var person = CEntMan.GetEntity(SEntMan.GetNetEntity(Target));
                var function = Client.Resolve<IInputManager>().NetworkBindMap.KeyFunctionID(EngineKeyFunctions.Use);
                var message = new ClientFullInputCmdMessage(CGameTiming.CurTick, CGameTiming.TickFraction, function)
                {
                    State = state,
                    Coordinates = CEntMan.GetComponent<TransformComponent>(person).Coordinates,
                    Uid = person,
                };
                CEntMan.System<InputSystem>().HandleInputCommand(Client.Session, EngineKeyFunctions.Use, message);
            });
            await RunTicksSync(5);
        }

        await Server.WaitAssertion(() => Assert.That(Comp.Order?.Listener, Is.EqualTo(Target)));
    }

    [Test]
    public async Task ThreePhrasesOpenTheWay()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var said = Listen(Host);
            var others = Listen(Target);

            Assert.That(Use(Node, "ActionMemeTransfer", Target), Is.False, "The mind was open from the start");
            OpenTarget();
            var attention = Comp.Attention;
            Assert.That(Use(Node, "ActionMemeTransfer", Witness), Is.False);
            Assert.That(Use(Node, "ActionMemeTransfer", Target), Is.True);

            Assert.That(Comp.Host, Is.EqualTo(Target));
            Assert.That(Comp.Attention, Is.EqualTo(attention - Comp.TransferCost));
            Assert.That(SEntMan.HasComponent<MemeHostComponent>(Host), Is.False);
            Assert.That(SEntMan.HasComponent<MemeTraceComponent>(Host), Is.False, "Silent hosts keep no trace");
            Assert.That(SEntMan.HasComponent<MemeListenerComponent>(Target), Is.False);
            Assert.That(SEntMan.System<SharedTransformSystem>().GetParentUid(Node), Is.EqualTo(Target));

            var whisper = said().Single();
            Assert.That(NobodysWords(), Does.Contain(whisper.Message), "The chat changed the whisper");
            Assert.That(whisper.ObfuscatedMessage, Is.Not.Null, "It was meant to be a whisper");
            Assert.That(others(), Is.Empty, "The new host gave themselves away");
        });
    }

    [Test]
    public async Task EveryoneHasToSeeEachOther()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var phrase = Remember(Secret);
            MoveTo(Witness, 1 + Comp.PhraseRange + 1);
            Assert.That(System.TryOrder(Anomaly, phrase, Witness, Host, out var far), Is.False);
            Assert.That(far.Id, Is.EqualTo("meme-phrase-apart"));

            MoveTo(Witness, 5);
            Assert.That(System.TryOrder(Anomaly, phrase, Witness, Host, out var near), Is.True, near.Id);

            // The host walks away, the listener stays next to someone who talks.
            Assert.That(System.TryOrder(Anomaly, phrase, Witness, null, out _), Is.True);
            MoveTo(Target, 11);
            MoveTo(Witness, 10);
            Assert.That(Hears(Witness, "Cześć.", Target), Is.EqualTo("Cześć."), "They heard it without the anomaly around");
            Assert.That(SEntMan.HasComponent<MemeListenerComponent>(Witness), Is.False);

            MoveTo(Target, 2);
            MoveTo(Witness, 5);
            Assert.That(System.TryOrder(Anomaly, phrase, Witness, Host, out _), Is.True);
        });

        // The speaker goes on talking from behind a wall.
        await SpawnAtPosition("WallSolid", new Robust.Shared.Map.EntityCoordinates(Grid, new System.Numerics.Vector2(4.5f, 0.5f)));
        await RunTicksSync(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Hears(Witness, "Cześć.", Host), Is.EqualTo("Cześć."));
            Assert.That(Comp.Order, Is.Not.Null);
            Assert.That(System.TryOrder(Anomaly, Comp.Order!.Memory, Witness, Host, out var walled), Is.False);
            Assert.That(walled.Id, Is.EqualTo("meme-phrase-apart"));

            Comp.Order = Comp.Order with { End = SGameTiming.CurTime };
        });
        await RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(Comp.Order, Is.Null, "The order never ran out");
            Assert.That(Comp.Attention, Is.EqualTo(Comp.MaxAttention));
        });
    }

    [Test]
    public async Task SomeHeadsAreClosed()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            var phrase = Remember(Secret);
            Assert.That(System.CanEnter(Anomaly, Target, out _), Is.True);
            Shield(Target);
            Assert.That(System.CanEnter(Anomaly, Target, out var shielded), Is.False);
            Assert.That(shielded.Id, Is.EqualTo("meme-target-shielded"));
            Assert.That(System.TryOrder(Anomaly, phrase, Target, Host, out var closed), Is.False, "A mindshield lets phrases in");
            Assert.That(closed.Id, Is.EqualTo("meme-target-shielded"));

            SEntMan.System<SharedSubdermalImplantSystem>().AddImplant(Witness, "FakeMindShieldImplant");
            Assert.That(System.CanEnter(Anomaly, Witness, out _), Is.True, "A fake mindshield protects");

            SEntMan.EnsureComponent<HearingLossComponent>(Witness).Deaf = true;
            Assert.That(System.TryOrder(Anomaly, phrase, Witness, Host, out _), Is.False, "The deaf hear phrases");
            SComp<HearingLossComponent>(Witness).Deaf = false;
            Assert.That(System.TryOrder(Anomaly, phrase, Witness, Host, out _), Is.True);

            SEntMan.EnsureComponent<SleepingComponent>(Witness);
            Assert.That(System.TryOrder(Anomaly, phrase, Witness, Host, out _), Is.False, "Sleepers hear phrases");
        });
    }

    [Test]
    public async Task GhostsNearbyStayUnnoticed()
    {
        await Setup();
        var ghost = await Server.AddDummySession("ghost");
        await RunTicksSync(10);
        await Server.WaitPost(() =>
        {
            GiveMind(SSpawnAtPosition("MobObserver", SComp<TransformComponent>(Witness).Coordinates), "Dead Observer", ghost);
            SEntMan.System<SharedUserInterfaceSystem>().TryOpenUi(Node, MemeUiKey.Phrases, Node);
        });
        await RunSeconds(2);
        await Server.WaitAssertion(() =>
        {
            var state = (MemePhrasesState) SComp<UserInterfaceComponent>(Node).States[MemeUiKey.Phrases];
            Assert.That(state.Neighbours.Select(person => person.Entity), Is.EquivalentTo(new[] { Host, Target, Witness }.Select(uid => SEntMan.GetNetEntity(uid))));
        });
    }

    [Test]
    public async Task ListenersForgetAwayFromTheHost()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            OpenTarget();
            SComp<MemeListenerComponent>(Target).ForgetAt = SGameTiming.CurTime;
        });
        await RunTicksSync(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SComp<MemeListenerComponent>(Target).Heard, Is.EqualTo(Comp.PhrasesToOpen), "They forgot it right next to the host");
            MoveTo(Target, 1 + Comp.PhraseRange + 1);
        });
        await RunTicksSync(2);
        await Server.WaitAssertion(() => SComp<MemeListenerComponent>(Target).ForgetAt = SGameTiming.CurTime);
        await RunTicksSync(2);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<MemeListenerComponent>(Target), Is.False);
            MoveTo(Target, 2);
            Assert.That(Use(Node, "ActionMemeTransfer", Target), Is.False);
        });
    }

    [Test]
    public async Task ItRemembersRealPhrasesOnly()
    {
        await Setup();
        await Server.WaitAssertion(() =>
        {
            const string phrase = "Nikt nie może wiedzieć.";
            Hears(Node, "Krótko mówiąc.", Witness);
            Hears(Node, phrase, Witness, 4f, ChatChannel.Whisper);
            Hears(Node, phrase, Witness, 0f, ChatChannel.Radio);
            Assert.That(Comp.Archive, Is.Empty);

            // The whole way through the chat: whispers next to the host count and nothing is kept twice.
            Say(Witness, phrase, InGameICChatType.Whisper);
            Say(Witness, phrase);
            Assert.That(Comp.Archive.Select(memory => memory.Text), Is.EqualTo(new[] { phrase }));

            Use(Node, "ActionMemeBorrowMouth");
            Say(Node, "Sam to właśnie zmyśliłem.");
            Assert.That(Comp.Archive, Has.Count.EqualTo(1), "It remembered its own words");

            System.TogglePin(Anomaly, Comp.Archive[0].Id);
            for (var i = 0; i < Comp.ArchiveLimit + 3; i++)
                Remember($"To zdanie ma numer {i}");
            Assert.That(Comp.Archive, Has.Count.EqualTo(Comp.ArchiveLimit + 1));
            Assert.That(Comp.Archive[0].Text, Is.EqualTo(phrase), "A pinned phrase was forgotten");

            foreach (var memory in Comp.Archive.ToList())
                System.TogglePin(Anomaly, memory.Id);
            Assert.That(Comp.Archive.Count(memory => memory.Pinned), Is.EqualTo(Comp.PinLimit));
        });
    }
}
