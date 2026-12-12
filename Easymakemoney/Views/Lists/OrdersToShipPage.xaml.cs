namespace Easymakemoney.Views.Lists
{
    /// <summary>Commandes en ligne à expédier et en route (vignette commandes.a_expedier).</summary>
    public partial class OrdersToShipPage : ContentPage
    {
        private readonly OrdersToShipViewModel _viewModel;

        public OrdersToShipPage(OrdersToShipViewModel viewModel)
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
