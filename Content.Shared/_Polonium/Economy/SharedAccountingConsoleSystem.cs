using Content.Shared.Access;
using Content.Shared.Access.Systems;
using Content.Shared.Cargo.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Economy;

/// <summary>
/// Decides who manages which accounts, so the client knows when to show the accounts tab of a request console.
/// </summary>
public abstract partial class SharedAccountingConsoleSystem : EntitySystem
{
    [Dependency] private AccessReaderSystem _accessReader = default!;
    [Dependency] private SharedIdCardSystem _idCard = default!;

    /// <summary>
    /// Seconds between two checks of the user's access by an open console window. Nobody swaps cards every frame,
    /// so the windows check this often instead.
    /// </summary>
    public const float AccessCheckInterval = 1f;

    /// <summary>
    /// Rounds a requested salary multiplier to the console's step and clamps it to its range.
    /// </summary>
    public static float ClampMultiplier(AccountingConsoleComponent console, float multiplier)
    {
        var steps = MathF.Round(multiplier / console.MultiplierStep);
        return Math.Clamp(steps * console.MultiplierStep, console.MinMultiplier, console.MaxMultiplier);
    }

    /// <summary>
    /// What decides access on the console: the user with the ID cards they carry.
    /// Null on an admin console, which needs nothing.
    /// </summary>
    public EntityUid? GetAccessHolder(Entity<AccountingConsoleComponent> ent, EntityUid? user)
    {
        return ent.Comp.AdminSignature != null ? null : user;
    }

    /// <summary>
    /// Fills <paramref name="carried"/> with the items that can give the user access now. The accounts screen
    /// follows the ID cards the user carries: what they manage, which accounts are their own and which contracts
    /// they took, so a window remembers the cards its last state came with.
    /// </summary>
    public void GetCarriedAccess(EntityUid? user, HashSet<EntityUid> carried)
    {
        carried.Clear();
        if (user is { } holder)
            carried.UnionWith(_accessReader.FindPotentialAccessItems(holder));
    }

    /// <summary>
    /// Whether the items that can give the user access differ from <paramref name="carried"/>, the ones the last
    /// state came with. Comparing with the state instead of the previous check also catches cards swapped and
    /// swapped back between two checks while a state for the other cards arrived.
    /// </summary>
    public bool CarriedAccessDiffers(EntityUid? user, HashSet<EntityUid> carried)
    {
        if (user is not { } holder)
            return carried.Count > 0;

        return !carried.SetEquals(_accessReader.FindPotentialAccessItems(holder));
    }

    /// <summary>
    /// Access of the ID cards the user carries. The user's own access doesn't count, because borgs and the station AI
    /// have all of it, and they don't manage the crew's money.
    /// </summary>
    private HashSet<ProtoId<AccessLevelPrototype>> GetCardAccess(EntityUid user)
    {
        var tags = new HashSet<ProtoId<AccessLevelPrototype>>();
        foreach (var item in _accessReader.FindPotentialAccessItems(user))
        {
            if (_idCard.TryGetIdCard(item, out var card))
                tags.UnionWith(_accessReader.FindAccessTags(card.Value, new HashSet<EntityUid> { card.Value }));
        }

        return tags;
    }

    /// <summary>
    /// Departments whose accounts the user manages on the console.
    /// </summary>
    /// <param name="user">Who uses the console.</param>
    /// <param name="scope">The departments, or null for every account.</param>
    /// <param name="canFreeze">Whether accounts can be frozen: only with full access.</param>
    /// <returns>Whether the user manages anyone at all.</returns>
    public bool TryGetScope(Entity<AccountingConsoleComponent> ent,
        EntityUid? user,
        out HashSet<ProtoId<CargoAccountPrototype>>? scope,
        out bool canFreeze)
    {
        scope = null;
        canFreeze = true;
        if (ent.Comp.AdminSignature != null)
            return true;

        canFreeze = false;
        if (GetAccessHolder(ent, user) is not { } holder)
            return false;

        // The access lists below decide, not the console's access reader: on a department request console
        // that reader guards the orders, so it lets in every engineer but would keep out the Head of Personnel.
        var tags = GetCardAccess(holder);

        var full = false;
        foreach (var access in ent.Comp.FullAccess)
        {
            if (tags.Contains(access))
                full = true;
        }

        if (ent.Comp.Department is { } department)
        {
            scope = new HashSet<ProtoId<CargoAccountPrototype>> { department };
            canFreeze = full;
            if (full)
                return true;

            foreach (var (access, headDepartment) in ent.Comp.DepartmentAccess)
            {
                if (headDepartment == department && tags.Contains(access))
                    return true;
            }

            scope = null;
            return false;
        }

        if (full)
        {
            canFreeze = true;
            return true;
        }

        scope = new HashSet<ProtoId<CargoAccountPrototype>>();
        foreach (var (access, headDepartment) in ent.Comp.DepartmentAccess)
        {
            if (tags.Contains(access))
                scope.Add(headDepartment);
        }

        return scope.Count > 0;
    }
}
