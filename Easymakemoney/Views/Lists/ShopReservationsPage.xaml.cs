namespace Easymakemoney.Views.Lists
{
    /// <summary>Réservations de la boutique en attente (vignette reservations).</summary>
    public partial class ShopReservationsPage : ContentPage
    {
        private readonly ShopReservationsViewModel _viewModel;

        public ShopReservationsPage(ShopReservationsViewModel viewModel)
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
