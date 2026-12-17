namespace Easymakemoney.Views.Lists
{
    /// <summary>« Mes achats » (lot LISIBILITÉ-B), en lecture seule, gérant seulement.</summary>
    public partial class PurchaseHealthPage : ContentPage
    {
        private readonly PurchaseHealthViewModel _viewModel;

        public PurchaseHealthPage(PurchaseHealthViewModel viewModel)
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
