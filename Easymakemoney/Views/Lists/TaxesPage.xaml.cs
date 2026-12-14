namespace Easymakemoney.Views.Lists
{
    /// <summary>Impôts et taxes, en lecture seule (lot FIS-5b mobile).</summary>
    public partial class TaxesPage : ContentPage
    {
        private readonly TaxesViewModel _viewModel;

        public TaxesPage(TaxesViewModel viewModel)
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
