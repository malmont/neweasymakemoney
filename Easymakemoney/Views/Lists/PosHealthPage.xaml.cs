namespace Easymakemoney.Views.Lists
{
    /// <summary>Santé de la caisse, en lecture seule (vignette caisse.sante).</summary>
    public partial class PosHealthPage : ContentPage
    {
        private readonly PosHealthViewModel _viewModel;

        public PosHealthPage(PosHealthViewModel viewModel)
        {
            InitializeComponent();
            BindingContext = _viewModel = viewModel;
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            await _viewModel.LoadAsync();
        }
    }
}
