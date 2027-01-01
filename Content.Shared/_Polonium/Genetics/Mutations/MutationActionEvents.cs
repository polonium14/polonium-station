using Content.Shared.Actions;

namespace Content.Shared._Polonium.Genetics.Mutations;

/// <summary>
/// Raised on the mutation that gave the action when it is used.
/// What it does is up to the ability components of the mutation.
/// </summary>
public sealed partial class MutationInstantActionEvent : InstantActionEvent;

/// <inheritdoc cref="MutationInstantActionEvent"/>
public sealed partial class MutationEntityActionEvent : EntityTargetActionEvent;

/// <inheritdoc cref="MutationInstantActionEvent"/>
public sealed partial class MutationWorldActionEvent : WorldTargetActionEvent;
