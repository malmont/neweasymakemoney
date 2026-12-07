namespace Easymakemoney.Views.Lists
{
    public partial class PrevPlanPage : ContentPage
    {
        private readonly PrevPlanViewModel _viewModel;

        public PrevPlanPage(PrevPlanViewModel viewModel)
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
