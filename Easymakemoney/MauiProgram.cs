
using ZXing.Net.Maui.Controls;
using Easymakemoney.Services.Tenant;
using Easymakemoney.Services.Site;
using Easymakemoney.Services.Auth;
using Easymakemoney.Services.Session;
using Easymakemoney.Services.Dialog;
using Easymakemoney.Services.Device;

namespace Easymakemoney;

public static class MauiProgram
{
	private static void ConfigureBackendHttpClient(HttpClient client)
	{
		client.BaseAddress = new Uri(Configurations.BackendSymfonyUrl);
	}

	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.UseBarcodeReader()
			.UseMauiCommunityToolkit(options =>
			{
				options.SetPopupDefaults(new DefaultPopupSettings
				{
					BackgroundColor = Colors.Transparent,
					Margin = 0,
					Padding = 0
				});
				options.SetPopupOptionsDefaults(new DefaultPopupOptionsSettings
				{
					Shape = null,
					Shadow = null
				});
			})
			.UseSkiaSharp()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
				fonts.AddFont("Inter-Regular.ttf", "Inter");
				fonts.AddFont("Inter-Medium.ttf", "InterMedium");
				fonts.AddFont("Inter-SemiBold.ttf", "InterSemiBold");
				fonts.AddFont("Inter-Bold.ttf", "InterBold");
			});



		// Configuration HTTP partagée (L5, M1) et gestionnaires de requêtes
		builder.Services.AddTransient<TenantHandler>();
		builder.Services.AddTransient<AuthHandler>();
		builder.Services.AddTransient<Easymakemoney.Services.Module.ModuleGateHandler>();
		builder.Services.AddSingleton<Easymakemoney.Services.Offline.IResponseCache, Easymakemoney.Services.Offline.FileResponseCache>();
		builder.Services.AddTransient<Easymakemoney.Services.Offline.OfflineCacheHandler>();
		builder.Services.AddSingleton<Easymakemoney.Services.Module.IModuleInactiveNotifier, Easymakemoney.Services.Module.ModuleInactiveNotifier>();

		// Client nommé "auth" pour les routes publiques (M1, M2) : BaseAddress + TenantHandler seulement
		builder.Services.AddHttpClient("auth", ConfigureBackendHttpClient)
			.AddHttpMessageHandler<TenantHandler>();

		// Client HTTP principal : BaseAddress + TenantHandler + AuthHandler
		builder.Services.AddHttpClient<IHttpService, HttpService>(ConfigureBackendHttpClient)
			.AddHttpMessageHandler<TenantHandler>()
			.AddHttpMessageHandler<AuthHandler>()
			.AddHttpMessageHandler<Easymakemoney.Services.Module.ModuleGateHandler>()
			// En dernier : la requête porte déjà le site et le jeton ; sans réseau, sert la dernière copie (statistiques, trésorerie)
			.AddHttpMessageHandler<Easymakemoney.Services.Offline.OfflineCacheHandler>()
			// Au plus près du réseau : voit l'appel resté sans réponse, avant que la copie hors connexion ne le remplace (INC-2)
			.AddHttpMessageHandler<Easymakemoney.Services.Incidents.IncidentNetworkHandler>();

		builder.Services.AddHttpClient<ISiteService, SiteService>(ConfigureBackendHttpClient)
			.AddHttpMessageHandler<TenantHandler>();

		builder.Services.AddSingleton<IDeviceInfoService, MauiDeviceInfoService>();

		// Remontée des incidents vers la plateforme (lot INC-2)
		builder.Services.AddSingleton<Easymakemoney.Services.Incidents.IIncidentQueue, Easymakemoney.Services.Incidents.FileIncidentQueue>();
		builder.Services.AddSingleton<Easymakemoney.Services.Incidents.IIncidentEnvironment, Easymakemoney.Services.Incidents.MauiIncidentEnvironment>();
		builder.Services.AddSingleton<Easymakemoney.Services.Incidents.IIncidentSender, Easymakemoney.Services.Incidents.HttpIncidentSender>();
		builder.Services.AddSingleton<Easymakemoney.Services.Incidents.IIncidentReporter, Easymakemoney.Services.Incidents.IncidentReporter>();
		builder.Services.AddTransient<Easymakemoney.Services.Incidents.IncidentNetworkHandler>();
		builder.Services.AddSingleton<ITenantStore, TenantStore>();
		builder.Services.AddSingleton<Easymakemoney.Services.Theme.ISiteBrandingService, Easymakemoney.Services.Theme.SiteBrandingService>();
		builder.Services.AddSingleton<Easymakemoney.Services.Theme.IAgencyBrandingService, Easymakemoney.Services.Theme.AgencyBrandingService>();
		builder.Services.AddSingleton<ISiteDataCleaner, SiteDataCleaner>();
		builder.Services.AddSingleton<ISessionService, SessionService>();
		builder.Services.AddSingleton<IPendingLoginStore, PendingLoginStore>();
		builder.Services.AddSingleton<ISessionExpiryNotifier, SessionExpiryNotifier>();
		builder.Services.AddSingleton<ITokenRefresher, TokenRefresher>();
		builder.Services.AddSingleton<IAuthFlowService, AuthFlowService>();
		builder.Services.AddSingleton<IDialogService, DialogService>();
		builder.Services.AddSingleton<AppShellViewModel>();
		builder.Services.AddSingleton<AppShell>();

		builder.Services.AddTransient<ILoginService, LoginService>();
		builder.Services.AddTransient<IListCollectionService, ListCollectionService>();
		builder.Services.AddSingleton<IJwtService, JwtService>();
		builder.Services.AddTransient<IListCommandService, ListCommandService>();
		builder.Services.AddTransient<IListProductService, ListProductService>();
		builder.Services.AddTransient<IProductAttachmentService, ProductAttachmentService>();
		builder.Services.AddTransient<Easymakemoney.UseCase.ProductAttachmentUseCase.GetAvailableProductsUseCase>();
		builder.Services.AddTransient<Easymakemoney.UseCase.ProductAttachmentUseCase.AttachProductsUseCase>();
		builder.Services.AddTransient<Easymakemoney.UseCase.ProductAttachmentUseCase.DetachProductUseCase>();
		builder.Services.AddTransient<IListCategoryServices, ListCategoryServices>();
		builder.Services.AddTransient<IListStyleService, ListStyleService>();
		builder.Services.AddTransient<IListColorsServices, ListColorsServices>();
		builder.Services.AddTransient<IListSizesServices, ListSizesServices>();
		builder.Services.AddTransient<IListProductVarianstService, ListProductVariantService>();
		builder.Services.AddTransient<IListNoteDeFraisServices, ListNoteDeFraisServices>();
		builder.Services.AddTransient<IListFourniseursServices, ListFourniseursServices>();
		builder.Services.AddTransient<IListTransporteurService, ListTransporteurService>();
		builder.Services.AddTransient<IListFraisDePortService, ListFraisDePortService>();
		builder.Services.AddTransient<IDashBoardCollectionService, DashBoardCollectionService>();
		builder.Services.AddTransient<IDashboardCommandServices, DashboardCommandServices>();
		builder.Services.AddTransient<ICollectionCloseService, CollectionCloseService>();
		builder.Services.AddTransient<IPeriodResultService, PeriodResultService>();
		builder.Services.AddTransient<IUnifiedStatisticsService, UnifiedStatisticsService>();
		builder.Services.AddTransient<IYearStatisticsService, YearStatisticsService>();
		builder.Services.AddTransient<IRentalStatisticsService, RentalStatisticsService>();
		builder.Services.AddTransient<IRentalPromotionService, RentalPromotionService>();
		builder.Services.AddTransient<IRentalGridService, RentalGridService>();
		builder.Services.AddTransient<IVariantPromotionService, VariantPromotionService>();
		builder.Services.AddTransient<IManagementModuleService, ManagementModuleService>();
		builder.Services.AddSingleton<ILexiconService, LexiconService>();
		builder.Services.AddTransient<ISupportService, SupportService>();
		builder.Services.AddTransient<ILossPreventionService, LossPreventionService>();
		builder.Services.AddTransient<INotificationPreferencesService, NotificationPreferencesService>();
		builder.Services.AddTransient<ICatalogBarcodeService, CatalogBarcodeService>();
		builder.Services.AddTransient<IReceptionLabelsService, ReceptionLabelsService>();
		builder.Services.AddTransient<IGestionReportService, GestionReportService>();
		builder.Services.AddTransient<IBarcodeScanner, CameraBarcodeScanner>();
		builder.Services.AddTransient<IManagementEditService, ManagementEditService>();
		builder.Services.AddSingleton<Easymakemoney.Services.Offline.IHomeSnapshotStore, Easymakemoney.Services.Offline.HomeSnapshotStore>();
		builder.Services.AddTransient<IPeriodService, PeriodService>();
		builder.Services.AddTransient<Easymakemoney.UseCase.PeriodResultUseCase.PeriodUseCase>();
		builder.Services.AddTransient<IRepriseService, RepriseService>();
		builder.Services.AddTransient<IDocumentReaderService, DocumentReaderService>();
		builder.Services.AddTransient<IInvoiceConversationService, InvoiceConversationService>();
		builder.Services.AddTransient<ICommandeReceptionService, CommandeReceptionService>();
		builder.Services.AddTransient<ICampaignService, CampaignService>();
		builder.Services.AddTransient<IHomeTilesService, HomeTilesService>();
		builder.Services.AddTransient<IPeriodBudgetService, PeriodBudgetService>();
		builder.Services.AddTransient<IProductChannelsService, ProductChannelsService>();
		builder.Services.AddTransient<ITreasuryService, TreasuryService>();
		builder.Services.AddTransient<ITaxService, TaxService>();
		builder.Services.AddTransient<IAgencyBrandService, AgencyBrandService>();
		builder.Services.AddTransient<ILoanService, LoanService>();
		builder.Services.AddTransient<IPrevService, PrevService>();
		builder.Services.AddTransient<ITeamPresenceService, TeamPresenceService>();
		builder.Services.AddTransient<ISimulationService, SimulationService>();
		builder.Services.AddTransient<ITripService, TripService>();
		builder.Services.AddTransient<IAdviceService, AdviceService>();
		builder.Services.AddTransient<IPriceService, PriceService>();
		builder.Services.AddTransient<IToReceiveService, ToReceiveService>();
		builder.Services.AddTransient<IGroupService, GroupService>();
		builder.Services.AddTransient<IGroupTransferService, GroupTransferService>();
		builder.Services.AddTransient<IOrdersToShipService, OrdersToShipService>();
		builder.Services.AddTransient<IShopReservationService, ShopReservationService>();
		builder.Services.AddTransient<IPosHealthService, PosHealthService>();
		builder.Services.AddTransient<IPurchaseHealthService, PurchaseHealthService>();
		builder.Services.AddTransient<IGroupInvitationService, GroupInvitationService>();
		builder.Services.AddTransient<ISubscriberMessageService, SubscriberMessageService>();
		builder.Services.AddTransient<ITeamScheduleService, TeamScheduleService>();
		builder.Services.AddTransient<IPromotionService, PromotionService>();
		builder.Services.AddTransient<IPreparationService, PreparationService>();
		builder.Services.AddTransient<Easymakemoney.UseCase.DocumentUseCase.DocumentReaderUseCase>();
		builder.Services.AddTransient<Easymakemoney.UseCase.RepriseUseCase.RepriseUseCase>();
		builder.Services.AddTransient<Easymakemoney.UseCase.PeriodResultUseCase.GetPeriodResultUseCase>();


		builder.Services.AddTransient<GetListCollectionsUseCase>();
		builder.Services.AddTransient<CreateCollectionUseCase>();
		builder.Services.AddTransient<LoginUseCase>();
		builder.Services.AddTransient<DeleteCollectionUseCase>();
		builder.Services.AddTransient<GetListCommandUseCase>();
		builder.Services.AddTransient<CreateCommandUseCase>();
		builder.Services.AddTransient<DeleteCommandUseCase>();
		builder.Services.AddTransient<GetListProductsUseCase>();
		builder.Services.AddTransient<CreateProductsUseCase>();
		builder.Services.AddTransient<GetListCategoryUseCase>();
		builder.Services.AddTransient<GetListStyleUsesCases>();
		builder.Services.AddTransient<SaveCommandUseCase>();
		builder.Services.AddTransient<SaveProductUseCase>();
		builder.Services.AddTransient<SaveCollectionUseCase>();
		builder.Services.AddTransient<DeleteProductsUseCase>();
		builder.Services.AddTransient<DeleteProductsVariantUseCase>();
		builder.Services.AddTransient<GetListColorsUseCase>();
		builder.Services.AddTransient<GetListSizesUseCase>();
		builder.Services.AddTransient<GetListProductsVariantUseCase>();
		builder.Services.AddTransient<CreateProductsVariantUseCase>();
		builder.Services.AddTransient<SaveProductvariantUseCase>();
		builder.Services.AddTransient<DeleteNoteDeFraisUseCase>();
		builder.Services.AddTransient<GetListNoteDeFraisUseCase>();
		builder.Services.AddTransient<CreateNoteDeFraisUseCase>();
		builder.Services.AddTransient<SaveNoteDeFraisUseCase>();
		builder.Services.AddTransient<DeleteFournisseurUseCase>();
		builder.Services.AddTransient<GetListFournisseursUseCase>();
		builder.Services.AddTransient<CreateFournisseurUseCase>();
		builder.Services.AddTransient<SaveFournisseurUseCase>();
		builder.Services.AddTransient<DeleteFraisDePortUseCase>();
		builder.Services.AddTransient<GetListFraisDePortUseCase>();
		builder.Services.AddTransient<CreateFraisDePortUseCase>();
		builder.Services.AddTransient<SaveFraisDePortUseCase>();
		builder.Services.AddTransient<GetListTransporteurUseCase>();
		builder.Services.AddTransient<GetDashBoardCollectionUseCase>();
		builder.Services.AddTransient<GetDashboardCommandUseCase>();
		builder.Services.AddTransient<GetCollectionCloseUseCase>();
		builder.Services.AddTransient<GetListTypeFournisseurUseCase>();
		builder.Services.AddTransient<GestListTypeNoteDeFraisUseCase>();



		builder.Services.AddTransient<ActivationPage>();
		builder.Services.AddTransient<LoginPage>();
		builder.Services.AddTransient<OtpPage>();
		builder.Services.AddTransient<DashboardPage>();
		builder.Services.AddTransient<LoadingPage>();
		builder.Services.AddTransient<AllListsPage>();
		builder.Services.AddTransient<ListNewCollectionPage>();
		builder.Services.AddTransient<ListNewCommandPage>();
		builder.Services.AddTransient<ListNewProductPage>();
		builder.Services.AddTransient<AttachProductsPage>();
		builder.Services.AddTransient<ReprisePage>();
		builder.Services.AddTransient<DocumentReadPage>();
		builder.Services.AddTransient<InvoiceReviewPage>();
		builder.Services.AddTransient<InvoiceConversationPage>();
		builder.Services.AddTransient<CampaignListPage>();
		builder.Services.AddTransient<CampaignFormPage>();
		builder.Services.AddTransient<CampaignProfitabilityPage>();
		builder.Services.AddTransient<StockLowPage>();
		builder.Services.AddTransient<PeriodBudgetPage>();
		builder.Services.AddTransient<TreasuryPage>();
		builder.Services.AddTransient<TaxesPage>();
		builder.Services.AddTransient<TreasuryMovementPage>();
		builder.Services.AddTransient<PeriodSimulationPage>();
		builder.Services.AddTransient<TripListPage>();
		builder.Services.AddTransient<TripFormPage>();
		builder.Services.AddTransient<TripFollowUpPage>();
		builder.Services.AddTransient<AdvicePage>();
		builder.Services.AddTransient<ModuleInactivePage>();
		builder.Services.AddTransient<ManagementReadinessPage>();
		builder.Services.AddTransient<SupportTicketListPage>();
		builder.Services.AddTransient<BugReportPage>();
		builder.Services.AddTransient<BugReportViewModel>();
		builder.Services.AddSingleton<IBugReportService, BugReportService>();
		builder.Services.AddTransient<LossFindingListPage>();
		builder.Services.AddTransient<LossFindingPage>();
		builder.Services.AddTransient<LossExercisePage>();
		builder.Services.AddTransient<LossHardwarePage>();
		builder.Services.AddTransient<NotificationPreferencesPage>();
		builder.Services.AddTransient<BarcodePage>();
		builder.Services.AddTransient<ReceptionLabelsPage>();
		builder.Services.AddTransient<ReportsPage>();
		builder.Services.AddTransient<SupportTicketPage>();
		builder.Services.AddTransient<SupportTicketCreatePage>();
		builder.Services.AddTransient<SupplierEditPage>();
		builder.Services.AddTransient<ShippingEditPage>();
		builder.Services.AddTransient<PriceChangePage>();
		builder.Services.AddTransient<PriceBatchListPage>();
		builder.Services.AddTransient<ToReceivePage>();
		builder.Services.AddTransient<GroupTransfersPage>();
		builder.Services.AddTransient<PromotionCreatePage>();
		builder.Services.AddTransient<PromotionListPage>();
		builder.Services.AddTransient<FixedCostsPage>();
		builder.Services.AddTransient<LoanListPage>();
		builder.Services.AddTransient<LoanDetailPage>();
		builder.Services.AddTransient<LoanEditPage>();
		builder.Services.AddTransient<PrevPlanPage>();
		builder.Services.AddTransient<PrevProposalsPage>();
		builder.Services.AddTransient<TeamPresencePage>();
		builder.Services.AddTransient<AlertsPage>();
		builder.Services.AddTransient<OrdersToShipPage>();
		builder.Services.AddTransient<ShopReservationsPage>();
		builder.Services.AddTransient<PosHealthPage>();
		builder.Services.AddTransient<PurchaseHealthPage>();
		builder.Services.AddTransient<GroupInvitationsPage>();
		builder.Services.AddTransient<SubscriberThreadsPage>();
		builder.Services.AddTransient<SubscriberThreadPage>();
		builder.Services.AddTransient<TeamTimesheetsPage>();
		builder.Services.AddTransient<TeamClockPage>();
		builder.Services.AddTransient<TeamPlanningPage>();
		builder.Services.AddTransient<TeamMailsPage>();
		builder.Services.AddTransient<YearStatisticsPage>();
		builder.Services.AddTransient<RentalStatisticsPage>();
		builder.Services.AddTransient<RentalPromotionPage>();
		builder.Services.AddTransient<RentalGridPage>();
		builder.Services.AddTransient<VariantPromotionPage>();
		builder.Services.AddTransient<VariantPromotionListPage>();
		builder.Services.AddTransient<FiscalYearPage>();
		builder.Services.AddTransient<ListNewProductVariantPage>();
		builder.Services.AddTransient<ListNewNoteDeFraisPage>();
		builder.Services.AddTransient<ListNewFournisseurPage>();
		builder.Services.AddTransient<ListNewFraisDePortPage>();
		builder.Services.AddTransient<DashBoardCollectionPage>();
		builder.Services.AddTransient<DashBoardCommandPage>();
		builder.Services.AddTransient<DashBoardProductPage>();
		builder.Services.AddTransient<StatistiquesPage>();


		//View Models
		builder.Services.AddTransient<ActivationPageViewModel>();
		builder.Services.AddTransient<LoginPageViewModel>();
		builder.Services.AddTransient<OtpPageViewModel>();
		builder.Services.AddTransient<DashboardPageViewModel>();
		builder.Services.AddTransient<LoadingPageViewModel>();
		builder.Services.AddTransient<AllListsViewModel>();
		builder.Services.AddTransient<ListNewCollectionViewModel>();
		builder.Services.AddTransient<BottomSheetPopupViewModel>();
		builder.Services.AddTransient<ListNewCommandViewModel>();
		builder.Services.AddTransient<CollectionFormModel>();
		builder.Services.AddTransient<CommandFormModel>();
		builder.Services.AddTransient<ListNewProductViewModel>();
		builder.Services.AddTransient<AttachProductsViewModel>();
		builder.Services.AddTransient<RepriseViewModel>();
		builder.Services.AddTransient<DocumentReadViewModel>();
		builder.Services.AddTransient<InvoiceReviewViewModel>();
		builder.Services.AddTransient<InvoiceConversationViewModel>();
		builder.Services.AddTransient<CampaignListViewModel>();
		builder.Services.AddTransient<CampaignFormViewModel>();
		builder.Services.AddTransient<CampaignProfitabilityViewModel>();
		builder.Services.AddTransient<StockLowViewModel>();
		builder.Services.AddTransient<PeriodBudgetViewModel>();
		builder.Services.AddTransient<TreasuryViewModel>();
		builder.Services.AddTransient<TaxesViewModel>();
		builder.Services.AddTransient<TreasuryMovementViewModel>();
		builder.Services.AddTransient<PeriodSimulationViewModel>();
		builder.Services.AddTransient<TripListViewModel>();
		builder.Services.AddTransient<TripFormViewModel>();
		builder.Services.AddTransient<TripFollowUpViewModel>();
		builder.Services.AddTransient<AdviceViewModel>();
		builder.Services.AddTransient<ModuleInactiveViewModel>();
		builder.Services.AddTransient<ManagementReadinessViewModel>();
		builder.Services.AddTransient<SupportTicketListViewModel>();
		builder.Services.AddTransient<LossFindingListViewModel>();
		builder.Services.AddTransient<LossFindingViewModel>();
		builder.Services.AddTransient<LossExerciseViewModel>();
		builder.Services.AddTransient<LossHardwareViewModel>();
		builder.Services.AddTransient<NotificationPreferencesViewModel>();
		builder.Services.AddTransient<BarcodeViewModel>();
		builder.Services.AddTransient<ReceptionLabelsViewModel>();
		builder.Services.AddTransient<ReportsViewModel>();
		builder.Services.AddTransient<SupportTicketViewModel>();
		builder.Services.AddTransient<SupportTicketCreateViewModel>();
		builder.Services.AddTransient<SupplierEditViewModel>();
		builder.Services.AddTransient<ShippingEditViewModel>();
		builder.Services.AddTransient<PriceChangeViewModel>();
		builder.Services.AddTransient<PriceBatchListViewModel>();
		builder.Services.AddTransient<ToReceiveViewModel>();
		builder.Services.AddTransient<GroupTransfersViewModel>();
		builder.Services.AddTransient<PromotionCreateViewModel>();
		builder.Services.AddTransient<PromotionListViewModel>();
		builder.Services.AddTransient<FixedCostsViewModel>();
		builder.Services.AddTransient<LoanListViewModel>();
		builder.Services.AddTransient<LoanDetailViewModel>();
		builder.Services.AddTransient<LoanEditViewModel>();
		builder.Services.AddTransient<PrevPlanViewModel>();
		builder.Services.AddTransient<PrevProposalsViewModel>();
		builder.Services.AddTransient<TeamPresenceViewModel>();
		builder.Services.AddTransient<AlertsViewModel>();
		builder.Services.AddTransient<OrdersToShipViewModel>();
		builder.Services.AddTransient<ShopReservationsViewModel>();
		builder.Services.AddTransient<PosHealthViewModel>();
		builder.Services.AddTransient<PurchaseHealthViewModel>();
		builder.Services.AddTransient<GroupInvitationsViewModel>();
		builder.Services.AddTransient<SubscriberThreadsViewModel>();
		builder.Services.AddTransient<SubscriberThreadViewModel>();
		builder.Services.AddTransient<TeamTimesheetsViewModel>();
		builder.Services.AddTransient<TeamClockViewModel>();
		builder.Services.AddTransient<TeamPlanningViewModel>();
		builder.Services.AddTransient<TeamMailsViewModel>();
		builder.Services.AddTransient<YearStatisticsViewModel>();
		builder.Services.AddTransient<RentalStatisticsViewModel>();
		builder.Services.AddTransient<RentalPromotionViewModel>();
		builder.Services.AddTransient<RentalGridViewModel>();
		builder.Services.AddTransient<VariantPromotionViewModel>();
		builder.Services.AddTransient<VariantPromotionListViewModel>();
		builder.Services.AddTransient<FiscalYearViewModel>();
		builder.Services.AddTransient<ProductFormModel>();
		builder.Services.AddTransient<ProductVariantFormModel>();
		builder.Services.AddTransient<ListNewProductsVariantViewModel>();
		builder.Services.AddTransient<ProductChannelsViewModel>();
		builder.Services.AddTransient<BottomSheetPopupListViewViewModel>();
		builder.Services.AddTransient<ListNewNoteDeFraisViewModel>();
		builder.Services.AddTransient<NoteDeFraisForModel>();
		builder.Services.AddTransient<FournisseurFormModel>();
		builder.Services.AddTransient<ListNewFournisseurViewModel>();
		builder.Services.AddTransient<FraisDePortFormModel>();
		builder.Services.AddTransient<ListNewFraisDePortViewModel>();
		builder.Services.AddTransient<DashBoardCollectionViewModel>();
		builder.Services.AddTransient<DashBoardCommandViewModel>();
		builder.Services.AddTransient<DashBoardProductViewModel>();
		builder.Services.AddTransient<StatistiquesViewModel>();






#if DEBUG
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}
}

