// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.Genetics.Console;
using Content.Shared.Administration.Logs;
using Content.Shared.Chat;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Materials;
using Content.Shared.Popups;
using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared._Polonium.Genetics.Tools;
using Robust.Shared.Audio.Systems;
using System.Text;

namespace Content.Server._Polonium.Genetics.Console;

public sealed partial class GeneticsConsoleSystem : SharedGeneticsConsoleSystem
{
    [Dependency] private DamageableSystem _damage = default!;
    [Dependency] private GeneticsDiskSystem _disk = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private MutatorSystem _mutator = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedChatSystem _chat = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedMaterialStorageSystem _material = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private EntityQuery<MaterialStorageComponent> _materialQuery = default!;

    private StringBuilder _builder = new();
    private CompName _costName;

    public override void Initialize()
    {
        base.Initialize();

        _costName = Factory.CompName<MutationCostComponent>();

        Subs.BuiEvents<GeneticsConsoleComponent>(GeneticsConsoleUiKey.Key, subs =>
        {
            subs.Event<GeneticsConsoleScrambleMessage>(OnScramble);
            subs.Event<GeneticsConsoleSetBaseMessage>(OnSetBase);
            subs.Event<GeneticsConsoleSequenceMessage>(OnSequence);
            subs.Event<GeneticsConsoleResetSequenceMessage>(OnResetSequence);
            subs.Event<GeneticsConsoleWriteMutationMessage>(OnWriteMutation);
            subs.Event<GeneticsConsoleCombineMessage>(OnCombine);
            subs.Event<GeneticsConsolePrintMessage>(OnPrint);
        });

        InitializeEnzymes();
        InitializeHandheld();
        InitializePrintout();
        InitializeScanner();
    }

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<GeneticsConsoleComponent> ent, ref MapInitEvent args)
    {
        // prevent reconstruct cheesing
        ent.Comp.NextScramble = Timing.CurTime + ent.Comp.ScrambleCooldown;
        DirtyField(ent.AsNullable(), nameof(GeneticsConsoleComponent.NextScramble));

        ent.Comp.NextPrint = Timing.CurTime + ent.Comp.PrintDelay;
        DirtyField(ent.AsNullable(), nameof(GeneticsConsoleComponent.NextPrint));

        _material.UpdateMaterialWhitelist(ent.Owner);
    }

    [SubscribeLocalEvent]
    private void OnGetMaterialWhitelist(Entity<GeneticsConsoleComponent> ent, ref GetMaterialWhitelistEvent args)
    {
        args.Whitelist.Add(ent.Comp.Biomass);
    }

    [SubscribeLocalEvent]
    private void OnExamined(Entity<GeneticsConsoleComponent> ent, ref ExaminedEvent args)
    {
        if (!_materialQuery.TryComp(ent, out var storage))
            return;

        var biomass = _material.GetMaterialAmount(ent.Owner, ent.Comp.Biomass, storage);
        args.PushMarkup(Loc.GetString("genetics-console-examined", ("biomass", biomass)));
    }

    private void OnScramble(Entity<GeneticsConsoleComponent> ent, ref GeneticsConsoleScrambleMessage args)
    {
        if (GetWorkableMob(ent.Owner) is not {} mob ||
            !Genome.IsScanned(mob) || // can't scramble unscanned mobs
            Mutation.GetMutatable(mob) is not {} mutatable)
            return;

        var now = Timing.CurTime;
        if (now < ent.Comp.NextScramble)
            return;

        _adminLog.Add(LogType.Genetics, LogImpact.High, $"Scrambled genome of {mob:target} by {args.Actor:user} using console {ent.Owner:console}");

        _damage.ChangeDamage(mob, ent.Comp.ScrambleDamage);

        ent.Comp.NextScramble = now + ent.Comp.ScrambleCooldown;
        DirtyField(ent.AsNullable(), nameof(GeneticsConsoleComponent.NextScramble));

        // reset dormant but unactivated mutations and reroll them
        Mutation.ClearUnusedDormant(mutatable);
        Mutation.Scramble(mutatable);
        UpdateUI(ent.Owner);
    }

    private void OnSetBase(Entity<GeneticsConsoleComponent> ent, ref GeneticsConsoleSetBaseMessage args)
    {
        if (GetWorkableMob(ent.Owner) is not {} mob ||
            Genome.GetSequence(mob, args.Sequence) is not {} sequence ||
            args.Index >= sequence.Bases.Length)
            return;

        // the ones known from scanning can't be changed
        if (sequence.OriginalBases[(int) args.Index] != 'X' || !Enum.IsDefined(args.Cycle))
            return;

        _builder.Clear();
        _builder.Append(sequence.Bases);
        var i = (int) args.Index;
        _builder[i] = CycleBase(sequence.Bases[i], args.Cycle);
        sequence.Bases = _builder.ToString();
        UpdateUI(ent.Owner);
    }

    private void OnSequence(Entity<GeneticsConsoleComponent> ent, ref GeneticsConsoleSequenceMessage args)
    {
        if (GetWorkableMob(ent.Owner) is not {} mob ||
            Genome.GetSequence(mob, args.Index) is not {} sequence ||
            Mutation.GetRoundData(sequence.Mutation)?.Discovered == true)
            return;

        var doAfterArgs = new DoAfterArgs(EntityManager,
            args.Actor,
            ent.Comp.SequenceDelay,
            new SequenceDoAfterEvent(GetNetEntity(mob), args.Index),
            eventTarget: ent,
            used: ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            AttemptFrequency = AttemptFrequency.EveryTick
        };
        StartWork(ent.Owner, doAfterArgs, "genetics-console-chat-sequencing");
    }

    private void OnResetSequence(Entity<GeneticsConsoleComponent> ent, ref GeneticsConsoleResetSequenceMessage args)
    {
        if (GetWorkableMob(ent.Owner) is not {} mob ||
            Genome.GetSequence(mob, args.Index) is not {} sequence ||
            sequence.Bases == sequence.OriginalBases) // was already reset
            return;

        // incase some shitter runs in and erases all your progress on your monkey idk
        _adminLog.Add(LogType.Genetics, LogImpact.Low, $"{mob:target} sequence {args.Index} was reset by {args.Actor:user} using console {ent.Owner:console}");

        sequence.Bases = sequence.OriginalBases;
        UpdateUI(ent.Owner);
    }

    [SubscribeLocalEvent]
    private void OnSequenceDoAfter(Entity<GeneticsConsoleComponent> ent, ref SequenceDoAfterEvent args)
    {
        StopWork(ent.Owner);
        if (args.Cancelled)
        {
            Speak(ent, "genetics-console-chat-sequence-failed");
            return;
        }

        args.Handled = true;
        var mob = GetEntity(args.Mob);
        if (!CanWorkOn(ent.Owner, mob))
        {
            Speak(ent, "genetics-console-chat-sequence-failed");
            return;
        }

        var damage = Mutation.GetGeneticDamage(mob);
        if (damage > ent.Comp.MaxGeneticDamage)
        {
            Speak(ent, "genetics-console-chat-genetic-damage");
            return;
        }

        Speak(ent, SequenceMutation(ent, mob, args.Index, args.User)
            ? "genetics-console-chat-sequenced"
            : "genetics-console-chat-sequence-failed");
    }

    [SubscribeLocalEvent]
    private void OnSequenceCheck(Entity<GeneticsConsoleComponent> ent, ref DoAfterAttemptEvent<SequenceDoAfterEvent> args)
    {
        var mob = GetEntity(args.Event.Mob);
        if (!CanKeepWorkingOn(ent.Owner, mob))
            args.Cancel();
    }

    private void OnWriteMutation(Entity<GeneticsConsoleComponent> ent, ref GeneticsConsoleWriteMutationMessage args)
    {
        // check delay
        var now = Timing.CurTime;
        if (now < ent.Comp.NextWrite ||
            GetWorkableMob(ent.Owner) is not {} mob ||
            Genome.GetSequence(mob, args.Index) is not {} sequence)
            return;

        var mutation = sequence.Mutation;
        if (Mutation.GetRoundData(mutation)?.Discovered != true ||
            _disk.GetDisk(ent.Owner) is not {} disk ||
            disk.Comp.Mutation == mutation)
            return;

        ent.Comp.NextWrite = now + ent.Comp.WriteDelay;
        DirtyField(ent.AsNullable(), nameof(GeneticsConsoleComponent.NextWrite));

        _adminLog.Add(LogType.Genetics, LogImpact.Low, $"{mutation} from {mob:target} was written to {disk.Owner:disk} by {args.Actor:user} using console {ent.Owner:console}");
        _audio.PlayPvs(ent.Comp.WriteSound, ent);
        _disk.SetMutation(disk, mutation);
    }

    private void OnCombine(Entity<GeneticsConsoleComponent> ent, ref GeneticsConsoleCombineMessage args)
    {
        if (GetWorkableMob(ent.Owner) is not {} mob ||
            Genome.GetSequence(mob, args.Index) is not {} sequence ||
            _disk.GetDisk(ent.Owner)?.Comp.Mutation == null)
            return;

        var doAfterArgs = new DoAfterArgs(EntityManager,
            args.Actor,
            ent.Comp.CombineDelay,
            new CombineDoAfterEvent(GetNetEntity(mob), args.Index),
            eventTarget: ent,
            used: ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            AttemptFrequency = AttemptFrequency.EveryTick
        };
        StartWork(ent.Owner, doAfterArgs, "genetics-console-chat-combining");
    }

    [SubscribeLocalEvent]
    private void OnCombineDoAfter(Entity<GeneticsConsoleComponent> ent, ref CombineDoAfterEvent args)
    {
        StopWork(ent.Owner);
        if (args.Cancelled)
        {
            Speak(ent, "genetics-console-chat-combine-failed");
            return;
        }

        args.Handled = true;
        var mob = GetEntity(args.Mob);
        if (!CanWorkOn(ent.Owner, mob))
        {
            Speak(ent, "genetics-console-chat-combine-failed");
            return;
        }

        var damage = Mutation.GetGeneticDamage(mob);
        if (damage > ent.Comp.MaxGeneticDamage)
        {
            Speak(ent, "genetics-console-chat-genetic-damage");
            return;
        }

        // should never happen, no message
        if (_disk.GetDisk(ent.Owner)?.Comp.Mutation is not {} diskMutation ||
            Genome.GetSequence(mob, args.Index) is not {} sequence ||
            Mutation.GetMutatable(mob) is not {} mutatable)
            return;

        var mutation = sequence.Mutation;
        if (Mutation.CombineMutations(mutation, diskMutation) is not {} result)
        {
            Speak(ent, "genetics-console-chat-combine-none");
            return;
        }

        // already present or couldn't add it
        if (!Mutation.AddMutation(mutatable.AsNullable(), result, user: args.User))
        {
            Speak(ent, "genetics-console-chat-combine-present");
            return;
        }

        _damage.ChangeDamage(mob, ent.Comp.CombineDamage);

        _audio.PlayPvs(ent.Comp.CombineSound, ent);
        Speak(ent, "genetics-console-chat-combined");

        _adminLog.Add(LogType.Genetics, LogImpact.Medium, $"{result} combined from {mutation} and {diskMutation} by {args.User:user} using console {ent.Owner}");

        // it isn't discovered yet, so its sequence has to be solved before it can be written to a disk
        UpdateUI(ent.Owner);
    }

    [SubscribeLocalEvent]
    private void OnCombineCheck(Entity<GeneticsConsoleComponent> ent, ref DoAfterAttemptEvent<CombineDoAfterEvent> args)
    {
        var mob = GetEntity(args.Event.Mob);
        if (!CanKeepWorkingOn(ent.Owner, mob) || _disk.GetDisk(ent.Owner) == null)
            args.Cancel();
    }

    private void OnPrint(Entity<GeneticsConsoleComponent> ent, ref GeneticsConsolePrintMessage args)
    {
        var now = Timing.CurTime;
        if (now < ent.Comp.NextPrint ||
            args.Print >= ent.Comp.Prints.Count ||
            !Power.IsPowered(ent.Owner) ||
            _disk.GetDisk(ent.Owner) is not {} disk ||
            disk.Comp.Mutation is not {} mutation ||
            !ProtoMan.Resolve(mutation, out var mutationProto))
            return;

        var user = args.Actor;
        var print = ent.Comp.Prints[(int) args.Print];
        var cost = print.Cost;
        if (mutationProto.TryComp<MutationCostComponent>(_costName, out var costComp))
            cost *= costComp.BiomassMultiplier;

        if (!TryUseBiomass(ent, cost))
        {
            _popup.PopupEntity(Loc.GetString("genetics-console-missing-biomass"), ent, user);
            return;
        }

        ent.Comp.NextPrint = now + ent.Comp.PrintDelay;
        DirtyField(ent.AsNullable(), nameof(GeneticsConsoleComponent.NextPrint));

        var item = SpawnAtPosition(print.Proto, Transform(ent).Coordinates);
        _mutator.AddMutation(item, mutation);
        _audio.PlayPvs(ent.Comp.PrintSound, ent);

        _adminLog.Add(LogType.Genetics, LogImpact.Medium, $"Printed {item:item} with {mutation} by {user:user} using console {ent.Owner:console}");
    }

    private void Speak(EntityUid uid, LocId message)
    {
        var msg = Loc.GetString(message);
        var type = InGameICChatType.Speak;
        _chat.TrySendInGameICMessage(uid, msg, type, hideChat: false, hideLog: true);
    }

    #region Public API

    public bool TryUseBiomass(Entity<GeneticsConsoleComponent> ent, int cost)
    {
        if (!_materialQuery.TryComp(ent, out var storage))
            return true; // console doesnt use materials, allow it

        return _material.TryChangeMaterialAmount(ent.Owner, ent.Comp.Biomass, -cost, storage);
    }

    /// <summary>
    /// Tries to sequences a mutation, either activating it in the mob or damaging it.
    /// </summary>
    public bool SequenceMutation(Entity<GeneticsConsoleComponent> ent, EntityUid mob, uint index, EntityUid? user = null)
    {
        if (!CanWorkOn(ent.Owner, mob) ||
            Genome.GetSequence(mob, index) is not {} sequence)
            return false;

        var mutation = sequence.Mutation;
        if (Mutation.GetRoundData(mutation) is not {} data)
            return false;

        if (data.Discovered) // no
            return false;

        if (sequence.Bases != data.Bases)
        {
            var you = Loc.GetString("genetics-console-damages-you");
            var others = Loc.GetString("genetics-console-damages-others");
            _audio.PlayPvs(ent.Comp.SequenceFailSound, ent);
            _popup.PopupEntity(you, others, mob, mob, PopupType.LargeCaution);
            _damage.ChangeDamage(mob, ent.Comp.SequenceFailDamage);
            return false;
        }

        var ev = new MutationSequencedEvent(mutation, data);
        RaiseLocalEvent(ent, ref ev);

        _audio.PlayPvs(ent.Comp.SequenceSound, ent);
        data.Discovered = true;
        Mutation.AddMutation(mob, sequence.Mutation, user: user);
        UpdateUI(ent.Owner); // it's now discovered
        return true;
    }

    #endregion Public API
}
