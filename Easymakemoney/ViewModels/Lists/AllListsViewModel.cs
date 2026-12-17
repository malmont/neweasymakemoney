
namespace Easymakemoney.ViewModels.Lists
{
    public partial class AllListsViewModel : ObservableObject
	{
        /// <summary>Navigation (point d'entrée des tests).</summary>
        public Func<string, Task> NavigateAsync { get; set; } = route => Shell.Current?.GoToAsync(route) ?? Task.CompletedTask;

		private readonly ListNewCommandViewModel _commandViewModel;
		private readonly SaveCommandUseCase _saveCommandUseCase;
		private readonly IServiceProvider _services;
		private readonly Easymakemoney.Services.Dialog.IDialogService _dialogService;

		public AllListsViewModel(ListNewCommandViewModel commandViewModel, SaveCommandUseCase saveCommandUseCase,
			IServiceProvider services, Easymakemoney.Services.Dialog.IDialogService dialogService)
		{
			_commandViewModel = commandViewModel;
			_saveCommandUseCase = saveCommandUseCase;
			_services = services;
			_dialogService = dialogService;
        }

        [RelayCommand]
        private async Task NewCommand()
        {
            _commandViewModel.CollectionId = 0;
            var viewModel = new BottomSheetPopupViewModel(
                popup: new Popup(),
                commandViewModel: _commandViewModel,
                isCommandForm: true,
                saveCommandUseCase: _saveCommandUseCase,
                // Formulaire neuf : la liste des fournisseurs est relue, et rien ne reste de la saisie précédente.
                commandFormModel: Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<CommandFormModel>(_services),
                dialogService: _dialogService);

            var popup = new BottomSheetPopup(viewModel);
            var mainPage = Easymakemoney.Utilities.AppPage.Current;
            if (mainPage != null)
            {
                await mainPage.ShowPopupAsync(popup);
            }
        }

        [RelayCommand]
        private async Task NavigateToSupplierInvoice()
        {
            await NavigateAsync($"{nameof(DocumentReadPage)}?Type=facture");
        }

        [RelayCommand]
        private async Task NavigateToToClassify()
        {
            await NavigateAsync(nameof(AttachProductsPage));
        }

        [RelayCommand]
        private async Task NavigateToCollection()
        {
            await NavigateAsync(nameof(ListNewCollectionPage));
        }

        [RelayCommand]
        private async Task NavigateToNoteDeFrais()
        {
            await NavigateAsync(nameof(ListNewNoteDeFraisPage));
        }

        [RelayCommand]
        private async Task NavigateToNoteFournisseur()
        {
            await NavigateAsync(nameof(ListNewFournisseurPage));
        }

        [RelayCommand]
        private async Task NavigateToFraisDePort()
        {
            await NavigateAsync(nameof(ListNewFraisDePortPage));
        }

        [RelayCommand]
        private async Task NavigateToAdvertising()
        {
            await NavigateAsync(nameof(CampaignListPage));
        }

        [RelayCommand]
        private async Task NavigateToTrips()
        {
            await NavigateAsync(nameof(TripListPage));
        }

        [RelayCommand]
        private async Task NavigateToToReceive()
        {
            await NavigateAsync(nameof(ToReceivePage));
        }

        /// <summary>
        /// Tuile « Transferts à envoyer » (G-5) : seulement si le site fait partie d'un groupe (GET /api/group rend un group
        /// non nul, siège compris). Cachée en cas d'erreur.
        /// </summary>
        [ObservableProperty]
        private bool _canSendTransfers;

        public async Task LoadGroupAsync()
        {
            var groupService = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions
                .GetService<IGroupService>(_services);
            if (groupService == null)
            {
                CanSendTransfers = false;
                return;
            }

            try
            {
                CanSendTransfers = await groupService.IsInGroupAsync();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[Gestion] Groupe illisible, tuile des transferts cachée : {ex.Message}");
                CanSendTransfers = false;
            }
        }

        [RelayCommand]
        private async Task NavigateToGroupTransfers()
        {
            await NavigateAsync(nameof(GroupTransfersPage));
        }

