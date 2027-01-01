using Content.Server.Administration.Logs;
using Content.Server.Chat.Managers;
using Content.Server.GameTicking;
using Content.Server.Popups;
using Content.Server.Station.Systems;
using Content.Shared._Polonium.Infiltrator;
using Content.Shared.Access.Systems;
using Content.Shared.Database;
using Content.Shared.Forensics.Components;
using Content.Shared.Humanoid;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Content.Shared.Roles.Jobs;
using Content.Shared.Station.Components;
using Content.Shared.StationRecords.Components;
using Content.Shared.StationRecords.Systems;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Infiltrator;

/// <summary>
/// Uplink services that work on the station from afar.
/// </summary>
public sealed partial class InfiltratorServiceSystem : EntitySystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private ServerGameTicker _ticker = default!;
    [Dependency] private ServerStationSystem _station = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedIdCardSystem _idCard = default!;
    [Dependency] private SharedJobSystem _jobs = default!;
    [Dependency] private StationRecordsSystem _records = default!;

    private static readonly ProtoId<JobPrototype> DefaultJob = "Passenger";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<InfiltratorComponent, InfiltratorFakeEventEvent>(OnFakeEvent);
        SubscribeLocalEvent<InfiltratorComponent, InfiltratorManifestSpoofEvent>(OnManifestSpoof);
    }

    private void OnFakeEvent(Entity<InfiltratorComponent> ent, ref InfiltratorFakeEventEvent args)
    {
        foreach (var station in _station.GetStations())
        {
            if (args.Announcement is { } announcement)
                _ticker.StationMapAnnouncement(station, announcement, args.Sound, args.Color);
            else
                _audio.PlayGlobal(args.Sound, _station.GetOnMap(station.Comp), true);
        }

        _adminLog.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(ent):player} faked a station event ({args.Announcement?.Id ?? "ion storm"})");
        _chat.SendAdminAlert(Loc.GetString("infiltrator-fake-event-admin-alert", ("user", ToPrettyString(ent))));
    }

    private void OnManifestSpoof(Entity<InfiltratorComponent> ent, ref InfiltratorManifestSpoofEvent args)
    {
        if (!_station.TryGetRandomStation<StationRecordsComponent>(out var station, HasComp<StationEventEligibleComponent>))
        {
            _popup.PopupEntity(Loc.GetString("infiltrator-manifest-failed"), ent, ent);
            return;
        }

        var name = Name(ent);
        var job = DefaultJob;
        EntityUid? cardUid = null;
        if (_idCard.TryFindIdCard(ent, out var card))
        {
            cardUid = card;
            name = card.Value.Comp.FullName ?? name;
            // The menu of an agent ID only changes the icon and the title.
            job = _jobs.TryGetJobFromIcon(card.Value.Comp.JobIcon, out var shown)
                ? shown.ID
                : card.Value.Comp.JobPrototype ?? job;
        }

        var profile = new HumanoidCharacterProfile { Name = name };
        if (TryComp<HumanoidProfileComponent>(ent, out var humanoid))
        {
            profile = profile
                .WithSpecies(humanoid.Species)
                .WithAge(humanoid.Age)
                .WithSex(humanoid.Sex)
                .WithGender(humanoid.Gender);
        }

        _records.CreateGeneralRecord((station.Value.Owner, station.Value.Comp2),
            cardUid,
            name,
            profile.Age,
            profile.Species,
            profile.Gender,
            job,
            CompOrNull<FingerprintComponent>(ent)?.Fingerprint,
            CompOrNull<DnaComponent>(ent)?.DNA,
            profile);

        _popup.PopupEntity(Loc.GetString("infiltrator-manifest-added", ("name", name), ("job", ProtoMan.Index(job).LocalizedName)), ent, ent);
        _adminLog.Add(LogType.Identity, LogImpact.Medium, $"{ToPrettyString(ent):player} added {name} ({job}) to the crew manifest");
    }
}
