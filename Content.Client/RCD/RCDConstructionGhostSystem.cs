// SPDX-FileCopyrightText: 2024 August Eymann <august.eymann@gmail.com>
// SPDX-FileCopyrightText: 2024 chromiumboy <50505512+chromiumboy@users.noreply.github.com>
// SPDX-FileCopyrightText: 2024 marc-pelletier <113944176+marc-pelletier@users.noreply.github.com>
// SPDX-FileCopyrightText: 2025 Steve <marlumpy@gmail.com>
// SPDX-FileCopyrightText: 2025 taydeo <td12233a@gmail.com>
//
// SPDX-License-Identifier: MIT

using Content.Shared.Atmos.Components;
using Content.Shared.Hands.Components;
using Content.Shared.Input;
using Content.Shared.Interaction;
using Content.Shared.RCD;
using Content.Shared.RCD.Components;
using Content.Shared.RCD.Systems;
using Content.Client.Hands.Systems;
using Content.Client._Polonium.RPD; // Polonium - RPD placement mode
using Content.Shared._Polonium.RPD;
using Robust.Client.Placement;
using Robust.Client.Player;
using Robust.Shared.Enums;
using Robust.Shared.Input;
using Robust.Shared.Input.Binding;

namespace Content.Client.RCD;

public sealed partial class RCDConstructionGhostSystem : EntitySystem
{
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private RCDSystem _rcdSystem = default!;
    [Dependency] private IPlacementManager _placementManager = default!;
    [Dependency] private HandsSystem _handsSystem = default!;

    private string _placementMode = typeof(AlignRCDConstruction).Name;
    private string _rpdPlacementMode = typeof(AlignRPDAtmosPipeLayers).Name;
    private Direction _placementDirection = default;
    private bool _useMirrorPrototype = false;
    private EntityUid? _layeredPlacerEntity;
    private string? _layeredPlacerProto;
    public override void Initialize()
    {
        base.Initialize();

        // bind key
        CommandBinds.Builder
            .Bind(ContentKeyFunctions.EditorFlipObject,
                new PointerInputCmdHandler(HandleFlip, outsidePrediction: true))
            .Register<RCDConstructionGhostSystem>();
    }

    public override void Shutdown()
    {
        CommandBinds.Unregister<RCDConstructionGhostSystem>();
        base.Shutdown();
    }

    private bool HandleFlip(in PointerInputCmdHandler.PointerInputCmdArgs args)
    {
        if (args.State == BoundKeyState.Down)
        {
            if (!_placementManager.IsActive || _placementManager.Eraser)
                return false;

            var placerEntity = _placementManager.CurrentPermission?.MobUid;

            if(!TryComp<RCDComponent>(placerEntity, out var rcd) ||
                string.IsNullOrEmpty(rcd.CachedPrototype?.MirrorPrototype))
                return false;

            _useMirrorPrototype = !rcd.UseMirrorPrototype;

            var useProto = _useMirrorPrototype ? rcd.CachedPrototype.MirrorPrototype : rcd.CachedPrototype.Prototype;
            CreatePlacer(placerEntity.Value, rcd, useProto);

            // tell the server

            RaiseNetworkEvent(new RCDConstructionGhostFlipEvent(GetNetEntity(placerEntity.Value), _useMirrorPrototype));
        }

        return true;
    }


    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // Get current placer data
        var placerEntity = _placementManager.CurrentPermission?.MobUid;
        var placerProto = _placementManager.CurrentPermission?.EntityType;
        var placerIsRCD = HasComp<RCDComponent>(placerEntity);

        // Exit if erasing or the current placer is not an RCD (build mode is active)
        if (_placementManager.Eraser || (placerEntity != null && !placerIsRCD))
            return;

        // Determine if player is carrying an RCD in their active hand
        var player = _playerManager.LocalSession?.AttachedEntity;

        if (player == null)
            return;

        var heldEntity = _handsSystem.GetActiveItem(player.Value);

        // Don't open the placement overlay for client-side RCDs.
        // This may happen when predictively spawning one in your hands (e.g. borg modules).
        if (heldEntity != null && IsClientSide(heldEntity.Value))
        {
            // Cancel any placement left over from a previously held (server-side) RCD
            if (placerIsRCD)
                _placementManager.Clear();

            return;
        }

        if (!TryComp<RCDComponent>(heldEntity, out var rcd))
        {
            // If the player was holding an RCD, but is no longer, cancel placement
            if (placerIsRCD)
                _placementManager.Clear();

            return;
        }

        if (!_rcdSystem.UpdateCachedPrototype(heldEntity.Value, rcd))
            return;

        // Update the direction the RCD prototype based on the placer direction
        if (_placementDirection != _placementManager.Direction)
        {
            _placementDirection = _placementManager.Direction;
            RaiseNetworkEvent(new RCDConstructionGhostRotationEvent(GetNetEntity(heldEntity.Value), _placementDirection));
        }

        // If the placer has not changed build it.
        var useProto = (_useMirrorPrototype && !string.IsNullOrEmpty(rcd.CachedPrototype.MirrorPrototype)) ? rcd.CachedPrototype.MirrorPrototype : rcd.CachedPrototype.Prototype;

        // Polonium - an RPD with a layered recipe gets the layer-aware placement mode instead.
        if (HasComp<RPDComponent>(heldEntity) && useProto != null && !rcd.CachedPrototype.NoLayers)
        {
            // placerEntity being null means placement was cleared out from under us, so rebuild.
            if (placerEntity == null || heldEntity != _layeredPlacerEntity || useProto != _layeredPlacerProto)
            {
                _layeredPlacerEntity = heldEntity;
                _layeredPlacerProto = useProto;

                _placementManager.Clear();
                CreateLayeredPlacer(heldEntity.Value, rcd, useProto);
            }
        }
        else if (heldEntity != placerEntity || useProto != placerProto)
        {
            _layeredPlacerEntity = null;
            _layeredPlacerProto = null;

            _placementManager.Clear();
            CreatePlacer(heldEntity.Value, rcd, useProto);
        }


    }

    private void CreatePlacer(EntityUid uid, RCDComponent component, string? prototype)
    {
        // Create a new placer
        var newObjInfo = new PlacementInformation
        {
            MobUid = uid,
            PlacementOption = _placementMode,
            EntityType = prototype,
            Range = (int) Math.Ceiling(SharedInteractionSystem.InteractionRange),
            IsTile = (component.CachedPrototype.Mode == RcdMode.ConstructTile),
            UseEditorContext = false,
        };

        _placementManager.Clear();
        _placementManager.BeginPlacing(newObjInfo);
    }

    private void CreateLayeredPlacer(EntityUid uid, RCDComponent component, string? prototype)
    {
        // Create a layer placer
        var newObjInfo = new PlacementInformation
        {
            MobUid = uid,
            PlacementOption = _rpdPlacementMode,
            EntityType = prototype,
            Range = (int) Math.Ceiling(SharedInteractionSystem.InteractionRange),
            IsTile = (component.CachedPrototype.Mode == RcdMode.ConstructTile),
            UseEditorContext = false,
        };

        _placementManager.BeginPlacing(newObjInfo);
    }
}