        [RelayCommand]
        private async Task NavigateToOrdersToShip()
        {
            await NavigateAsync(nameof(OrdersToShipPage));
        }

        [RelayCommand]
        private async Task NavigateToShopReservations()
        {
            await NavigateAsync(nameof(ShopReservationsPage));
        }

        [RelayCommand]
        private async Task NavigateToPosHealth()
        {
            await NavigateAsync(nameof(PosHealthPage));
        }

        [RelayCommand]
        private async Task NavigateToGroupInvitations()
        {
            await NavigateAsync(nameof(GroupInvitationsPage));
        }

        [RelayCommand]
        private async Task NavigateToSubscriberThreads()
        {
            await NavigateAsync(nameof(SubscriberThreadsPage));
        }

        [RelayCommand]
        private async Task NavigateToPromotions()
        {
            await NavigateAsync(nameof(PromotionListPage));
        }

        [RelayCommand]
        private async Task NavigateToVariantPromotions()
        {
            await NavigateAsync(nameof(VariantPromotionListPage));
        }

        [RelayCommand]
        private async Task NavigateToPriceBatches()
        {
            await NavigateAsync(nameof(PriceBatchListPage));
        }

        [RelayCommand]
        private async Task NavigateToFixedCosts()
        {
            await NavigateAsync(nameof(FixedCostsPage));
        }

        [RelayCommand]
        private async Task NavigateToLoans()
        {
            await NavigateAsync(nameof(LoanListPage));
        }

        [RelayCommand]
        private async Task NavigateToPrevPlan()
        {
            await NavigateAsync(nameof(PrevPlanPage));
        }

        [RelayCommand]
        private async Task NavigateToTeam()
        {
            await NavigateAsync(nameof(TeamTimesheetsPage));
        }

        [RelayCommand]
        private async Task NavigateToTeamPresence()
        {
            await NavigateAsync(nameof(TeamPresencePage));
        }

        [RelayCommand]
        private async Task NavigateToFiscalYear()
        {
            await NavigateAsync(nameof(FiscalYearPage));
        }

        [RelayCommand]
        private async Task NavigateToPurchaseHealth()
        {
            await NavigateAsync(nameof(PurchaseHealthPage));
        }

        [RelayCommand]
        private async Task NavigateToTreasury()
        {
            await NavigateAsync(nameof(TreasuryPage));
        }

        /// <summary>Impôts et taxes (FIS-5b), en lecture seule ; le serveur ne répond qu'au gérant.</summary>
        [RelayCommand]
        private async Task NavigateToTaxes()
        {
            await NavigateAsync(nameof(TaxesPage));
        }

        /// <summary>« Signaler un problème » : seulement pour le personnel (administrateur, responsable de caisse, caissier).</summary>
        public bool CanReportBug =>
            Easymakemoney.Models.BugReportRules.CanReport(
                Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions
                    .GetService<Easymakemoney.Services.Session.ISessionService>(_services)?.CurrentUser?.Roles);

        [RelayCommand]
        private async Task NavigateToBugReport()
        {
            await NavigateAsync(nameof(BugReportPage));
        }

        [RelayCommand]
        private async Task NavigateToSupport()
        {
            await NavigateAsync(nameof(SupportTicketListPage));
        }

        [RelayCommand]
        private async Task NavigateToReports()
        {
            await NavigateAsync(nameof(ReportsPage));
        }

        [RelayCommand]
        private async Task NavigateToBarcodes()
        {
            await NavigateAsync(nameof(BarcodePage));
        }

        [RelayCommand]
        private async Task NavigateToNotifications()
        {
            await NavigateAsync(nameof(NotificationPreferencesPage));
        }

        [RelayCommand]
        private async Task NavigateToLossPrevention()
        {
            await NavigateAsync(nameof(LossFindingListPage));
        }

        [RelayCommand]
        private async Task NavigateToReadiness()
        {
            await NavigateAsync(nameof(ManagementReadinessPage));
        }

        [RelayCommand]
        private async Task NavigateToReprise()
        {
            await NavigateAsync(nameof(ReprisePage));
        }
    }
}

