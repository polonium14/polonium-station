using Content.IntegrationTests.Fixtures;
using Content.Shared._Polonium.Cargo;
using Content.Shared.Cargo.Components;
using Content.Shared.Emag.Systems;
using NUnit.Framework;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Cargo;

[TestFixture]
[TestOf(typeof(CargoAccountActionSystem))]
public sealed class CargoAccountActionTest : GameTest
{
    private static readonly EntProtoId AccessBreaker = "AccessBreakerUnlimited";
    private static readonly EntProtoId RequestConsole = "ComputerCargoOrders";
    private static readonly EntProtoId QmClipboard = "BoxFolderQmClipboard";

    /// <summary>
    /// An access breaker suspends the head's access to withdrawing and transfers on a console with an access reader,
    /// which can be set up again, but not on the Quartermaster's clipboard, which has no reader to set up again.
    /// </summary>
    [Test]
    public async Task AccessBreakerNeedsAReader()
    {
        var server = Pair.Server;
        var entMan = server.EntMan;
        var emag = entMan.System<EmagSystem>();
        var accountActions = entMan.System<CargoAccountActionSystem>();

        await server.WaitAssertion(() =>
        {
            var user = entMan.Spawn(null, MapCoordinates.Nullspace);
            var breaker = entMan.Spawn(AccessBreaker, MapCoordinates.Nullspace);
            var console = entMan.Spawn(RequestConsole, MapCoordinates.Nullspace);
            var clipboard = entMan.Spawn(QmClipboard, MapCoordinates.Nullspace);

            emag.TryEmagEffect(breaker, user, console);
            emag.TryEmagEffect(breaker, user, clipboard);

            Assert.Multiple(() =>
            {
                Assert.That(entMan.GetComponent<CargoOrderConsoleComponent>(console).AccountActionAccessBroken, Is.True,
                    "The breaker suspends the head's access on a console with a reader.");
                Assert.That(entMan.GetComponent<CargoOrderConsoleComponent>(clipboard).AccountActionAccessBroken, Is.False,
                    "The breaker doesn't suspend it on the clipboard, which nothing could repair.");
                Assert.That(accountActions.CanUseAccountActions(user, clipboard), Is.False,
                    "Without the Quartermaster's access nobody withdraws with the clipboard.");
            });
        });
    }
}
