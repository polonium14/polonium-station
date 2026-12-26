#nullable enable
#pragma warning disable RA0002
using System.Linq;
using Content.Server._Polonium.Meme;
using Content.Shared._Polonium.Meme;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Dataset;
using Content.Shared.Roles;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Polonium.Meme;

/// <summary>
/// A row of people with players behind them and an anomaly in the head of the first one.
/// </summary>
public abstract class MemeTestBase : PeopleTestBase
{
    protected EntityUid Node;
    protected EntityUid Host;
    protected EntityUid Target;
    protected EntityUid Witness;

    protected MemeSystem System => SEntMan.System<MemeSystem>();
    protected MemeComponent Comp => SComp<MemeComponent>(Node);
    protected Entity<MemeComponent> Anomaly => (Node, Comp);

    protected async Task Setup()
    {
        var sessions = await SetupRow(12, 4);
        await Server.WaitPost(() =>
        {
            Host = Human(1, "Host Hostowski", sessions[0]);
            Target = Human(2, "Target Targetowski", sessions[1]);
            Witness = Human(3, "Witness Witnesowski", sessions[2]);
            Node = SSpawnAtPosition("MobMemeticAnomaly", Tile(0));
            // The goals have tests of their own, elsewhere a random victim would only get in the way.
            Comp.ObjectivesGiven = true;
            Assert.That(System.Enter(Anomaly, Host), Is.True);
            SEntMan.System<SharedRoleSystem>().MindAddRole(GiveMind(Node, "meme", sessions[3]), "MindRoleMeme");
            Comp.Attention = Comp.MaxAttention;
        });
    }

    protected string[] NobodysWords()
    {
        return SProtoMan.Index<LocalizedDatasetPrototype>(Comp.TransferPhrases).Values.Select(id => Loc.GetString(id)).ToArray();
    }

    protected float Cost(EntProtoId action)
    {
        Assert.That(SProtoMan.Index(action).TryComp<MemeActionComponent>(out var comp, SEntMan.ComponentFactory), Is.True);
        return comp!.Cost;
    }

    protected void Inject(EntityUid person, float amount)
    {
        Assert.That(SEntMan.System<BloodstreamSystem>().TryAddToBloodstream(person, new Solution("Haloperidol", amount)));
    }
}
