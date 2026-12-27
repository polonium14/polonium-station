using Content.Shared._Polonium.PdaApps;
using Content.Shared.Popups;
using Robust.Shared.Prototypes;

namespace Content.Shared.CartridgeLoader;

public sealed partial class CartridgeLoaderSystem
{
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    /// <summary>
    /// Memory of the cartridge loader in MB, or null if it's unlimited.
    /// </summary>
    public int? GetDiskSpace(Entity<CartridgeLoaderComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp))
            return 0;

        var ev = new CartridgeLoaderGetDiskSpaceEvent(ent.Comp.DiskSpace);
        RaiseLocalEvent(ent, ref ev);
        return ev.DiskSpace;
    }

    /// <summary>
    /// Whether the program still fits into the cartridge loader's memory.
    /// </summary>
    public bool HasDiskSpaceFor(Entity<CartridgeLoaderComponent?> ent, EntProtoId program)
    {
        return GetDiskSpace(ent) is not { } space || UsedDiskSpace(ent) + GetProgramSize(program) <= space;
    }

    /// <summary>
    /// Memory taken by an installed program of the given prototype, in MB.
    /// </summary>
    public int GetProgramSize(EntProtoId program)
    {
        return _prototype.TryIndex(program, out var proto) && proto.TryComp<PdaAppComponent>(out var app, Factory)
            ? app.Size
            : 0;
    }

    /// <summary>
    /// Whether a program of the given prototype is installed. Doesn't count the inserted cartridge.
    /// </summary>
    public bool IsInstalled(EntityUid loader, EntProtoId program)
    {
        foreach (var installed in GetDiskPrograms(loader))
        {
            if (Prototype(installed)?.ID == program.Id)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Tells the user why the inserted cartridge can't be installed, if there's a reason.
    /// </summary>
    private void PopupInstallProblem(Entity<CartridgeLoaderComponent> ent, EntityUid cartridge, EntityUid user)
    {
        // The cartridge comes from the client, so it may not even exist.
        if (_itemSlotsSystem.GetItemOrNull(ent.Owner, CartridgeLoaderComponent.CartridgeSlotId) != cartridge
            || Prototype(cartridge)?.ID is not { } program)
            return;

        if (IsInstalled(ent, program))
            _popup.PopupEntity(Loc.GetString("pda-memory-popup-installed"), ent, user);
        else if (!HasDiskSpaceFor(ent.AsNullable(), program))
            _popup.PopupEntity(Loc.GetString("pda-memory-popup-no-space"), ent, user);
    }

    private int SumProgramSizes(IReadOnlyList<EntityUid> programs)
    {
        var sum = 0;
        foreach (var program in programs)
        {
            if (TryComp<PdaAppComponent>(program, out var app))
                sum += app.Size;
        }

        return sum;
    }
}

/// <summary>
/// Raised on a cartridge loader to get its memory in MB, null meaning unlimited.
/// </summary>
[ByRefEvent]
public record struct CartridgeLoaderGetDiskSpaceEvent(int? DiskSpace);
