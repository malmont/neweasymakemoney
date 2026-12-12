namespace Easymakemoney.Views.Lists
{
    /// <summary>Budgets proposés ; « Inputs » (raccourci « Préparer une période ») donne les entrées déjà remplies.</summary>
    [QueryProperty(nameof(Inputs), "Inputs")]
    public partial class PrevProposalsPage : ContentPage
    {
        private readonly PrevProposalsViewModel _viewModel;

        public PrevProposalsPage(PrevProposalsViewModel viewModel)
        {
            InitializeComponent();
            BindingContext = _viewModel = viewModel;
        }

        public PrevProposalInputs? Inputs
        {
            set => _viewModel.Inputs = value;
        }

        protected override void OnDisappearing()
        {
            base.OnDisappearing();
            _viewModel.StopPolling();
        }
    }
}
