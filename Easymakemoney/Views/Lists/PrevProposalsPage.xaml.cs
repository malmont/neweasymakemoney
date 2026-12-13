namespace Easymakemoney.Views.Lists
{
    /// <summary>« Nouveau plan » ; « PeriodId » (codes d'écran « preparation », « periode.preparation ») pré-choisit une période.</summary>
    [QueryProperty(nameof(PeriodId), "PeriodId")]
    public partial class PrevProposalsPage : ContentPage
    {
        private readonly PrevProposalsViewModel _viewModel;

        public PrevProposalsPage(PrevProposalsViewModel viewModel)
        {
            InitializeComponent();
            BindingContext = _viewModel = viewModel;
        }

        public string PeriodId
        {
            set => _viewModel.PeriodId = int.TryParse(value, out var id) ? id : 0;
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            await _viewModel.LoadAsync();
        }

        protected override void OnDisappearing()
        {
            base.OnDisappearing();
            _viewModel.StopPolling();
        }
    }
}
