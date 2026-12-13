using Content.Server.Ghost.Roles.Components;
using Content.Shared._Polonium.Medical.PatientIntake;
using Content.Shared.CombatMode.Pacification;
using Content.Shared.Mind.Components;

namespace Content.Server._Polonium.Medical.PatientIntake;

/// <summary>
/// Ghosts may play intake patients: a pacifist who can walk and talk, so the case becomes a conversation.
/// A patient who runs off or dies fails like any other.
/// </summary>
public sealed partial class PatientIntakeSystem
{
    private void InitializeGhostRole()
    {
        SubscribeLocalEvent<PatientIntakePatientComponent, ComponentShutdown>(OnPatientShutdown);
    }

    /// <summary>
    /// Offers the patient to ghosts once its tray is first opened.
    /// </summary>
    private void OfferGhostRole(Entity<PatientIntakePatientComponent> ent)
    {
        // A patient that arrives dead stays an NPC body; a ghost has nothing to play there.
        if (ent.Comp.GhostRoleOffered
            || _mobState.IsDead(ent)
            || HasComp<GhostRoleComponent>(ent)
            || TryComp<MindContainerComponent>(ent, out var mind) && mind.HasMind)
            return;

        ent.Comp.GhostRoleOffered = true;
        Dirty(ent);
        EnsureComp<PacifiedComponent>(ent);

        // The role reads these through Loc itself.
        var role = AddComp<GhostRoleComponent>(ent);
        role.RoleName = "ghost-role-information-intake-patient-name";
        role.RoleDescription = "ghost-role-information-intake-patient-description";
        role.RoleRules = "ghost-role-information-intake-patient-rules";
        EnsureComp<GhostTakeoverAvailableComponent>(ent);
    }

    private void OnPatientShutdown(Entity<PatientIntakePatientComponent> ent, ref ComponentShutdown args)
    {
        if (!ent.Comp.GhostRoleOffered || TerminatingOrDeleted(ent))
            return;

        // Past the case the body is an ordinary one: no longer bound to peace, and no longer offered.
        RemComp<PacifiedComponent>(ent);
        if (!TryComp<MindContainerComponent>(ent, out var mind) || !mind.HasMind)
        {
            RemComp<GhostTakeoverAvailableComponent>(ent);
            RemComp<GhostRoleComponent>(ent);
        }
    }
}
