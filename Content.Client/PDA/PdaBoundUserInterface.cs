using Content.Client.CartridgeLoader;
using Content.Shared._Polonium.PdaApps;
using Content.Shared._Polonium.Tutorial.Components;
using Content.Shared.Access.Components;
using Content.Shared.CartridgeLoader;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.PDA;
using JetBrains.Annotations;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Shared.IoC;

namespace Content.Client.PDA
{
    [UsedImplicitly]
    public sealed class PdaBoundUserInterface : CartridgeLoaderBoundUserInterface
    {
        private readonly PdaSystem _pdaSystem;

        [ViewVariables]
        private PdaMenu? _menu;

        private readonly List<EntityUid> _homePrograms = new(); // Polonium

        public PdaBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
        {
            _pdaSystem = EntMan.System<PdaSystem>();
        }

        protected override void Open()
        {
            base.Open();

            if (_menu == null)
                CreateMenu();
        }

        private void CreateMenu()
        {
            _menu = this.CreateWindowCenteredLeft<PdaMenu>();

            _menu.FlashLightToggleButton.OnToggled += _ =>
            {
                SendMessage(new PdaToggleFlashlightMessage());
            };

            _menu.EjectIdButton.OnPressed += _ =>
            {
                if (IsTutorialTrainee())
                    return;

                SendPredictedMessage(new ItemSlotButtonPressedEvent(PdaComponent.PdaIdSlotId));
            };

            _menu.EjectPenButton.OnPressed += _ =>
            {
                SendPredictedMessage(new ItemSlotButtonPressedEvent(PdaComponent.PdaPenSlotId));
            };

            _menu.EjectPaiButton.OnPressed += _ =>
            {
                SendPredictedMessage(new ItemSlotButtonPressedEvent(PdaComponent.PdaPaiSlotId));
            };

            // Polonium: memory cards
            _menu.EjectMemoryButton.OnPressed += _ =>
            {
                SendPredictedMessage(new ItemSlotButtonPressedEvent(PdaMemorySlotComponent.SlotId, tryInsert: false));
            };
            // Polonium end

            _menu.ActivateMusicButton.OnPressed += _ =>
            {
                SendMessage(new PdaShowMusicMessage());
            };

            _menu.AccessRingtoneButton.OnPressed += _ =>
            {
                SendMessage(new PdaShowRingtoneMessage());
            };

            _menu.ShowUplinkButton.OnPressed += _ =>
            {
                SendMessage(new PdaShowUplinkMessage());
            };

            _menu.LockUplinkButton.OnPressed += _ =>
            {
                SendMessage(new PdaLockUplinkMessage());
            };

            _menu.OnProgramItemPressed += ActivateCartridge;
            _menu.OnInstallButtonPressed += InstallCartridge;
            _menu.OnUninstallButtonPressed += UninstallCartridge;
            // Polonium: home screen
            _menu.OnSetHomeProgram += (program, onHome) =>
                SendPredictedMessage(new PdaSetHomeAppMessage(EntMan.GetNetEntity(program), onHome));
            // Polonium end
            _menu.ProgramCloseButton.OnPressed += _ => DeactivateActiveCartridge();

            var borderColorComponent = GetBorderColorComponent();
            if (borderColorComponent == null)
                return;

            _menu.BorderColor = borderColorComponent.BorderColor;
            _menu.AccentHColor = borderColorComponent.AccentHColor;
            _menu.AccentVColor = borderColorComponent.AccentVColor;
        }

        protected override void UpdateState(BoundUserInterfaceState state)
        {
            base.UpdateState(state);

            if (state is not PdaUpdateState updateState)
                return;

            if (_menu == null)
            {
                _pdaSystem.Log.Error("PDA state received before menu was created.");
                return;
            }

            _menu.UpdateState(updateState);

            if (IsTutorialTrainee())
            {
                _menu.EjectIdButton.Visible = false;
                _menu.EjectIdButton.IsActive = false;
            }
        }

        private bool IsTutorialTrainee()
        {
            var player = IoCManager.Resolve<IPlayerManager>().LocalEntity;
            return player != null && EntMan.HasComponent<TutorialSessionComponent>(player.Value);
        }

        protected override void AttachCartridgeUI(Control cartridgeUIFragment, string? title)
        {
            _menu?.ProgramView.AddChild(cartridgeUIFragment);
            _menu?.ToProgramView(title ?? Loc.GetString("comp-pda-io-program-fallback-title"));
        }

        protected override void DetachCartridgeUI(Control cartridgeUIFragment)
        {
            if (_menu is null)
                return;

            _menu.ToHomeScreen();
            _menu.HideProgramHeader();
            _menu.ProgramView.RemoveChild(cartridgeUIFragment);
        }

        protected override void UpdateAvailablePrograms(List<(EntityUid, CartridgeComponent)> programs)
        {
            _menu?.UpdateAvailablePrograms(programs);
            UpdateMemory(); // Polonium
        }

        // Polonium: PDA memory and home screen
        /// <summary>
        /// Shows the programs that are on the home screen according to the component, and the job icon of the ID card.
        /// </summary>
        public void SyncHomeScreen()
        {
            var id = EntMan.System<ItemSlotsSystem>().GetItemOrNull(Owner, PdaComponent.PdaIdSlotId);
            _menu?.HomeScreen.SetJobIcon(EntMan.GetComponentOrNull<IdCardComponent>(id)?.JobIcon);

            EntMan.System<PdaHomeScreenSystem>().GetHomePrograms(Owner, _homePrograms);
            _menu?.SetHomePrograms(_homePrograms);
        }

        private void UpdateMemory()
        {
            if (_menu == null)
                return;

            var loader = EntMan.System<CartridgeLoaderSystem>();
            var memory = EntMan.System<PdaMemorySystem>();
            var hasCard = memory.HasCard(Owner);
            var canRemove = memory.CanRemoveCard(Owner);
            _menu.MemoryBar.SetMemory(loader.UsedDiskSpace(Owner), loader.GetDiskSpace(Owner));
            _menu.EjectMemoryButton.Visible = hasCard;
            _menu.EjectMemoryButton.Disabled = !canRemove;
            _menu.EjectMemoryButton.ToolTip = hasCard && !canRemove ? Loc.GetString("pda-memory-eject-blocked") : null;
        }
        // Polonium end

        private PdaBorderColorComponent? GetBorderColorComponent()
        {
            return EntMan.GetComponentOrNull<PdaBorderColorComponent>(Owner);
        }
    }
}
