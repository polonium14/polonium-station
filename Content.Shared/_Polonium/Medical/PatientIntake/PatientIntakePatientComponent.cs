// SPDX-FileCopyrightText: 2026 maciejwalendziuk <15122746+maciejwalendziuk@users.noreply.github.com>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Body;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Medical.PatientIntake;

/// <summary>
/// Tags an NPC as the issued patient of a patient intake machine's active case.
/// Removing it turns the body into an ordinary one. Only <see cref="Machine"/> and <see cref="ClockStart"/>
/// are networked, so the client can predict which body the tray accepts; the rest is server bookkeeping.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class PatientIntakePatientComponent : Component
{
    [ViewVariables, AutoNetworkedField]
    public EntityUid Machine;

    /// <summary>
    /// Organ categories the body had before issues were applied.
    /// </summary>
    [ViewVariables]
    public HashSet<ProtoId<OrganCategoryPrototype>> ExpectedParts = new();

    /// <summary>
    /// Gear issued with the patient; all of it must be in the tray on return.
    /// </summary>
    [ViewVariables]
    public List<EntityUid> Gear = new();

    /// <summary>
    /// Organs that must have been swapped for another one (specific requests).
    /// </summary>
    [ViewVariables]
    public Dictionary<ProtoId<OrganCategoryPrototype>, EntityUid> Replace = new();

    /// <summary>
    /// Categories whose replacement must be a prosthesis.
    /// </summary>
    [ViewVariables]
    public HashSet<ProtoId<OrganCategoryPrototype>> Prosthetic = new();

    /// <summary>
    /// The part each part-specific issue landed on, for the case file.
    /// </summary>
    [ViewVariables]
    public Dictionary<ProtoId<PatientIntakeIssuePrototype>, ProtoId<OrganCategoryPrototype>> IssueParts = new();

    [ViewVariables]
    public List<ProtoId<PatientIntakeIssuePrototype>> Issues = new();

    /// <summary>
    /// When the tray delivered this patient. Each mass casualty patient gets its own clock.
    /// </summary>
    [ViewVariables, AutoNetworkedField, AutoPausedField]
    public TimeSpan? ClockStart;

    /// <summary>
    /// The radio already warned that this patient's time limit is near.
    /// </summary>
    [ViewVariables]
    public bool Warned;

    /// <summary>
    /// Ghosts may take this patient over. A mind that arrives this way keeps the case going,
    /// and returning the patient on the tray ends the role.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public bool GhostRoleOffered;
}
