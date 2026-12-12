namespace Easymakemoney.Views.Dasboard
{
    /// <summary>Tableau de bord d'une période ; « PeriodId » (code d'écran « periode ») ouvre cette période, sinon la période en cours.</summary>
    [QueryProperty(nameof(PeriodId), "PeriodId")]
    public partial class DashBoardCollectionPage : ContentPage
    {
        public DashBoardCollectionPage(DashBoardCollectionViewModel viewModel)
        {
            InitializeComponent();
            this.BindingContext = _viewModel = viewModel;
            _viewModel.ScrollToPlanAsync = ScrollToPlanAsync;
        }

        private readonly DashBoardCollectionViewModel _viewModel;

        public string PeriodId
        {
            set => _viewModel.RequestedPeriodId = int.TryParse(value, out var id) ? id : 0;
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            await _viewModel.SelectPeriodOnAppearingAsync();
        }

        private Task ScrollToPlanAsync(string key) =>
            PageScroll.ScrollToAsync(PlanFollowUpSection.Target(key), ScrollToPosition.Start, true);
    }
}
