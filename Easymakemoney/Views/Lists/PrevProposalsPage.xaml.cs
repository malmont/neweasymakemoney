namespace Easymakemoney.Views.Lists
{
    public partial class PrevProposalsPage : ContentPage
    {
        private readonly PrevProposalsViewModel _viewModel;

        public PrevProposalsPage(PrevProposalsViewModel viewModel)
        {
            InitializeComponent();
            BindingContext = _viewModel = viewModel;
        }

        protected override void OnDisappearing()
        {
            base.OnDisappearing();
            _viewModel.StopPolling();
        }
    }
}
