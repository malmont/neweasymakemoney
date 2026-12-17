
namespace Easymakemoney;

public partial class AppShell : Shell
{
	private readonly Easymakemoney.Services.Theme.ISiteBrandingService _branding;
	private readonly Easymakemoney.Services.Theme.IAgencyBrandingService _agencyBranding;

	public AppShell(AppShellViewModel viewModel, Easymakemoney.Services.Theme.ISiteBrandingService branding,
		Easymakemoney.Services.Theme.IAgencyBrandingService agencyBranding)
	{
		_branding = branding;
		_agencyBranding = agencyBranding;
		InitializeComponent();
		this.BindingContext = viewModel;
        Routing.RegisterRoute("DashboardPage", typeof(DashboardPage));
		Routing.RegisterRoute("ListNewProductVariantPage", typeof(ListNewProductVariantPage));
		Routing.RegisterRoute("ListNewFraisDePortPage", typeof(ListNewFraisDePortPage));
		Routing.RegisterRoute("ListNewNoteDeFraisPage", typeof(ListNewNoteDeFraisPage));
		Routing.RegisterRoute("DashBoardCollectionPage", typeof(DashBoardCollectionPage));
		Routing.RegisterRoute("ListNewFournisseurPage", typeof(ListNewFournisseurPage));
		Routing.RegisterRoute("ListNewCommandPage", typeof(ListNewCommandPage));
		Routing.RegisterRoute("ListNewProductPage", typeof(ListNewProductPage));
		Routing.RegisterRoute("AttachProductsPage", typeof(AttachProductsPage));
		Routing.RegisterRoute("ReprisePage", typeof(ReprisePage));
		Routing.RegisterRoute("DocumentReadPage", typeof(DocumentReadPage));
		Routing.RegisterRoute("InvoiceReviewPage", typeof(InvoiceReviewPage));
		Routing.RegisterRoute("InvoiceConversationPage", typeof(InvoiceConversationPage));
		Routing.RegisterRoute("CampaignListPage", typeof(CampaignListPage));
		Routing.RegisterRoute("CampaignFormPage", typeof(CampaignFormPage));
		Routing.RegisterRoute("CampaignProfitabilityPage", typeof(CampaignProfitabilityPage));
		Routing.RegisterRoute("StockLowPage", typeof(StockLowPage));
		Routing.RegisterRoute("PeriodBudgetPage", typeof(PeriodBudgetPage));
		Routing.RegisterRoute("TreasuryPage", typeof(TreasuryPage));
		Routing.RegisterRoute("TaxesPage", typeof(TaxesPage));
		Routing.RegisterRoute("TreasuryMovementPage", typeof(TreasuryMovementPage));
		Routing.RegisterRoute("PeriodSimulationPage", typeof(PeriodSimulationPage));
		Routing.RegisterRoute("TripListPage", typeof(TripListPage));
		Routing.RegisterRoute("TripFormPage", typeof(TripFormPage));
		Routing.RegisterRoute("TripFollowUpPage", typeof(TripFollowUpPage));
		Routing.RegisterRoute("AdvicePage", typeof(AdvicePage));
		Routing.RegisterRoute("PriceChangePage", typeof(PriceChangePage));
		Routing.RegisterRoute("PriceBatchListPage", typeof(PriceBatchListPage));
		Routing.RegisterRoute("ToReceivePage", typeof(ToReceivePage));
		Routing.RegisterRoute("GroupTransfersPage", typeof(GroupTransfersPage));
		Routing.RegisterRoute("PromotionCreatePage", typeof(PromotionCreatePage));
		Routing.RegisterRoute("PromotionListPage", typeof(PromotionListPage));
		Routing.RegisterRoute("FixedCostsPage", typeof(FixedCostsPage));
		Routing.RegisterRoute("LoanListPage", typeof(LoanListPage));
		Routing.RegisterRoute("LoanDetailPage", typeof(LoanDetailPage));
		Routing.RegisterRoute("LoanEditPage", typeof(LoanEditPage));
		Routing.RegisterRoute("PrevPlanPage", typeof(PrevPlanPage));
		Routing.RegisterRoute("PrevProposalsPage", typeof(PrevProposalsPage));
		Routing.RegisterRoute("TeamPresencePage", typeof(TeamPresencePage));
		Routing.RegisterRoute("AlertsPage", typeof(AlertsPage));
		Routing.RegisterRoute(nameof(OrdersToShipPage), typeof(OrdersToShipPage));
		Routing.RegisterRoute(nameof(ShopReservationsPage), typeof(ShopReservationsPage));
		Routing.RegisterRoute(nameof(PosHealthPage), typeof(PosHealthPage));
		Routing.RegisterRoute(nameof(PurchaseHealthPage), typeof(PurchaseHealthPage));
		Routing.RegisterRoute(nameof(GroupInvitationsPage), typeof(GroupInvitationsPage));
		Routing.RegisterRoute(nameof(SubscriberThreadsPage), typeof(SubscriberThreadsPage));
		Routing.RegisterRoute(nameof(SubscriberThreadPage), typeof(SubscriberThreadPage));
		Routing.RegisterRoute(nameof(TeamTimesheetsPage), typeof(TeamTimesheetsPage));
		Routing.RegisterRoute(nameof(TeamClockPage), typeof(TeamClockPage));
		Routing.RegisterRoute(nameof(TeamPlanningPage), typeof(TeamPlanningPage));
		Routing.RegisterRoute(nameof(TeamMailsPage), typeof(TeamMailsPage));
		Routing.RegisterRoute("YearStatisticsPage", typeof(YearStatisticsPage));
		Routing.RegisterRoute("RentalStatisticsPage", typeof(RentalStatisticsPage));
		Routing.RegisterRoute("RentalPromotionPage", typeof(RentalPromotionPage));
		Routing.RegisterRoute("RentalGridPage", typeof(RentalGridPage));
		Routing.RegisterRoute("VariantPromotionPage", typeof(VariantPromotionPage));
		Routing.RegisterRoute("VariantPromotionListPage", typeof(VariantPromotionListPage));
		Routing.RegisterRoute(Easymakemoney.Services.Module.ModuleInactiveNotifier.Route, typeof(ModuleInactivePage));
		Routing.RegisterRoute("FiscalYearPage", typeof(FiscalYearPage));
		Routing.RegisterRoute("ManagementReadinessPage", typeof(ManagementReadinessPage));
		Routing.RegisterRoute("SupportTicketListPage", typeof(SupportTicketListPage));
		Routing.RegisterRoute("BugReportPage", typeof(BugReportPage));
		Routing.RegisterRoute("LossFindingListPage", typeof(LossFindingListPage));
		Routing.RegisterRoute("LossFindingPage", typeof(LossFindingPage));
		Routing.RegisterRoute("LossExercisePage", typeof(LossExercisePage));
		Routing.RegisterRoute("LossHardwarePage", typeof(LossHardwarePage));
		Routing.RegisterRoute("NotificationPreferencesPage", typeof(NotificationPreferencesPage));
		Routing.RegisterRoute("BarcodePage", typeof(BarcodePage));
		Routing.RegisterRoute("ReceptionLabelsPage", typeof(ReceptionLabelsPage));
		Routing.RegisterRoute("ReportsPage", typeof(ReportsPage));
		Routing.RegisterRoute("SupportTicketPage", typeof(SupportTicketPage));
		Routing.RegisterRoute("SupportTicketCreatePage", typeof(SupportTicketCreatePage));
		Routing.RegisterRoute(nameof(SupplierEditPage), typeof(SupplierEditPage));
		Routing.RegisterRoute(nameof(ShippingEditPage), typeof(ShippingEditPage));
		Routing.RegisterRoute("LoginPage", typeof(LoginPage));
        Routing.RegisterRoute("AllListsPage", typeof(AllListsPage));
        Routing.RegisterRoute("ListNewCollectionPage", typeof(ListNewCollectionPage));
		Routing.RegisterRoute("DashBoardCommandPage", typeof(DashBoardCommandPage));
		Routing.RegisterRoute("DashBoardProductPage", typeof(DashBoardProductPage));
		Routing.RegisterRoute("StatistiquesPage", typeof(StatistiquesPage));
		
    }

	protected override void OnNavigated(ShellNavigatedEventArgs args)
	{
		base.OnNavigated(args);
		_ = _branding.EnsureLoadedAsync();
		// Marque de l'agence (AG-4b) : lue en tâche de fond, effacée sans session.
		_ = _agencyBranding.EnsureHeaderLoadedAsync();
	}
}


